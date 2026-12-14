using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Data.SqlClient;
using QRCoder;
using SharvayaPetPooja.Common;
using SharvayaPetPooja.Helpers;
using SharvayaPetPooja.Models;
using SharvayaPetPooja.Models.DTOs;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Services.Implementations
{
    public class QrMenuService : IQrMenuService
    {
        private readonly DatabaseHelper _db;
        private readonly IBillingService _billingService;
        private readonly IDataProtector _protector;
        private static volatile bool _schemaEnsured = false;

        public QrMenuService(
            DatabaseHelper db,
            IBillingService billingService,
            IDataProtectionProvider dataProtectionProvider)
        {
            _db = db;
            _billingService = billingService;
            _protector = dataProtectionProvider.CreateProtector("SharvayaKhanaPina.TableQrToken.v1");
        }

        public async Task EnsureQrSchemaAsync()
        {
            if (_schemaEnsured) return;
            using var conn = _db.GetConnection();
            await conn.OpenAsync();
            await EnsureQrSchemaInternalAsync(conn);
        }

        private static async Task EnsureQrSchemaInternalAsync(SqlConnection conn)
        {
            if (_schemaEnsured) return;

            const string ddl = @"
                IF OBJECT_ID('dbo.QR_TableToken', 'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.QR_TableToken (
                        QRId BIGINT IDENTITY(1,1) PRIMARY KEY,
                        CompanyId INT NOT NULL DEFAULT 1,
                        OutletId INT NOT NULL,
                        TableId INT NOT NULL,
                        TokenHash VARBINARY(32) NOT NULL,
                        TokenCipher NVARCHAR(600) NOT NULL,
                        TokenVersion INT NOT NULL DEFAULT 1,
                        IsActive BIT NOT NULL DEFAULT 1,
                        CreatedAt DATETIME NOT NULL DEFAULT GETDATE(),
                        RevokedAt DATETIME NULL
                    );
                    CREATE INDEX IX_QR_TableToken_Hash ON dbo.QR_TableToken(TokenHash, IsActive);
                    CREATE INDEX IX_QR_TableToken_OutletTable ON dbo.QR_TableToken(OutletId, TableId, IsActive);
                END

                IF OBJECT_ID('dbo.QR_OrderRequest', 'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.QR_OrderRequest (
                        QRRequestId BIGINT IDENTITY(1,1) PRIMARY KEY,
                        OutletId INT NOT NULL,
                        TableId INT NOT NULL,
                        IdempotencyKey UNIQUEIDENTIFIER NOT NULL,
                        CustomerName NVARCHAR(120) NULL,
                        CustomerPhone NVARCHAR(30) NULL,
                        PaymentMethod NVARCHAR(30) NOT NULL DEFAULT 'Counter',
                        PaymentStatus NVARCHAR(30) NOT NULL DEFAULT 'Pending',
                        RequestStatus NVARCHAR(30) NOT NULL DEFAULT 'PendingConfirmation',
                        SubTotal DECIMAL(18,2) NOT NULL DEFAULT 0,
                        TaxAmount DECIMAL(18,2) NOT NULL DEFAULT 0,
                        TotalAmount DECIMAL(18,2) NOT NULL DEFAULT 0,
                        Notes NVARCHAR(500) NULL,
                        ItemsJson NVARCHAR(MAX) NOT NULL,
                        OrderId INT NULL,
                        CreatedAt DATETIME NOT NULL DEFAULT GETDATE(),
                        ConfirmedAt DATETIME NULL
                    );
                    CREATE UNIQUE INDEX UX_QR_OrderRequest_Idem ON dbo.QR_OrderRequest(OutletId, IdempotencyKey);
                    CREATE INDEX IX_QR_OrderRequest_Status ON dbo.QR_OrderRequest(OutletId, RequestStatus, CreatedAt DESC);
                END

                IF COL_LENGTH('dbo.QR_OrderRequest', 'OrderType') IS NULL
                BEGIN
                    ALTER TABLE dbo.QR_OrderRequest ADD OrderType NVARCHAR(20) NOT NULL DEFAULT 'DineIn';
                END

                IF OBJECT_ID('dbo.QR_DesignSetting', 'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.QR_DesignSetting (
                        OutletId INT PRIMARY KEY,
                        DesignJson NVARCHAR(MAX) NOT NULL,
                        UpdatedAt DATETIME NOT NULL DEFAULT GETDATE()
                    );
                END

                IF OBJECT_ID('dbo.QR_TableDesignSetting', 'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.QR_TableDesignSetting (
                        OutletId INT NOT NULL,
                        TableId INT NOT NULL,
                        DesignJson NVARCHAR(MAX) NOT NULL,
                        UpdatedAt DATETIME NOT NULL DEFAULT GETDATE(),
                        CONSTRAINT PK_QR_TableDesignSetting PRIMARY KEY (OutletId, TableId)
                    );
                END";

            using var cmd = new SqlCommand(ddl, conn);
            await cmd.ExecuteNonQueryAsync();
            _schemaEnsured = true;
        }

        private string? TryUnprotect(string? cipher)
        {
            if (string.IsNullOrWhiteSpace(cipher)) return null;
            try { return _protector.Unprotect(cipher); }
            catch { return null; }
        }

        private static bool TryComputeTokenHash(string token, out byte[] hash)
        {
            hash = Array.Empty<byte>();
            if (string.IsNullOrWhiteSpace(token)) return false;
            try
            {
                var rawBytes = WebEncoders.Base64UrlDecode(token.Trim());
                if (rawBytes.Length < 16) return false;
                hash = SHA256.HashData(rawBytes);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static byte[] ParseHexRgba(string? hex, byte[] fallback)
        {
            if (string.IsNullOrWhiteSpace(hex)) return fallback;
            var clean = hex.Trim().TrimStart('#');
            if (clean.Length == 6 &&
                byte.TryParse(clean.Substring(0, 2), System.Globalization.NumberStyles.HexNumber, null, out var r) &&
                byte.TryParse(clean.Substring(2, 2), System.Globalization.NumberStyles.HexNumber, null, out var g) &&
                byte.TryParse(clean.Substring(4, 2), System.Globalization.NumberStyles.HexNumber, null, out var b))
            {
                return new byte[] { r, g, b, 255 };
            }
            return fallback;
        }

        public byte[] GenerateQrPng(string url, string? fgHex = null, string? bgHex = null)
        {
            using var qrGenerator = new QRCodeGenerator();
            using var qrData = qrGenerator.CreateQrCode(url, QRCodeGenerator.ECCLevel.Q);
            var pngQr = new PngByteQRCode(qrData);
            var dark = ParseHexRgba(fgHex, new byte[] { 15, 118, 110, 255 });
            var light = ParseHexRgba(bgHex, new byte[] { 255, 255, 255, 255 });
            return pngQr.GetGraphic(12, dark, light);
        }

        public async Task<ServiceResponse<QrDesignSettingsDto>> GetQrDesignAsync(int outletId)
        {
            try
            {
                await EnsureQrSchemaAsync();
                var json = await _db.ExecuteSpScalarAsync<string>("dbo.sp_Qr_GetDesign", new { OutletId = outletId });
                if (!string.IsNullOrWhiteSpace(json))
                {
                    var dto = JsonSerializer.Deserialize<QrDesignSettingsDto>(json);
                    if (dto != null) return ServiceResponse<QrDesignSettingsDto>.Ok(dto);
                }
                return ServiceResponse<QrDesignSettingsDto>.Ok(new QrDesignSettingsDto());
            }
            catch
            {
                return ServiceResponse<QrDesignSettingsDto>.Ok(new QrDesignSettingsDto());
            }
        }

        public async Task<ServiceResponse<bool>> SaveQrDesignAsync(int outletId, QrDesignSettingsDto design)
        {
            try
            {
                await EnsureQrSchemaAsync();
                var json = JsonSerializer.Serialize(design ?? new QrDesignSettingsDto());
                await _db.ExecuteSpNonQueryAsync("dbo.sp_Qr_SaveDesign", new { OutletId = outletId, DesignJson = json });
                return ServiceResponse<bool>.Ok(true, "QR design saved for this outlet.");
            }
            catch (Exception ex)
            {
                return ServiceResponse<bool>.Fail($"Failed to save QR design: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<Dictionary<int, QrDesignSettingsDto>>> GetTableQrDesignsAsync(int outletId)
        {
            var dict = new Dictionary<int, QrDesignSettingsDto>();
            try
            {
                await EnsureQrSchemaAsync();
                var rows = await _db.QuerySpAsync("dbo.sp_Qr_GetTableDesigns", r => (
                    TableId: Convert.ToInt32(r["TableId"]),
                    Json: r["DesignJson"]?.ToString()
                ), new { OutletId = outletId });

                foreach (var row in rows)
                {
                    if (!string.IsNullOrWhiteSpace(row.Json))
                    {
                        var dto = JsonSerializer.Deserialize<QrDesignSettingsDto>(row.Json);
                        if (dto != null) dict[row.TableId] = dto;
                    }
                }
                return ServiceResponse<Dictionary<int, QrDesignSettingsDto>>.Ok(dict);
            }
            catch
            {
                return ServiceResponse<Dictionary<int, QrDesignSettingsDto>>.Ok(dict);
            }
        }

        public async Task<ServiceResponse<bool>> SaveTableQrDesignAsync(int outletId, int tableId, QrDesignSettingsDto design)
        {
            try
            {
                await EnsureQrSchemaAsync();
                var json = JsonSerializer.Serialize(design ?? new QrDesignSettingsDto());
                await _db.ExecuteSpNonQueryAsync("dbo.sp_Qr_SaveTableDesign", new { OutletId = outletId, TableId = tableId, DesignJson = json });
                return ServiceResponse<bool>.Ok(true, "Custom QR design saved for this table only.");
            }
            catch (Exception ex)
            {
                return ServiceResponse<bool>.Fail($"Failed to save table QR design: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<bool>> ResetTableQrDesignAsync(int outletId, int tableId)
        {
            try
            {
                await EnsureQrSchemaAsync();
                await _db.ExecuteSpNonQueryAsync("dbo.sp_Qr_ResetTableDesign", new { OutletId = outletId, TableId = tableId });
                return ServiceResponse<bool>.Ok(true, "Table QR design reset to outlet default.");
            }
            catch (Exception ex)
            {
                return ServiceResponse<bool>.Fail($"Failed to reset table QR design: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<List<QrTableAdminDto>>> GetAdminQrTablesAsync(int outletId, string baseUrl)
        {
            try
            {
                await EnsureQrSchemaAsync();
                var list = await _db.QuerySpAsync("dbo.sp_Qr_GetAdminTables", r =>
                {
                    string? rawToken = r["TokenCipher"] == DBNull.Value ? null : TryUnprotect(r["TokenCipher"].ToString());
                    string? qrUrl = !string.IsNullOrWhiteSpace(rawToken) ? $"{baseUrl.TrimEnd('/')}/qr/{rawToken}" : null;
                    return new QrTableAdminDto
                    {
                        TableId = (int)r["TableId"],
                        TableNumber = r["TableNumber"].ToString()!,
                        AreaName = r["AreaName"].ToString()!,
                        Capacity = (int)r["Capacity"],
                        QrId = r["QRId"] == DBNull.Value ? null : Convert.ToInt64(r["QRId"]),
                        TokenVersion = r["TokenVersion"] == DBNull.Value ? 0 : Convert.ToInt32(r["TokenVersion"]),
                        IsQrActive = r["IsActive"] != DBNull.Value && Convert.ToBoolean(r["IsActive"]) && !string.IsNullOrWhiteSpace(rawToken),
                        QrToken = rawToken,
                        QrUrl = qrUrl,
                        CreatedAt = r["CreatedAt"] == DBNull.Value ? null : Convert.ToDateTime(r["CreatedAt"]),
                        TotalQrOrdersCount = Convert.ToInt32(r["TotalQrOrders"])
                    };
                }, new { OutletId = outletId });

                return ServiceResponse<List<QrTableAdminDto>>.Ok(list);
            }
            catch (Exception ex)
            {
                return ServiceResponse<List<QrTableAdminDto>>.Fail($"Failed to load QR tables: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<QrTableAdminDto>> GenerateTableQrAsync(int outletId, int tableId, string baseUrl)
        {
            using var conn = _db.GetConnection();
            await conn.OpenAsync();
            await EnsureQrSchemaInternalAsync(conn);
            using var tx = conn.BeginTransaction();

            try
            {
                // Verify table belongs to this outlet
                string tableNumber = "", areaName = "";
                int capacity = 4, companyId = 1;
                using (var chk = new SqlCommand(@"
                    SELECT t.TableNumber, t.Capacity, a.AreaName, ISNULL(o.CompanyId, 1) AS CompanyId
                    FROM MST_Table t
                    INNER JOIN MST_FloorArea a ON t.AreaId = a.AreaId
                    INNER JOIN MST_Outlet o ON a.OutletId = o.OutletId
                    WHERE t.TableId = @TId AND a.OutletId = @OId", conn, tx))
                {
                    chk.Parameters.AddWithValue("@TId", tableId);
                    chk.Parameters.AddWithValue("@OId", outletId);
                    using var r = await chk.ExecuteReaderAsync();
                    if (!await r.ReadAsync())
                        return ServiceResponse<QrTableAdminDto>.Fail("Table not found in active outlet.");

                    tableNumber = r["TableNumber"].ToString()!;
                    areaName = r["AreaName"].ToString()!;
                    capacity = Convert.ToInt32(r["Capacity"]);
                    companyId = Convert.ToInt32(r["CompanyId"]);
                }

                // Get next version & revoke old active tokens
                int nextVersion = 1;
                using (var verCmd = new SqlCommand("SELECT ISNULL(MAX(TokenVersion), 0) + 1 FROM QR_TableToken WHERE OutletId = @OId AND TableId = @TId", conn, tx))
                {
                    verCmd.Parameters.AddWithValue("@OId", outletId);
                    verCmd.Parameters.AddWithValue("@TId", tableId);
                    nextVersion = Convert.ToInt32(await verCmd.ExecuteScalarAsync());
                }

                using (var revCmd = new SqlCommand("UPDATE QR_TableToken SET IsActive = 0, RevokedAt = GETDATE() WHERE OutletId = @OId AND TableId = @TId AND IsActive = 1", conn, tx))
                {
                    revCmd.Parameters.AddWithValue("@OId", outletId);
                    revCmd.Parameters.AddWithValue("@TId", tableId);
                    await revCmd.ExecuteNonQueryAsync();
                }

                // Generate 256-bit cryptographically random token
                byte[] tokenBytes = RandomNumberGenerator.GetBytes(32);
                string token = WebEncoders.Base64UrlEncode(tokenBytes);
                byte[] tokenHash = SHA256.HashData(tokenBytes);
                string tokenCipher = _protector.Protect(token);

                long qrId;
                using (var ins = new SqlCommand(@"
                    INSERT INTO QR_TableToken (CompanyId, OutletId, TableId, TokenHash, TokenCipher, TokenVersion, IsActive, CreatedAt)
                    VALUES (@Co, @OId, @TId, @Hash, @Cipher, @Ver, 1, GETDATE());
                    SELECT SCOPE_IDENTITY();", conn, tx))
                {
                    ins.Parameters.AddWithValue("@Co", companyId);
                    ins.Parameters.AddWithValue("@OId", outletId);
                    ins.Parameters.AddWithValue("@TId", tableId);
                    ins.Parameters.AddWithValue("@Hash", tokenHash);
                    ins.Parameters.AddWithValue("@Cipher", tokenCipher);
                    ins.Parameters.AddWithValue("@Ver", nextVersion);
                    qrId = Convert.ToInt64(await ins.ExecuteScalarAsync());
                }

                await tx.CommitAsync();
                return ServiceResponse<QrTableAdminDto>.Ok(new QrTableAdminDto
                {
                    TableId = tableId,
                    TableNumber = tableNumber,
                    AreaName = areaName,
                    Capacity = capacity,
                    QrId = qrId,
                    TokenVersion = nextVersion,
                    IsQrActive = true,
                    QrToken = token,
                    QrUrl = $"{baseUrl.TrimEnd('/')}/qr/{token}",
                    CreatedAt = DateTime.Now
                }, $"Encrypted QR v{nextVersion} generated for Table {tableNumber}.");
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                return ServiceResponse<QrTableAdminDto>.Fail($"Failed to generate QR: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<bool>> RevokeTableQrAsync(int outletId, int tableId)
        {
            using var conn = _db.GetConnection();
            await conn.OpenAsync();
            await EnsureQrSchemaInternalAsync(conn);
            using var cmd = new SqlCommand("UPDATE QR_TableToken SET IsActive = 0, RevokedAt = GETDATE() WHERE OutletId = @OId AND TableId = @TId AND IsActive = 1", conn);
            cmd.Parameters.AddWithValue("@OId", outletId);
            cmd.Parameters.AddWithValue("@TId", tableId);
            await cmd.ExecuteNonQueryAsync();
            return ServiceResponse<bool>.Ok(true, "Table QR deactivated.");
        }

        private async Task<(int OutletId, int TableId, string TableNumber, string TableStatus, string AreaName, string OutletName, string? OutletAddress, string? OutletPhone)?> ResolveTokenAsync(SqlConnection conn, string token)
        {
            if (!TryComputeTokenHash(token, out var hash)) return null;

            using var cmd = DatabaseHelper.CreateSpCommand(conn, "dbo.sp_Qr_ResolveToken", new { TokenHash = hash });
            using var r = await cmd.ExecuteReaderAsync();
            if (!await r.ReadAsync()) return null;

            return (
                (int)r["OutletId"],
                (int)r["TableId"],
                r["TableNumber"].ToString()!,
                r["TableStatus"].ToString()!,
                r["AreaName"].ToString()!,
                r["OutletName"].ToString()!,
                r["Address"] == DBNull.Value ? null : r["Address"].ToString(),
                r["Phone"] == DBNull.Value ? null : r["Phone"].ToString()
            );
        }

        public async Task<ServiceResponse<QrGuestMenuViewModel>> ValidateTokenAndLoadMenuAsync(string token)
        {
            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();
                await EnsureQrSchemaInternalAsync(conn);

                var resolved = await ResolveTokenAsync(conn, token);
                if (resolved == null)
                    return ServiceResponse<QrGuestMenuViewModel>.Fail("This QR code is invalid, expired, or has been revoked by the restaurant.");

                var info = resolved.Value;
                var vm = new QrGuestMenuViewModel
                {
                    OutletId = info.OutletId,
                    OutletName = info.OutletName,
                    OutletAddress = info.OutletAddress,
                    OutletPhone = info.OutletPhone,
                    TableId = info.TableId,
                    TableNumber = info.TableNumber,
                    TableStatus = info.TableStatus,
                    AreaName = info.AreaName,
                    QrToken = token
                };

                var billingVm = await _billingService.GetBillingViewModelAsync(info.OutletId);
                if (billingVm.Success && billingVm.Data != null)
                {
                    vm.Categories = billingVm.Data.Categories;
                    vm.MenuItems = billingVm.Data.MenuItems;
                }

                // Load today's recent QR requests for this table so guest can see status
                using (var reqCmd = new SqlCommand(@"
                    SELECT TOP 5 qr.QRRequestId, qr.OutletId, qr.TableId, qr.CustomerName, qr.CustomerPhone,
                           qr.PaymentMethod, qr.PaymentStatus, qr.RequestStatus, qr.SubTotal, qr.TaxAmount, qr.TotalAmount,
                           qr.Notes, qr.ItemsJson, qr.OrderId, qr.CreatedAt,
                           ISNULL(o.OrderNumber, '') AS OrderNumber, o.Status AS OrderStatus
                    FROM QR_OrderRequest qr
                    LEFT JOIN Orders o ON qr.OrderId = o.OrderId
                    WHERE qr.OutletId = @OId AND qr.TableId = @TId AND CAST(qr.CreatedAt AS DATE) = CAST(GETDATE() AS DATE)
                    ORDER BY qr.QRRequestId DESC", conn))
                {
                    reqCmd.Parameters.AddWithValue("@OId", info.OutletId);
                    reqCmd.Parameters.AddWithValue("@TId", info.TableId);
                    using var rr = await reqCmd.ExecuteReaderAsync();
                    while (await rr.ReadAsync())
                    {
                        vm.RecentTableRequests.Add(MapRequestRow(rr, info.TableNumber));
                    }
                }

                return ServiceResponse<QrGuestMenuViewModel>.Ok(vm);
            }
            catch (Exception ex)
            {
                return ServiceResponse<QrGuestMenuViewModel>.Fail($"Unable to load menu: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<QrOrderRequestDto>> SubmitGuestOrderRequestAsync(QrPlaceOrderRequest request)
        {
            if (request == null || request.Items == null || !request.Items.Any())
                return ServiceResponse<QrOrderRequestDto>.Fail("Please add at least one item to your order.");

            using var conn = _db.GetConnection();
            await conn.OpenAsync();
            await EnsureQrSchemaInternalAsync(conn);

            var resolved = await ResolveTokenAsync(conn, request.Token);
            if (resolved == null)
                return ServiceResponse<QrOrderRequestDto>.Fail("Invalid or revoked Table QR code. Please ask staff for assistance.");

            var info = resolved.Value;
            string requestedOrderType = string.Equals(request.OrderType, "Takeaway", StringComparison.OrdinalIgnoreCase) ? "Takeaway" : "DineIn";
            if (requestedOrderType == "DineIn" &&
                (string.Equals(info.TableStatus, "Reserved", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(info.TableStatus, "Cleaning", StringComparison.OrdinalIgnoreCase)))
            {
                return ServiceResponse<QrOrderRequestDto>.Fail($"This table is currently {info.TableStatus}. Please choose Takeaway or ask our staff for an available table.");
            }
            Guid idemKey = request.IdempotencyKey == Guid.Empty ? Guid.NewGuid() : request.IdempotencyKey;

            // Idempotency check (prevent duplicate order on double-tap)
            using (var dupCmd = new SqlCommand(@"
                SELECT TOP 1 qr.*, ISNULL(o.OrderNumber, '') AS OrderNumber, o.Status AS OrderStatus
                FROM QR_OrderRequest qr
                LEFT JOIN Orders o ON qr.OrderId = o.OrderId
                WHERE qr.OutletId = @OId AND qr.IdempotencyKey = @Key", conn))
            {
                dupCmd.Parameters.AddWithValue("@OId", info.OutletId);
                dupCmd.Parameters.AddWithValue("@Key", idemKey);
                using var dr = await dupCmd.ExecuteReaderAsync();
                if (await dr.ReadAsync())
                    return ServiceResponse<QrOrderRequestDto>.Ok(MapRequestRow(dr, info.TableNumber), "Order already submitted.");
            }

            // Server-side price & availability validation (never trust frontend prices!)
            var itemIds = request.Items.Select(x => x.ItemId).Distinct().ToList();
            var dbMenu = new Dictionary<int, (string Name, decimal Price, decimal TaxRate)>();
            using (var menuCmd = new SqlCommand(@"
                SELECT m.ItemId, m.Name, m.Price, m.TaxRate
                FROM MST_MenuItem m
                INNER JOIN MST_Category c ON m.CategoryId = c.CategoryId
                WHERE c.OutletId = @OId AND m.IsAvailable = 1", conn))
            {
                menuCmd.Parameters.AddWithValue("@OId", info.OutletId);
                using var mr = await menuCmd.ExecuteReaderAsync();
                while (await mr.ReadAsync())
                {
                    dbMenu[(int)mr["ItemId"]] = (mr["Name"].ToString()!, (decimal)mr["Price"], (decimal)mr["TaxRate"]);
                }
            }

            var lines = new List<QrOrderLineSnapshot>();
            decimal subTotal = 0m;
            foreach (var cartItem in request.Items)
            {
                if (!dbMenu.TryGetValue(cartItem.ItemId, out var m))
                    return ServiceResponse<QrOrderRequestDto>.Fail($"Dish #{cartItem.ItemId} is currently unavailable.");

                var qty = Math.Clamp(cartItem.Quantity, 1, 100);
                lines.Add(new QrOrderLineSnapshot
                {
                    ItemId = cartItem.ItemId,
                    ItemName = m.Name,
                    Quantity = qty,
                    UnitPrice = m.Price,
                    TaxRate = m.TaxRate
                });
                subTotal += m.Price * qty;
            }

            decimal taxAmount = Math.Round(subTotal * 0.05m, 2);
            decimal totalAmount = subTotal + taxAmount;
            string orderType = string.Equals(request.OrderType, "Takeaway", StringComparison.OrdinalIgnoreCase) ? "Takeaway" : "DineIn";
            string payMethod = string.Equals(request.PaymentMethod, "Online", StringComparison.OrdinalIgnoreCase) ? "Online" : "Counter";
            string payStatus = payMethod == "Online" ? "Paid (Online)" : "Pending (Counter)";
            string itemsJson = JsonSerializer.Serialize(lines);

            long qrRequestId;
            using (var ins = new SqlCommand(@"
                INSERT INTO QR_OrderRequest (
                    OutletId, TableId, IdempotencyKey, CustomerName, CustomerPhone, OrderType,
                    PaymentMethod, PaymentStatus, RequestStatus, SubTotal, TaxAmount, TotalAmount, Notes, ItemsJson, CreatedAt
                )
                VALUES (
                    @OId, @TId, @Key, @Name, @Phone, @OT,
                    @PM, @PS, 'PendingConfirmation', @ST, @TA, @TOT, @Notes, @ItemsJson, GETDATE()
                );
                SELECT SCOPE_IDENTITY();", conn))
            {
                ins.Parameters.AddWithValue("@OId", info.OutletId);
                ins.Parameters.AddWithValue("@TId", info.TableId);
                ins.Parameters.AddWithValue("@Key", idemKey);
                ins.Parameters.AddWithValue("@Name", (object?)request.CustomerName?.Trim() ?? DBNull.Value);
                ins.Parameters.AddWithValue("@Phone", (object?)request.CustomerPhone?.Trim() ?? DBNull.Value);
                ins.Parameters.AddWithValue("@OT", orderType);
                ins.Parameters.AddWithValue("@PM", payMethod);
                ins.Parameters.AddWithValue("@PS", payStatus);
                ins.Parameters.AddWithValue("@ST", subTotal);
                ins.Parameters.AddWithValue("@TA", taxAmount);
                ins.Parameters.AddWithValue("@TOT", totalAmount);
                ins.Parameters.AddWithValue("@Notes", (object?)request.Notes?.Trim() ?? DBNull.Value);
                ins.Parameters.AddWithValue("@ItemsJson", itemsJson);
                qrRequestId = Convert.ToInt64(await ins.ExecuteScalarAsync());
            }

            return ServiceResponse<QrOrderRequestDto>.Ok(new QrOrderRequestDto
            {
                QrRequestId = qrRequestId,
                OutletId = info.OutletId,
                TableId = info.TableId,
                TableNumber = info.TableNumber,
                CustomerName = request.CustomerName?.Trim(),
                CustomerPhone = request.CustomerPhone?.Trim(),
                PaymentMethod = payMethod,
                PaymentStatus = payStatus,
                RequestStatus = "PendingConfirmation",
                SubTotal = subTotal,
                TaxAmount = taxAmount,
                TotalAmount = totalAmount,
                Notes = request.Notes?.Trim(),
                Items = lines,
                CreatedAt = DateTime.Now
            }, "Order sent! Waiting for restaurant staff confirmation.");
        }

        public async Task<ServiceResponse<QrOrderRequestDto>> GetGuestOrderStatusAsync(string token, long qrRequestId)
        {
            using var conn = _db.GetConnection();
            await conn.OpenAsync();
            await EnsureQrSchemaInternalAsync(conn);

            var resolved = await ResolveTokenAsync(conn, token);
            if (resolved == null)
                return ServiceResponse<QrOrderRequestDto>.Fail("Invalid QR token.");

            using var cmd = new SqlCommand(@"
                SELECT TOP 1 qr.*, ISNULL(o.OrderNumber, '') AS OrderNumber, o.Status AS OrderStatus
                FROM QR_OrderRequest qr
                LEFT JOIN Orders o ON qr.OrderId = o.OrderId
                WHERE qr.QRRequestId = @Id AND qr.OutletId = @OId AND qr.TableId = @TId", conn);
            cmd.Parameters.AddWithValue("@Id", qrRequestId);
            cmd.Parameters.AddWithValue("@OId", resolved.Value.OutletId);
            cmd.Parameters.AddWithValue("@TId", resolved.Value.TableId);

            using var r = await cmd.ExecuteReaderAsync();
            if (!await r.ReadAsync())
                return ServiceResponse<QrOrderRequestDto>.Fail("Order request not found.");

            return ServiceResponse<QrOrderRequestDto>.Ok(MapRequestRow(r, resolved.Value.TableNumber));
        }

        public async Task<ServiceResponse<List<QrOrderRequestDto>>> GetPendingQrRequestsAsync(int outletId)
        {
            try
            {
                await EnsureQrSchemaAsync();
                var list = await _db.QuerySpAsync(
                    "dbo.sp_Qr_GetPendingRequests",
                    r => MapRequestRow(r, r["TableNumber"].ToString()!),
                    new { OutletId = outletId });
                return ServiceResponse<List<QrOrderRequestDto>>.Ok(list);
            }
            catch (Exception ex)
            {
                return ServiceResponse<List<QrOrderRequestDto>>.Fail($"Failed to load QR requests: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<int>> ConfirmQrOrderAsync(int outletId, long qrRequestId, int staffUserId)
        {
            using var conn = _db.GetConnection();
            await conn.OpenAsync();
            await EnsureQrSchemaInternalAsync(conn);

            QrOrderRequestDto? req = null;
            using (var cmd = new SqlCommand(@"
                SELECT TOP 1 qr.*, t.TableNumber, '' AS OrderNumber, '' AS OrderStatus
                FROM QR_OrderRequest qr
                INNER JOIN MST_Table t ON qr.TableId = t.TableId
                WHERE qr.QRRequestId = @Id AND qr.OutletId = @OId", conn))
            {
                cmd.Parameters.AddWithValue("@Id", qrRequestId);
                cmd.Parameters.AddWithValue("@OId", outletId);
                using var r = await cmd.ExecuteReaderAsync();
                if (await r.ReadAsync())
                    req = MapRequestRow(r, r["TableNumber"].ToString()!);
            }

            if (req == null)
                return ServiceResponse<int>.Fail("QR order request not found.");
            if (req.RequestStatus != "PendingConfirmation")
                return ServiceResponse<int>.Fail($"QR request is already {req.RequestStatus}.");

            bool isPaidOnline = string.Equals(req.PaymentMethod, "Online", StringComparison.OrdinalIgnoreCase);
            bool isTakeaway = string.Equals(req.OrderType, "Takeaway", StringComparison.OrdinalIgnoreCase);

            var posReq = new PlaceOrderRequest
            {
                TableId = isTakeaway ? null : req.TableId,
                OrderType = isTakeaway ? "Takeaway" : "DineIn",
                SendKotOnly = true, // Newly confirmed QR orders always start as Open running KOT (settled/closed when guest finishes)
                CustomerName = string.IsNullOrWhiteSpace(req.CustomerName) ? $"QR Guest (Table {req.TableNumber})" : req.CustomerName,
                CustomerPhone = req.CustomerPhone,
                PaymentMode = isPaidOnline ? "UPI / Online (QR)" : "Pending",
                Notes = string.IsNullOrWhiteSpace(req.Notes)
                    ? (isTakeaway ? $"[QR Takeaway • From Table {req.TableNumber}]{(isPaidOnline ? " [Paid Online]" : "")}" : $"[QR Table Order]{(isPaidOnline ? " [Paid Online]" : "")}")
                    : $"[QR Order{(isPaidOnline ? " • Paid Online" : "")}] {req.Notes}",
                Items = req.Items.Select(x => new OrderItemRequest
                {
                    ItemId = x.ItemId,
                    ItemName = x.ItemName,
                    Quantity = x.Quantity,
                    UnitPrice = x.UnitPrice
                }).ToList()
            };

            var posRes = await _billingService.PlaceOrderAsync(outletId, staffUserId, posReq);
            if (!posRes.Success)
                return ServiceResponse<int>.Fail(posRes.Message);

            using (var upd = new SqlCommand(@"
                UPDATE QR_OrderRequest
                SET RequestStatus = 'Confirmed', OrderId = @OrderId, ConfirmedAt = GETDATE()
                WHERE QRRequestId = @Id AND OutletId = @OId", conn))
            {
                upd.Parameters.AddWithValue("@OrderId", posRes.Data);
                upd.Parameters.AddWithValue("@Id", qrRequestId);
                upd.Parameters.AddWithValue("@OId", outletId);
                await upd.ExecuteNonQueryAsync();
            }

            return ServiceResponse<int>.Ok(posRes.Data, $"QR Order for Table {req.TableNumber} confirmed and sent to Kitchen KOT!");
        }

        public async Task<ServiceResponse<bool>> RejectQrOrderAsync(int outletId, long qrRequestId, string? reason)
        {
            await EnsureQrSchemaAsync();
            await _db.ExecuteSpNonQueryAsync("dbo.sp_Qr_RejectOrder", new
            {
                OutletId = outletId,
                QrRequestId = qrRequestId,
                Reason = reason?.Trim()
            });
            return ServiceResponse<bool>.Ok(true, "QR order request rejected.");
        }

        private static QrOrderRequestDto MapRequestRow(SqlDataReader r, string tableNumber)
        {
            var itemsJson = r["ItemsJson"]?.ToString() ?? "[]";
            List<QrOrderLineSnapshot> items;
            try { items = JsonSerializer.Deserialize<List<QrOrderLineSnapshot>>(itemsJson) ?? new(); }
            catch { items = new(); }

            return new QrOrderRequestDto
            {
                QrRequestId = Convert.ToInt64(r["QRRequestId"]),
                OutletId = Convert.ToInt32(r["OutletId"]),
                TableId = Convert.ToInt32(r["TableId"]),
                TableNumber = tableNumber,
                CustomerName = r["CustomerName"] == DBNull.Value ? null : r["CustomerName"].ToString(),
                CustomerPhone = r["CustomerPhone"] == DBNull.Value ? null : r["CustomerPhone"].ToString(),
                OrderType = HasColumn(r, "OrderType") && r["OrderType"] != DBNull.Value ? r["OrderType"].ToString()! : "DineIn",
                PaymentMethod = r["PaymentMethod"]?.ToString() ?? "Counter",
                PaymentStatus = r["PaymentStatus"]?.ToString() ?? "Pending",
                RequestStatus = r["RequestStatus"]?.ToString() ?? "PendingConfirmation",
                SubTotal = Convert.ToDecimal(r["SubTotal"]),
                TaxAmount = Convert.ToDecimal(r["TaxAmount"]),
                TotalAmount = Convert.ToDecimal(r["TotalAmount"]),
                Notes = r["Notes"] == DBNull.Value ? null : r["Notes"].ToString(),
                OrderId = r["OrderId"] == DBNull.Value ? null : Convert.ToInt32(r["OrderId"]),
                OrderNumber = r["OrderNumber"]?.ToString(),
                KitchenStatus = r["OrderStatus"]?.ToString(),
                CreatedAt = Convert.ToDateTime(r["CreatedAt"]),
                Items = items
            };
        }

        private static bool HasColumn(SqlDataReader r, string col)
        {
            for (int i = 0; i < r.FieldCount; i++)
                if (string.Equals(r.GetName(i), col, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
    }
}
