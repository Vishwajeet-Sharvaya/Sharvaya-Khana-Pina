using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using SharvayaPetPooja.Common;
using SharvayaPetPooja.Helpers;
using SharvayaPetPooja.Models;
using SharvayaPetPooja.Models.DTOs;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Services.Implementations
{
    public class PurchaseService : IPurchaseService
    {
        private readonly DatabaseHelper _db;
        private static volatile bool _schemaEnsured = false;

        public PurchaseService(DatabaseHelper db)
        {
            _db = db;
        }

        private static async Task EnsurePurchaseSchemaAsync(SqlConnection conn)
        {
            if (_schemaEnsured) return;

            const string ddlSql = @"
                IF COL_LENGTH('dbo.MST_Outlet', 'CompanyId') IS NULL
                    ALTER TABLE dbo.MST_Outlet ADD CompanyId INT NOT NULL CONSTRAINT DF_MST_Outlet_CompanyId DEFAULT 1;

                IF COL_LENGTH('dbo.PurchaseOrders', 'CompanyId') IS NULL
                    ALTER TABLE dbo.PurchaseOrders ADD CompanyId INT NOT NULL CONSTRAINT DF_PurchaseOrders_CompanyId DEFAULT 1;

                IF COL_LENGTH('dbo.PurchaseOrders', 'FinYear') IS NULL
                    ALTER TABLE dbo.PurchaseOrders ADD FinYear NVARCHAR(20) NOT NULL CONSTRAINT DF_PurchaseOrders_FinYear DEFAULT '';

                IF COL_LENGTH('dbo.StockTransactions', 'CompanyId') IS NULL
                    ALTER TABLE dbo.StockTransactions ADD CompanyId INT NOT NULL CONSTRAINT DF_StockTransactions_CompanyId DEFAULT 1;

                IF COL_LENGTH('dbo.StockTransactions', 'FinYear') IS NULL
                    ALTER TABLE dbo.StockTransactions ADD FinYear NVARCHAR(20) NOT NULL CONSTRAINT DF_StockTransactions_FinYear DEFAULT '';";

            using (var ddlCmd = new SqlCommand(ddlSql, conn))
            {
                await ddlCmd.ExecuteNonQueryAsync();
            }

            const string backfillSql = @"
                UPDATE dbo.PurchaseOrders
                SET FinYear = CASE
                    WHEN MONTH(ISNULL(OrderDate, GETDATE())) >= 4
                        THEN CAST(YEAR(ISNULL(OrderDate, GETDATE())) AS VARCHAR(4)) + '-' + CAST(YEAR(ISNULL(OrderDate, GETDATE())) + 1 AS VARCHAR(4))
                    ELSE CAST(YEAR(ISNULL(OrderDate, GETDATE())) - 1 AS VARCHAR(4)) + '-' + CAST(YEAR(ISNULL(OrderDate, GETDATE())) AS VARCHAR(4))
                END
                WHERE FinYear IS NULL OR LTRIM(RTRIM(FinYear)) = '';

                UPDATE dbo.StockTransactions
                SET FinYear = CASE
                    WHEN MONTH(ISNULL(CreatedAt, GETDATE())) >= 4
                        THEN CAST(YEAR(ISNULL(CreatedAt, GETDATE())) AS VARCHAR(4)) + '-' + CAST(YEAR(ISNULL(CreatedAt, GETDATE())) + 1 AS VARCHAR(4))
                    ELSE CAST(YEAR(ISNULL(CreatedAt, GETDATE())) - 1 AS VARCHAR(4)) + '-' + CAST(YEAR(ISNULL(CreatedAt, GETDATE())) AS VARCHAR(4))
                END
                WHERE FinYear IS NULL OR LTRIM(RTRIM(FinYear)) = '';

                ;WITH MissingPB AS (
                    SELECT
                        po.POId,
                        'PB-' + UPPER(LEFT(DATENAME(MONTH, ISNULL(po.OrderDate, GETDATE())), 3)) + '-' +
                        RIGHT('000' + CAST(
                            ROW_NUMBER() OVER (
                                PARTITION BY po.CompanyId, po.OutletId, po.FinYear, YEAR(ISNULL(po.OrderDate, GETDATE())), MONTH(ISNULL(po.OrderDate, GETDATE()))
                                ORDER BY po.OrderDate, po.POId
                            ) + ISNULL((
                                SELECT MAX(TRY_CAST(SUBSTRING(po2.InvoiceNumber, 8, 20) AS INT))
                                FROM dbo.PurchaseOrders po2
                                WHERE po2.CompanyId = po.CompanyId
                                  AND po2.OutletId = po.OutletId
                                  AND po2.FinYear = po.FinYear
                                  AND YEAR(ISNULL(po2.OrderDate, GETDATE())) = YEAR(ISNULL(po.OrderDate, GETDATE()))
                                  AND MONTH(ISNULL(po2.OrderDate, GETDATE())) = MONTH(ISNULL(po.OrderDate, GETDATE()))
                                  AND po2.InvoiceNumber LIKE 'PB-[A-Z][A-Z][A-Z]-[0-9][0-9][0-9]%'
                            ), 0) AS VARCHAR(10)
                        ), 3) AS NewInvNo
                    FROM dbo.PurchaseOrders po
                    WHERE po.InvoiceNumber IS NULL
                       OR LTRIM(RTRIM(po.InvoiceNumber)) = ''
                       OR po.InvoiceNumber NOT LIKE 'PB-[A-Z][A-Z][A-Z]-[0-9][0-9][0-9]%'
                )
                UPDATE po
                SET po.InvoiceNumber = m.NewInvNo
                FROM dbo.PurchaseOrders po
                INNER JOIN MissingPB m ON po.POId = m.POId;";

            using (var backfillCmd = new SqlCommand(backfillSql, conn))
            {
                await backfillCmd.ExecuteNonQueryAsync();
            }

            _schemaEnsured = true;
        }

        private static async Task<int> GetCompanyIdForOutletAsync(SqlConnection conn, int outletId, SqlTransaction? tx = null)
        {
            using var cmd = new SqlCommand("SELECT ISNULL(CompanyId, 1) FROM MST_Outlet WHERE OutletId = @OId", conn, tx);
            cmd.Parameters.AddWithValue("@OId", outletId);
            var scalar = await cmd.ExecuteScalarAsync();
            return scalar != null && scalar != DBNull.Value ? Convert.ToInt32(scalar) : 1;
        }

        private static async Task<string> GenerateNextPurchaseInvoiceNumberAsync(
            SqlConnection conn, int companyId, int outletId, DateTime billDate, SqlTransaction? tx = null)
        {
            string finYear = FinYearHelper.GetFinYear(billDate);
            string prefix = FinYearHelper.GetPurchaseMonthPrefix(billDate); // e.g. "PB-Dec-"

            using var cmd = new SqlCommand(@"
                SELECT ISNULL(MAX(TRY_CAST(SUBSTRING(InvoiceNumber, LEN(@Prefix) + 1, 20) AS INT)), 0)
                FROM PurchaseOrders WITH (UPDLOCK, HOLDLOCK)
                WHERE CompanyId = @CompanyId
                  AND OutletId = @OId
                  AND FinYear = @FinYear
                  AND YEAR(OrderDate) = @Yr
                  AND MONTH(OrderDate) = @Mo
                  AND InvoiceNumber LIKE @PrefixLike;", conn, tx);

            cmd.Parameters.AddWithValue("@Prefix", prefix);
            cmd.Parameters.AddWithValue("@PrefixLike", prefix + "%");
            cmd.Parameters.AddWithValue("@CompanyId", companyId);
            cmd.Parameters.AddWithValue("@OId", outletId);
            cmd.Parameters.AddWithValue("@FinYear", finYear);
            cmd.Parameters.AddWithValue("@Yr", billDate.Year);
            cmd.Parameters.AddWithValue("@Mo", billDate.Month);

            var scalar = await cmd.ExecuteScalarAsync();
            int maxSeq = scalar != null && scalar != DBNull.Value ? Convert.ToInt32(scalar) : 0;
            return FinYearHelper.FormatPurchaseInvoiceNumber(billDate, maxSeq + 1);
        }

        public async Task<ServiceResponse<PurchaseIndexViewModel>> GetPurchasesIndexAsync(int outletId, string? search, string? status, DateTime? fromDate, DateTime? toDate, string? finYear = null)
        {
            try
            {
                string currentFinYear = FinYearHelper.GetFinYear(DateTime.Today);
                var vm = new PurchaseIndexViewModel
                {
                    SelectedStatus = status,
                    SelectedFinYear = finYear,
                    FinYear = currentFinYear,
                    Search = search,
                    FromDate = fromDate,
                    ToDate = toDate
                };

                using var conn = _db.GetConnection();
                await conn.OpenAsync();
                await EnsurePurchaseSchemaAsync(conn);
                vm.CompanyId = await GetCompanyIdForOutletAsync(conn, outletId);

                // Available FinYears
                using (var cmdFy = new SqlCommand("SELECT DISTINCT FinYear FROM PurchaseOrders WHERE CompanyId = @CompanyId AND OutletId = @OId AND FinYear <> '' ORDER BY FinYear DESC", conn))
                {
                    cmdFy.Parameters.AddWithValue("@CompanyId", vm.CompanyId);
                    cmdFy.Parameters.AddWithValue("@OId", outletId);
                    using var rFy = await cmdFy.ExecuteReaderAsync();
                    while (await rFy.ReadAsync())
                    {
                        var fy = rFy["FinYear"]?.ToString();
                        if (!string.IsNullOrWhiteSpace(fy))
                            vm.AvailableFinYears.Add(fy);
                    }
                }
                if (!vm.AvailableFinYears.Contains(currentFinYear))
                    vm.AvailableFinYears.Insert(0, currentFinYear);

                // 1. Fetch Summary Stats
                var statsSql = @"
                    SELECT 
                        ISNULL(SUM(TotalAmount), 0) AS TotalValue,
                        COUNT(*) AS TotalBills,
                        ISNULL(SUM(CASE WHEN IsStockPosted = 1 THEN 1 ELSE 0 END), 0) AS PostedBills,
                        ISNULL(SUM(CASE WHEN IsStockPosted = 0 THEN 1 ELSE 0 END), 0) AS PendingBills
                    FROM PurchaseOrders
                    WHERE CompanyId = @CompanyId AND OutletId = @OId";
                if (!string.IsNullOrWhiteSpace(finYear))
                    statsSql += " AND FinYear = @FinYear";

                using (var cmdStats = new SqlCommand(statsSql, conn))
                {
                    cmdStats.Parameters.AddWithValue("@CompanyId", vm.CompanyId);
                    cmdStats.Parameters.AddWithValue("@OId", outletId);
                    if (!string.IsNullOrWhiteSpace(finYear))
                        cmdStats.Parameters.AddWithValue("@FinYear", finYear.Trim());
                    using var rStats = await cmdStats.ExecuteReaderAsync();
                    if (await rStats.ReadAsync())
                    {
                        vm.TotalPurchaseValue = Convert.ToDecimal(rStats["TotalValue"]);
                        vm.TotalBillsCount = Convert.ToInt32(rStats["TotalBills"]);
                        vm.PostedBillsCount = Convert.ToInt32(rStats["PostedBills"]);
                        vm.PendingBillsCount = Convert.ToInt32(rStats["PendingBills"]);
                    }
                }

                // 2. Fetch Active Suppliers Count
                using (var cmdSupp = new SqlCommand("SELECT COUNT(*) FROM MST_Supplier WHERE OutletId = @OId", conn))
                {
                    cmdSupp.Parameters.AddWithValue("@OId", outletId);
                    vm.ActiveSuppliersCount = Convert.ToInt32(await cmdSupp.ExecuteScalarAsync());
                }

                // 3. Fetch Suppliers list for filter
                vm.Suppliers = await GetSuppliersInternalAsync(conn, outletId);

                // 4. Fetch Purchase Orders List
                var sql = @"
                    SELECT 
                        po.POId, po.CompanyId, po.OutletId, po.FinYear, po.SupplierId, s.Name AS SupplierName, s.Phone AS SupplierPhone, s.GSTNumber AS SupplierGST,
                        po.InvoiceNumber, po.Status, po.PaymentStatus, po.PaymentMode,
                        ISNULL(po.SubTotal, 0) AS SubTotal, ISNULL(po.TaxAmount, 0) AS TaxAmount, ISNULL(po.TotalAmount, 0) AS TotalAmount,
                        po.OrderDate, po.ReceivedDate, ISNULL(po.IsStockPosted, 0) AS IsStockPosted, po.StockPostedAt, po.Notes,
                        (SELECT COUNT(*) FROM PurchaseOrderItems poi WHERE poi.POId = po.POId) AS TotalItemsCount
                    FROM PurchaseOrders po
                    LEFT JOIN MST_Supplier s ON po.SupplierId = s.SupplierId
                    WHERE po.CompanyId = @CompanyId AND po.OutletId = @OId";

                if (!string.IsNullOrWhiteSpace(finYear))
                {
                    sql += " AND po.FinYear = @FinYear";
                }

                if (!string.IsNullOrWhiteSpace(search))
                {
                    sql += " AND (po.InvoiceNumber LIKE @Search OR s.Name LIKE @Search OR s.Phone LIKE @Search)";
                }

                if (!string.IsNullOrWhiteSpace(status))
                {
                    if (status.Equals("Posted", StringComparison.OrdinalIgnoreCase))
                    {
                        sql += " AND po.IsStockPosted = 1";
                    }
                    else if (status.Equals("Pending", StringComparison.OrdinalIgnoreCase) || status.Equals("Draft", StringComparison.OrdinalIgnoreCase))
                    {
                        sql += " AND po.IsStockPosted = 0";
                    }
                    else
                    {
                        sql += " AND po.Status = @Status";
                    }
                }

                if (fromDate.HasValue)
                {
                    sql += " AND po.OrderDate >= @FromDate";
                }
                if (toDate.HasValue)
                {
                    sql += " AND po.OrderDate <= @ToDate";
                }

                sql += " ORDER BY po.OrderDate DESC, po.POId DESC";

                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@CompanyId", vm.CompanyId);
                    cmd.Parameters.AddWithValue("@OId", outletId);
                    if (!string.IsNullOrWhiteSpace(finYear))
                        cmd.Parameters.AddWithValue("@FinYear", finYear.Trim());
                    if (!string.IsNullOrWhiteSpace(search))
                        cmd.Parameters.AddWithValue("@Search", $"%{search.Trim()}%");
                    if (!string.IsNullOrWhiteSpace(status) && !status.Equals("Posted", StringComparison.OrdinalIgnoreCase) && !status.Equals("Pending", StringComparison.OrdinalIgnoreCase) && !status.Equals("Draft", StringComparison.OrdinalIgnoreCase))
                        cmd.Parameters.AddWithValue("@Status", status);
                    if (fromDate.HasValue)
                        cmd.Parameters.AddWithValue("@FromDate", fromDate.Value.Date);
                    if (toDate.HasValue)
                        cmd.Parameters.AddWithValue("@ToDate", toDate.Value.Date.AddDays(1).AddTicks(-1));

                    using var reader = await cmd.ExecuteReaderAsync();
                    while (await reader.ReadAsync())
                    {
                        vm.Purchases.Add(new PurchaseOrder
                        {
                            POId = (int)reader["POId"],
                            CompanyId = reader["CompanyId"] != DBNull.Value ? Convert.ToInt32(reader["CompanyId"]) : vm.CompanyId,
                            OutletId = reader["OutletId"] != DBNull.Value ? (int)reader["OutletId"] : outletId,
                            FinYear = reader["FinYear"]?.ToString() ?? FinYearHelper.GetFinYear(DateTime.Today),
                            SupplierId = reader["SupplierId"] != DBNull.Value ? (int)reader["SupplierId"] : 0,
                            SupplierName = reader["SupplierName"]?.ToString() ?? "Unknown Supplier",
                            SupplierPhone = reader["SupplierPhone"]?.ToString(),
                            SupplierGST = reader["SupplierGST"]?.ToString(),
                            InvoiceNumber = reader["InvoiceNumber"]?.ToString() ?? $"PO-{reader["POId"]}",
                            Status = reader["Status"]?.ToString() ?? "Draft",
                            PaymentStatus = reader["PaymentStatus"]?.ToString() ?? "Pending",
                            PaymentMode = reader["PaymentMode"]?.ToString() ?? "Bank Transfer",
                            SubTotal = Convert.ToDecimal(reader["SubTotal"]),
                            TaxAmount = Convert.ToDecimal(reader["TaxAmount"]),
                            TotalAmount = Convert.ToDecimal(reader["TotalAmount"]),
                            OrderDate = reader["OrderDate"] != DBNull.Value ? Convert.ToDateTime(reader["OrderDate"]) : DateTime.Now,
                            ReceivedDate = reader["ReceivedDate"] != DBNull.Value ? Convert.ToDateTime(reader["ReceivedDate"]) : null,
                            IsStockPosted = Convert.ToBoolean(reader["IsStockPosted"]),
                            StockPostedAt = reader["StockPostedAt"] != DBNull.Value ? Convert.ToDateTime(reader["StockPostedAt"]) : null,
                            Notes = reader["Notes"]?.ToString(),
                            TotalItemsCount = Convert.ToInt32(reader["TotalItemsCount"])
                        });
                    }
                }

                return ServiceResponse<PurchaseIndexViewModel>.Ok(vm);
            }
            catch (Exception ex)
            {
                return ServiceResponse<PurchaseIndexViewModel>.Fail($"Failed to load purchases: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<PurchaseOrderDetailsViewModel>> GetPurchaseDetailsAsync(int outletId, int poId)
        {
            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();
                await EnsurePurchaseSchemaAsync(conn);

                var vm = new PurchaseOrderDetailsViewModel();

                // 1. Fetch Purchase Order Header
                using (var cmd = new SqlCommand(@"
                    SELECT 
                        po.POId, po.CompanyId, po.OutletId, po.FinYear, po.SupplierId, s.Name AS SupplierName, s.Phone AS SupplierPhone, s.Email AS SupplierEmail, s.GSTNumber AS SupplierGST, s.Address AS SupplierAddress,
                        po.InvoiceNumber, po.Status, po.PaymentStatus, po.PaymentMode,
                        ISNULL(po.SubTotal, 0) AS SubTotal, ISNULL(po.TaxAmount, 0) AS TaxAmount, ISNULL(po.TotalAmount, 0) AS TotalAmount,
                        po.OrderDate, po.ReceivedDate, ISNULL(po.IsStockPosted, 0) AS IsStockPosted, po.StockPostedAt, po.Notes
                    FROM PurchaseOrders po
                    LEFT JOIN MST_Supplier s ON po.SupplierId = s.SupplierId
                    WHERE po.POId = @POId AND po.OutletId = @OId", conn))
                {
                    cmd.Parameters.AddWithValue("@POId", poId);
                    cmd.Parameters.AddWithValue("@OId", outletId);
                    using var reader = await cmd.ExecuteReaderAsync();
                    if (!await reader.ReadAsync())
                    {
                        return ServiceResponse<PurchaseOrderDetailsViewModel>.Fail("Purchase order not found.");
                    }

                    vm.PurchaseOrder = new PurchaseOrder
                    {
                        POId = (int)reader["POId"],
                        CompanyId = reader["CompanyId"] != DBNull.Value ? Convert.ToInt32(reader["CompanyId"]) : 1,
                        OutletId = reader["OutletId"] != DBNull.Value ? (int)reader["OutletId"] : outletId,
                        FinYear = reader["FinYear"]?.ToString() ?? "",
                        SupplierId = reader["SupplierId"] != DBNull.Value ? (int)reader["SupplierId"] : 0,
                        SupplierName = reader["SupplierName"]?.ToString() ?? "Unknown Supplier",
                        SupplierPhone = reader["SupplierPhone"]?.ToString(),
                        SupplierGST = reader["SupplierGST"]?.ToString(),
                        InvoiceNumber = reader["InvoiceNumber"]?.ToString() ?? $"PO-{poId}",
                        Status = reader["Status"]?.ToString() ?? "Draft",
                        PaymentStatus = reader["PaymentStatus"]?.ToString() ?? "Pending",
                        PaymentMode = reader["PaymentMode"]?.ToString() ?? "Bank Transfer",
                        SubTotal = Convert.ToDecimal(reader["SubTotal"]),
                        TaxAmount = Convert.ToDecimal(reader["TaxAmount"]),
                        TotalAmount = Convert.ToDecimal(reader["TotalAmount"]),
                        OrderDate = reader["OrderDate"] != DBNull.Value ? Convert.ToDateTime(reader["OrderDate"]) : DateTime.Now,
                        ReceivedDate = reader["ReceivedDate"] != DBNull.Value ? Convert.ToDateTime(reader["ReceivedDate"]) : null,
                        IsStockPosted = Convert.ToBoolean(reader["IsStockPosted"]),
                        StockPostedAt = reader["StockPostedAt"] != DBNull.Value ? Convert.ToDateTime(reader["StockPostedAt"]) : null,
                        Notes = reader["Notes"]?.ToString()
                    };

                    vm.Supplier = new Supplier
                    {
                        SupplierId = vm.PurchaseOrder.SupplierId,
                        Name = vm.PurchaseOrder.SupplierName,
                        Phone = reader["SupplierPhone"]?.ToString(),
                        Email = reader["SupplierEmail"]?.ToString(),
                        GSTNumber = reader["SupplierGST"]?.ToString(),
                        Address = reader["SupplierAddress"]?.ToString()
                    };
                }

                // 2. Fetch Items
                using (var cmdItems = new SqlCommand(@"
                    SELECT 
                        poi.POItemId, poi.POId, poi.MaterialId, rm.Name AS MaterialName,
                        poi.Quantity, poi.Unit, poi.CostPerUnit, ISNULL(poi.TaxPercent, 0) AS TaxPercent,
                        ISNULL(poi.TaxAmount, 0) AS TaxAmount, poi.TotalAmount
                    FROM PurchaseOrderItems poi
                    LEFT JOIN MST_Product rm ON poi.MaterialId = rm.MaterialId
                    WHERE poi.POId = @POId
                    ORDER BY poi.POItemId ASC", conn))
                {
                    cmdItems.Parameters.AddWithValue("@POId", poId);
                    using var rItems = await cmdItems.ExecuteReaderAsync();
                    while (await rItems.ReadAsync())
                    {
                        vm.PurchaseOrder.Items.Add(new PurchaseOrderItem
                        {
                            POItemId = (int)rItems["POItemId"],
                            POId = (int)rItems["POId"],
                            MaterialId = (int)rItems["MaterialId"],
                            MaterialName = rItems["MaterialName"]?.ToString() ?? "Raw Material",
                            Quantity = Convert.ToDecimal(rItems["Quantity"]),
                            Unit = rItems["Unit"]?.ToString() ?? "kg",
                            CostPerUnit = Convert.ToDecimal(rItems["CostPerUnit"]),
                            TaxPercent = Convert.ToDecimal(rItems["TaxPercent"]),
                            TaxAmount = Convert.ToDecimal(rItems["TaxAmount"]),
                            TotalAmount = Convert.ToDecimal(rItems["TotalAmount"])
                        });
                    }
                }

                // 3. Fetch Stock Postings
                using (var cmdStock = new SqlCommand(@"
                    SELECT 
                        st.TransactionId, st.OutletId, st.MaterialId, rm.Name AS MaterialName,
                        st.TransactionType, st.Quantity, st.Unit, st.PreviousStock, st.NewStock,
                        st.CostPerUnit, st.ReferenceType, st.ReferenceId, st.Notes, st.CreatedBy, st.CreatedAt
                    FROM StockTransactions st
                    LEFT JOIN MST_Product rm ON st.MaterialId = rm.MaterialId
                    WHERE st.OutletId = @OId AND st.ReferenceType = 'PURCHASE_ORDER' AND st.ReferenceId = @POId
                    ORDER BY st.TransactionId ASC", conn))
                {
                    cmdStock.Parameters.AddWithValue("@OId", outletId);
                    cmdStock.Parameters.AddWithValue("@POId", poId);
                    using var rStock = await cmdStock.ExecuteReaderAsync();
                    while (await rStock.ReadAsync())
                    {
                        vm.RelatedStockTransactions.Add(new StockTransaction
                        {
                            TransactionId = (int)rStock["TransactionId"],
                            OutletId = (int)rStock["OutletId"],
                            MaterialId = (int)rStock["MaterialId"],
                            MaterialName = rStock["MaterialName"]?.ToString() ?? "Item",
                            TransactionType = rStock["TransactionType"]?.ToString() ?? "PURCHASE_IN",
                            Quantity = Convert.ToDecimal(rStock["Quantity"]),
                            Unit = rStock["Unit"]?.ToString() ?? "kg",
                            PreviousStock = rStock["PreviousStock"] != DBNull.Value ? Convert.ToDecimal(rStock["PreviousStock"]) : null,
                            NewStock = rStock["NewStock"] != DBNull.Value ? Convert.ToDecimal(rStock["NewStock"]) : null,
                            CostPerUnit = rStock["CostPerUnit"] != DBNull.Value ? Convert.ToDecimal(rStock["CostPerUnit"]) : null,
                            ReferenceType = rStock["ReferenceType"]?.ToString(),
                            ReferenceId = rStock["ReferenceId"] != DBNull.Value ? Convert.ToInt32(rStock["ReferenceId"]) : null,
                            Notes = rStock["Notes"]?.ToString(),
                            CreatedBy = rStock["CreatedBy"]?.ToString(),
                            CreatedAt = Convert.ToDateTime(rStock["CreatedAt"])
                        });
                    }
                }

                return ServiceResponse<PurchaseOrderDetailsViewModel>.Ok(vm);
            }
            catch (Exception ex)
            {
                return ServiceResponse<PurchaseOrderDetailsViewModel>.Fail($"Failed to load purchase details: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<PurchaseOrderCreatePageViewModel>> GetCreatePageDataAsync(int outletId)
        {
            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();
                await EnsurePurchaseSchemaAsync(conn);

                int companyId = await GetCompanyIdForOutletAsync(conn, outletId);
                DateTime today = DateTime.Today;
                string finYear = FinYearHelper.GetFinYear(today);
                string nextInv = await GenerateNextPurchaseInvoiceNumberAsync(conn, companyId, outletId, today);

                var vm = new PurchaseOrderCreatePageViewModel
                {
                    CompanyId = companyId,
                    FinYear = finYear,
                    NextInvoiceNumber = nextInv,
                    Suppliers = await GetSuppliersInternalAsync(conn, outletId)
                };
                vm.Form.CompanyId = companyId;
                vm.Form.FinYear = finYear;
                vm.Form.InvoiceNumber = nextInv;

                // Fetch Raw Materials
                using (var cmd = new SqlCommand(@"
                    SELECT MaterialId, Name, Unit, CurrentStock, CostPerUnit 
                    FROM MST_Product 
                    WHERE OutletId = @OId 
                    ORDER BY Name ASC", conn))
                {
                    cmd.Parameters.AddWithValue("@OId", outletId);
                    using var r = await cmd.ExecuteReaderAsync();
                    while (await r.ReadAsync())
                    {
                        vm.RawMaterials.Add(new RawMaterial
                        {
                            MaterialId = (int)r["MaterialId"],
                            Name = r["Name"].ToString()!,
                            Unit = r["Unit"].ToString()!,
                            CurrentStock = Convert.ToDecimal(r["CurrentStock"]),
                            CostPerUnit = Convert.ToDecimal(r["CostPerUnit"])
                        });
                    }
                }

                return ServiceResponse<PurchaseOrderCreatePageViewModel>.Ok(vm);
            }
            catch (Exception ex)
            {
                return ServiceResponse<PurchaseOrderCreatePageViewModel>.Fail($"Failed to load create page: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<(string InvoiceNumber, string FinYear, int CompanyId)>> GetNextInvoiceNumberAsync(int outletId, DateTime invoiceDate)
        {
            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();
                await EnsurePurchaseSchemaAsync(conn);

                int companyId = await GetCompanyIdForOutletAsync(conn, outletId);
                string finYear = FinYearHelper.GetFinYear(invoiceDate);
                string nextInv = await GenerateNextPurchaseInvoiceNumberAsync(conn, companyId, outletId, invoiceDate);
                return ServiceResponse<(string, string, int)>.Ok((nextInv, finYear, companyId));
            }
            catch (Exception ex)
            {
                return ServiceResponse<(string, string, int)>.Fail($"Failed to generate invoice number: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<int>> CreatePurchaseOrderAsync(int outletId, int userId, string userName, PurchaseOrderCreateDto dto)
        {
            if (dto == null || dto.Items == null || !dto.Items.Any())
                return ServiceResponse<int>.Fail("Please add at least one raw material to the purchase bill.");

            using var conn = _db.GetConnection();
            await conn.OpenAsync();
            await EnsurePurchaseSchemaAsync(conn);
            using var tx = conn.BeginTransaction();

            try
            {
                int companyId = dto.CompanyId > 0 ? dto.CompanyId : await GetCompanyIdForOutletAsync(conn, outletId, tx);
                string finYear = string.IsNullOrWhiteSpace(dto.FinYear)
                    ? FinYearHelper.GetFinYear(dto.InvoiceDate)
                    : dto.FinYear.Trim();

                // Always generate/maintain PB-MMM-NN monthly sequence atomically when blank or using PB- auto-series
                string rawInv = (dto.InvoiceNumber ?? string.Empty).Trim();
                string invoiceNumber = (string.IsNullOrWhiteSpace(rawInv) || rawInv.StartsWith("PB-", StringComparison.OrdinalIgnoreCase))
                    ? await GenerateNextPurchaseInvoiceNumberAsync(conn, companyId, outletId, dto.InvoiceDate, tx)
                    : rawInv;

                // Duplicate invoice guard for same Supplier + Company + Financial Year
                using (var dupInv = new SqlCommand(
                    @"SELECT COUNT(1) FROM PurchaseOrders
                      WHERE CompanyId = @CId AND FinYear = @FY AND SupplierId = @SupId AND LOWER(InvoiceNumber) = LOWER(@InvNo)", conn, tx))
                {
                    dupInv.Parameters.AddWithValue("@CId", companyId);
                    dupInv.Parameters.AddWithValue("@FY", finYear);
                    dupInv.Parameters.AddWithValue("@SupId", dto.SupplierId);
                    dupInv.Parameters.AddWithValue("@InvNo", invoiceNumber);
                    if (Convert.ToInt32(await dupInv.ExecuteScalarAsync()) > 0)
                    {
                        await tx.RollbackAsync();
                        return ServiceResponse<int>.Fail($"Invoice '{invoiceNumber}' already exists for this supplier in FY {finYear}.");
                    }
                }
                dto.InvoiceNumber = invoiceNumber;

                // Calculate item-level totals
                decimal subTotal = 0;
                decimal totalTax = 0;

                var calculatedItems = new List<(PurchaseOrderItemCreateDto item, decimal lineSub, decimal lineTax, decimal lineTotal)>();
                foreach (var item in dto.Items)
                {
                    var lineSub = Math.Round(item.Quantity * item.CostPerUnit, 2);
                    var lineTax = Math.Round(lineSub * (item.TaxPercent / 100m), 2);
                    var lineTotal = lineSub + lineTax;

                    subTotal += lineSub;
                    totalTax += lineTax;
                    calculatedItems.Add((item, lineSub, lineTax, lineTotal));
                }

                decimal grandTotal = subTotal + totalTax;
                bool postStock = dto.PostStockImmediately;
                string status = postStock ? "Received" : "Draft";

                // 1. Insert PurchaseOrders
                int poId;
                using (var cmd = new SqlCommand(@"
                    INSERT INTO PurchaseOrders (
                        CompanyId, OutletId, FinYear, SupplierId, InvoiceNumber, Status, PaymentStatus, PaymentMode,
                        SubTotal, TaxAmount, TotalAmount, OrderDate, ReceivedDate, IsStockPosted, StockPostedAt, Notes
                    )
                    VALUES (
                        @CompanyId, @OId, @FinYear, @SuppId, @InvNo, @Status, @PayStatus, @PayMode,
                        @SubTotal, @TaxAmt, @TotalAmt, @OrderDate, @RecDate, @IsStock, @StockAt, @Notes
                    );
                    SELECT SCOPE_IDENTITY();", conn, tx))
                {
                    cmd.Parameters.AddWithValue("@CompanyId", companyId);
                    cmd.Parameters.AddWithValue("@OId", outletId);
                    cmd.Parameters.AddWithValue("@FinYear", finYear);
                    cmd.Parameters.AddWithValue("@SuppId", dto.SupplierId);
                    cmd.Parameters.AddWithValue("@InvNo", invoiceNumber);
                    cmd.Parameters.AddWithValue("@Status", status);
                    cmd.Parameters.AddWithValue("@PayStatus", dto.PaymentStatus);
                    cmd.Parameters.AddWithValue("@PayMode", dto.PaymentMode ?? "Bank Transfer");
                    cmd.Parameters.AddWithValue("@SubTotal", subTotal);
                    cmd.Parameters.AddWithValue("@TaxAmt", totalTax);
                    cmd.Parameters.AddWithValue("@TotalAmt", grandTotal);
                    cmd.Parameters.AddWithValue("@OrderDate", dto.InvoiceDate);
                    cmd.Parameters.AddWithValue("@RecDate", postStock ? (object)DateTime.Now : DBNull.Value);
                    cmd.Parameters.AddWithValue("@IsStock", postStock ? 1 : 0);
                    cmd.Parameters.AddWithValue("@StockAt", postStock ? (object)DateTime.Now : DBNull.Value);
                    cmd.Parameters.AddWithValue("@Notes", (object?)dto.Notes ?? DBNull.Value);

                    var idScalar = await cmd.ExecuteScalarAsync();
                    poId = Convert.ToInt32(idScalar);
                }

                // 2. Insert Items & Perform Stock Posting if requested
                foreach (var (item, lineSub, lineTax, lineTotal) in calculatedItems)
                {
                    using (var cmdItem = new SqlCommand(@"
                        INSERT INTO PurchaseOrderItems (POId, MaterialId, Quantity, Unit, CostPerUnit, TaxPercent, TaxAmount, TotalAmount)
                        VALUES (@POId, @MId, @Qty, @Unit, @Cost, @TaxPct, @TaxAmt, @TotalAmt);", conn, tx))
                    {
                        cmdItem.Parameters.AddWithValue("@POId", poId);
                        cmdItem.Parameters.AddWithValue("@MId", item.MaterialId);
                        cmdItem.Parameters.AddWithValue("@Qty", item.Quantity);
                        cmdItem.Parameters.AddWithValue("@Unit", item.Unit);
                        cmdItem.Parameters.AddWithValue("@Cost", item.CostPerUnit);
                        cmdItem.Parameters.AddWithValue("@TaxPct", item.TaxPercent);
                        cmdItem.Parameters.AddWithValue("@TaxAmt", lineTax);
                        cmdItem.Parameters.AddWithValue("@TotalAmt", lineTotal);
                        await cmdItem.ExecuteNonQueryAsync();
                    }

                    // Direct Stock Posting
                    if (postStock)
                    {
                        decimal prevStock = 0;
                        using (var cmdGetStock = new SqlCommand("SELECT CurrentStock FROM MST_Product WHERE MaterialId = @MId AND OutletId = @OId", conn, tx))
                        {
                            cmdGetStock.Parameters.AddWithValue("@MId", item.MaterialId);
                            cmdGetStock.Parameters.AddWithValue("@OId", outletId);
                            var scalar = await cmdGetStock.ExecuteScalarAsync();
                            if (scalar != null && scalar != DBNull.Value)
                                prevStock = Convert.ToDecimal(scalar);
                        }

                        decimal newStock = prevStock + item.Quantity;

                        // Update Raw Material Stock & latest CostPerUnit
                        using (var cmdUpd = new SqlCommand(@"
                            UPDATE MST_Product 
                            SET CurrentStock = CurrentStock + @Qty,
                                CostPerUnit = @NewCost
                            WHERE MaterialId = @MId AND OutletId = @OId", conn, tx))
                        {
                            cmdUpd.Parameters.AddWithValue("@Qty", item.Quantity);
                            cmdUpd.Parameters.AddWithValue("@NewCost", item.CostPerUnit);
                            cmdUpd.Parameters.AddWithValue("@MId", item.MaterialId);
                            cmdUpd.Parameters.AddWithValue("@OId", outletId);
                            await cmdUpd.ExecuteNonQueryAsync();
                        }

                        // Audit in StockTransactions
                        using (var cmdTx = new SqlCommand(@"
                            INSERT INTO StockTransactions (
                                CompanyId, OutletId, FinYear, MaterialId, TransactionType, Quantity, Unit, PreviousStock, NewStock, CostPerUnit,
                                ReferenceType, ReferenceId, Notes, CreatedBy, CreatedAt
                            )
                            VALUES (
                                @CompanyId, @OId, @FinYear, @MId, 'PURCHASE_IN', @Qty, @Unit, @PrevStock, @NewStock, @Cost,
                                'PURCHASE_ORDER', @POId, @Notes, @CreatedBy, GETDATE()
                            )", conn, tx))
                        {
                            cmdTx.Parameters.AddWithValue("@CompanyId", companyId);
                            cmdTx.Parameters.AddWithValue("@OId", outletId);
                            cmdTx.Parameters.AddWithValue("@FinYear", finYear);
                            cmdTx.Parameters.AddWithValue("@MId", item.MaterialId);
                            cmdTx.Parameters.AddWithValue("@Qty", item.Quantity);
                            cmdTx.Parameters.AddWithValue("@Unit", item.Unit);
                            cmdTx.Parameters.AddWithValue("@PrevStock", prevStock);
                            cmdTx.Parameters.AddWithValue("@NewStock", newStock);
                            cmdTx.Parameters.AddWithValue("@Cost", item.CostPerUnit);
                            cmdTx.Parameters.AddWithValue("@POId", poId);
                            cmdTx.Parameters.AddWithValue("@Notes", $"Purchase Invoice #{invoiceNumber} (FY {finYear})");
                            cmdTx.Parameters.AddWithValue("@CreatedBy", string.IsNullOrWhiteSpace(userName) ? "System" : userName);
                            await cmdTx.ExecuteNonQueryAsync();
                        }
                    }
                }

                await tx.CommitAsync();

                string msg = postStock
                    ? $"Purchase bill #{dto.InvoiceNumber} saved and stock successfully posted to inventory!"
                    : $"Purchase bill #{dto.InvoiceNumber} saved as draft.";

                return ServiceResponse<int>.Ok(poId, msg);
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                return ServiceResponse<int>.Fail($"Failed to create purchase order: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<bool>> PostStockAsync(int outletId, int poId, string userName)
        {
            using var conn = _db.GetConnection();
            await conn.OpenAsync();
            await EnsurePurchaseSchemaAsync(conn);
            using var tx = conn.BeginTransaction();

            try
            {
                // Check if already posted
                string invoiceNumber = "";
                bool alreadyPosted = false;
                int companyId = 1;
                string finYear = FinYearHelper.GetFinYear(DateTime.Today);
                using (var cmdCheck = new SqlCommand("SELECT InvoiceNumber, IsStockPosted, ISNULL(CompanyId, 1) AS CompanyId, FinYear, OrderDate FROM PurchaseOrders WHERE POId = @POId AND OutletId = @OId", conn, tx))
                {
                    cmdCheck.Parameters.AddWithValue("@POId", poId);
                    cmdCheck.Parameters.AddWithValue("@OId", outletId);
                    using var r = await cmdCheck.ExecuteReaderAsync();
                    if (!await r.ReadAsync())
                        return ServiceResponse<bool>.Fail("Purchase order not found.");

                    invoiceNumber = r["InvoiceNumber"]?.ToString() ?? $"PO-{poId}";
                    alreadyPosted = Convert.ToBoolean(r["IsStockPosted"]);
                    companyId = Convert.ToInt32(r["CompanyId"]);
                    var dbFy = r["FinYear"]?.ToString();
                    if (!string.IsNullOrWhiteSpace(dbFy))
                        finYear = dbFy;
                    else if (r["OrderDate"] != DBNull.Value)
                        finYear = FinYearHelper.GetFinYear(Convert.ToDateTime(r["OrderDate"]));
                }

                if (alreadyPosted)
                    return ServiceResponse<bool>.Fail("Stock for this purchase bill has already been posted to inventory.");

                // Read items
                var items = new List<(int materialId, decimal quantity, string unit, decimal costPerUnit)>();
                using (var cmdItems = new SqlCommand("SELECT MaterialId, Quantity, Unit, CostPerUnit FROM PurchaseOrderItems WHERE POId = @POId", conn, tx))
                {
                    cmdItems.Parameters.AddWithValue("@POId", poId);
                    using var rItems = await cmdItems.ExecuteReaderAsync();
                    while (await rItems.ReadAsync())
                    {
                        items.Add((
                            (int)rItems["MaterialId"],
                            Convert.ToDecimal(rItems["Quantity"]),
                            rItems["Unit"]?.ToString() ?? "kg",
                            Convert.ToDecimal(rItems["CostPerUnit"])
                        ));
                    }
                }

                if (!items.Any())
                    return ServiceResponse<bool>.Fail("No items found in this purchase order.");

                // Post stock for each item
                foreach (var item in items)
                {
                    decimal prevStock = 0;
                    using (var cmdGetStock = new SqlCommand("SELECT CurrentStock FROM MST_Product WHERE MaterialId = @MId AND OutletId = @OId", conn, tx))
                    {
                        cmdGetStock.Parameters.AddWithValue("@MId", item.materialId);
                        cmdGetStock.Parameters.AddWithValue("@OId", outletId);
                        var scalar = await cmdGetStock.ExecuteScalarAsync();
                        if (scalar != null && scalar != DBNull.Value)
                            prevStock = Convert.ToDecimal(scalar);
                    }

                    decimal newStock = prevStock + item.quantity;

                    using (var cmdUpd = new SqlCommand(@"
                        UPDATE MST_Product 
                        SET CurrentStock = CurrentStock + @Qty,
                            CostPerUnit = @NewCost
                        WHERE MaterialId = @MId AND OutletId = @OId", conn, tx))
                    {
                        cmdUpd.Parameters.AddWithValue("@Qty", item.quantity);
                        cmdUpd.Parameters.AddWithValue("@NewCost", item.costPerUnit);
                        cmdUpd.Parameters.AddWithValue("@MId", item.materialId);
                        cmdUpd.Parameters.AddWithValue("@OId", outletId);
                        await cmdUpd.ExecuteNonQueryAsync();
                    }

                    using (var cmdTx = new SqlCommand(@"
                        INSERT INTO StockTransactions (
                            CompanyId, OutletId, FinYear, MaterialId, TransactionType, Quantity, Unit, PreviousStock, NewStock, CostPerUnit,
                            ReferenceType, ReferenceId, Notes, CreatedBy, CreatedAt
                        )
                        VALUES (
                            @CompanyId, @OId, @FinYear, @MId, 'PURCHASE_IN', @Qty, @Unit, @PrevStock, @NewStock, @Cost,
                            'PURCHASE_ORDER', @POId, @Notes, @CreatedBy, GETDATE()
                        )", conn, tx))
                    {
                        cmdTx.Parameters.AddWithValue("@CompanyId", companyId);
                        cmdTx.Parameters.AddWithValue("@OId", outletId);
                        cmdTx.Parameters.AddWithValue("@FinYear", finYear);
                        cmdTx.Parameters.AddWithValue("@MId", item.materialId);
                        cmdTx.Parameters.AddWithValue("@Qty", item.quantity);
                        cmdTx.Parameters.AddWithValue("@Unit", item.unit);
                        cmdTx.Parameters.AddWithValue("@PrevStock", prevStock);
                        cmdTx.Parameters.AddWithValue("@NewStock", newStock);
                        cmdTx.Parameters.AddWithValue("@Cost", item.costPerUnit);
                        cmdTx.Parameters.AddWithValue("@POId", poId);
                        cmdTx.Parameters.AddWithValue("@Notes", $"Stock Posted from Purchase Invoice #{invoiceNumber}");
                        cmdTx.Parameters.AddWithValue("@CreatedBy", string.IsNullOrWhiteSpace(userName) ? "System" : userName);
                        await cmdTx.ExecuteNonQueryAsync();
                    }
                }

                // Update Purchase Order status
                using (var cmdUpdatePO = new SqlCommand(@"
                    UPDATE PurchaseOrders 
                    SET IsStockPosted = 1, 
                        Status = 'Received', 
                        ReceivedDate = GETDATE(), 
                        StockPostedAt = GETDATE() 
                    WHERE POId = @POId AND OutletId = @OId", conn, tx))
                {
                    cmdUpdatePO.Parameters.AddWithValue("@POId", poId);
                    cmdUpdatePO.Parameters.AddWithValue("@OId", outletId);
                    await cmdUpdatePO.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();
                return ServiceResponse<bool>.Ok(true, $"Stock from invoice #{invoiceNumber} successfully posted to inventory!");
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                return ServiceResponse<bool>.Fail($"Failed to post stock: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<List<StockTransaction>>> GetStockHistoryAsync(int outletId, int? materialId, int limit = 100)
        {
            try
            {
                var list = new List<StockTransaction>();
                using var conn = _db.GetConnection();
                await conn.OpenAsync();

                var sql = @"
                    SELECT TOP (@Limit)
                        st.TransactionId, ISNULL(st.CompanyId, 1) AS CompanyId, st.OutletId, ISNULL(st.FinYear, '') AS FinYear, st.MaterialId, rm.Name AS MaterialName,
                        st.TransactionType, st.Quantity, st.Unit, st.PreviousStock, st.NewStock,
                        st.CostPerUnit, st.ReferenceType, st.ReferenceId, st.Notes, st.CreatedBy, st.CreatedAt
                    FROM StockTransactions st
                    LEFT JOIN MST_Product rm ON st.MaterialId = rm.MaterialId
                    WHERE st.OutletId = @OId";

                if (materialId.HasValue)
                {
                    sql += " AND st.MaterialId = @MId";
                }

                sql += " ORDER BY st.TransactionId DESC";

                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@OId", outletId);
                cmd.Parameters.AddWithValue("@Limit", limit);
                if (materialId.HasValue)
                    cmd.Parameters.AddWithValue("@MId", materialId.Value);

                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    list.Add(new StockTransaction
                    {
                        TransactionId = (int)reader["TransactionId"],
                        CompanyId = Convert.ToInt32(reader["CompanyId"]),
                        OutletId = (int)reader["OutletId"],
                        FinYear = reader["FinYear"]?.ToString() ?? "",
                        MaterialId = (int)reader["MaterialId"],
                        MaterialName = reader["MaterialName"]?.ToString() ?? "Material",
                        TransactionType = reader["TransactionType"]?.ToString() ?? "PURCHASE_IN",
                        Quantity = Convert.ToDecimal(reader["Quantity"]),
                        Unit = reader["Unit"]?.ToString() ?? "kg",
                        PreviousStock = reader["PreviousStock"] != DBNull.Value ? Convert.ToDecimal(reader["PreviousStock"]) : null,
                        NewStock = reader["NewStock"] != DBNull.Value ? Convert.ToDecimal(reader["NewStock"]) : null,
                        CostPerUnit = reader["CostPerUnit"] != DBNull.Value ? Convert.ToDecimal(reader["CostPerUnit"]) : null,
                        ReferenceType = reader["ReferenceType"]?.ToString(),
                        ReferenceId = reader["ReferenceId"] != DBNull.Value ? Convert.ToInt32(reader["ReferenceId"]) : null,
                        Notes = reader["Notes"]?.ToString(),
                        CreatedBy = reader["CreatedBy"]?.ToString(),
                        CreatedAt = Convert.ToDateTime(reader["CreatedAt"])
                    });
                }

                return ServiceResponse<List<StockTransaction>>.Ok(list);
            }
            catch (Exception ex)
            {
                return ServiceResponse<List<StockTransaction>>.Fail($"Failed to fetch stock history: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<List<Supplier>>> GetSuppliersAsync(int outletId)
        {
            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();
                var suppliers = await GetSuppliersInternalAsync(conn, outletId);
                return ServiceResponse<List<Supplier>>.Ok(suppliers);
            }
            catch (Exception ex)
            {
                return ServiceResponse<List<Supplier>>.Fail($"Failed to fetch suppliers: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<int>> CreateSupplierAsync(int outletId, Supplier supplier)
        {
            return await SaveSupplierAsync(outletId, supplier);
        }

        public async Task<ServiceResponse<int>> SaveSupplierAsync(int outletId, Supplier supplier)
        {
            if (supplier == null || string.IsNullOrWhiteSpace(supplier.Name))
                return ServiceResponse<int>.Fail("Vendor name is required.");

            string name = supplier.Name.Trim();
            string? phone = string.IsNullOrWhiteSpace(supplier.Phone) ? null : supplier.Phone.Trim();
            string? email = string.IsNullOrWhiteSpace(supplier.Email) ? null : supplier.Email.Trim();
            string? gst = string.IsNullOrWhiteSpace(supplier.GSTNumber) ? null : supplier.GSTNumber.Trim().ToUpperInvariant();
            string? address = string.IsNullOrWhiteSpace(supplier.Address) ? null : supplier.Address.Trim();

            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();

                // Duplicate vendor name guard within outlet
                using (var dupCmd = new SqlCommand(
                    "SELECT COUNT(1) FROM MST_Supplier WHERE OutletId = @OId AND LOWER(Name) = LOWER(@N) AND SupplierId <> @Id", conn))
                {
                    dupCmd.Parameters.AddWithValue("@OId", outletId);
                    dupCmd.Parameters.AddWithValue("@N", name);
                    dupCmd.Parameters.AddWithValue("@Id", supplier.SupplierId);
                    if (Convert.ToInt32(await dupCmd.ExecuteScalarAsync()) > 0)
                        return ServiceResponse<int>.Fail($"Vendor '{name}' already exists.");
                }

                if (supplier.SupplierId > 0)
                {
                    using var updCmd = new SqlCommand(@"
                        UPDATE MST_Supplier
                        SET Name = @N, Phone = @P, Email = @E, GSTNumber = @GST, Address = @Addr
                        WHERE SupplierId = @Id AND OutletId = @OId", conn);
                    updCmd.Parameters.AddWithValue("@Id", supplier.SupplierId);
                    updCmd.Parameters.AddWithValue("@OId", outletId);
                    updCmd.Parameters.AddWithValue("@N", name);
                    updCmd.Parameters.AddWithValue("@P", (object?)phone ?? DBNull.Value);
                    updCmd.Parameters.AddWithValue("@E", (object?)email ?? DBNull.Value);
                    updCmd.Parameters.AddWithValue("@GST", (object?)gst ?? DBNull.Value);
                    updCmd.Parameters.AddWithValue("@Addr", (object?)address ?? DBNull.Value);

                    int affected = await updCmd.ExecuteNonQueryAsync();
                    if (affected == 0)
                        return ServiceResponse<int>.Fail("Vendor not found for this outlet.");

                    return ServiceResponse<int>.Ok(supplier.SupplierId, $"Vendor '{name}' updated successfully.");
                }
                else
                {
                    using var insCmd = new SqlCommand(@"
                        INSERT INTO MST_Supplier (OutletId, Name, Phone, Email, GSTNumber, Address)
                        VALUES (@OId, @N, @P, @E, @GST, @Addr);
                        SELECT SCOPE_IDENTITY();", conn);

                    insCmd.Parameters.AddWithValue("@OId", outletId);
                    insCmd.Parameters.AddWithValue("@N", name);
                    insCmd.Parameters.AddWithValue("@P", (object?)phone ?? DBNull.Value);
                    insCmd.Parameters.AddWithValue("@E", (object?)email ?? DBNull.Value);
                    insCmd.Parameters.AddWithValue("@GST", (object?)gst ?? DBNull.Value);
                    insCmd.Parameters.AddWithValue("@Addr", (object?)address ?? DBNull.Value);

                    int id = Convert.ToInt32(await insCmd.ExecuteScalarAsync());
                    return ServiceResponse<int>.Ok(id, $"Vendor '{name}' added successfully.");
                }
            }
            catch (Exception ex)
            {
                return ServiceResponse<int>.Fail($"Failed to save vendor: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<bool>> DeleteSupplierAsync(int outletId, int supplierId)
        {
            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();

                using (var chkCmd = new SqlCommand(
                    "SELECT COUNT(1) FROM PurchaseOrders WHERE OutletId = @OId AND SupplierId = @Id", conn))
                {
                    chkCmd.Parameters.AddWithValue("@OId", outletId);
                    chkCmd.Parameters.AddWithValue("@Id", supplierId);
                    int poCount = Convert.ToInt32(await chkCmd.ExecuteScalarAsync());
                    if (poCount > 0)
                        return ServiceResponse<bool>.Fail($"Cannot delete vendor because {poCount} purchase bill(s) are linked to it.");
                }

                using var delCmd = new SqlCommand(
                    "DELETE FROM MST_Supplier WHERE SupplierId = @Id AND OutletId = @OId", conn);
                delCmd.Parameters.AddWithValue("@Id", supplierId);
                delCmd.Parameters.AddWithValue("@OId", outletId);
                int affected = await delCmd.ExecuteNonQueryAsync();
                if (affected == 0)
                    return ServiceResponse<bool>.Fail("Vendor not found.");

                return ServiceResponse<bool>.Ok(true, "Vendor deleted successfully.");
            }
            catch (Exception ex)
            {
                return ServiceResponse<bool>.Fail($"Failed to delete vendor: {ex.Message}");
            }
        }

        private async Task<List<Supplier>> GetSuppliersInternalAsync(SqlConnection conn, int outletId)
        {
            var list = new List<Supplier>();
            using var cmd = new SqlCommand("SELECT SupplierId, OutletId, Name, Phone, Email, GSTNumber, Address FROM MST_Supplier WHERE OutletId = @OId ORDER BY Name ASC", conn);
            cmd.Parameters.AddWithValue("@OId", outletId);
            using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                list.Add(new Supplier
                {
                    SupplierId = (int)r["SupplierId"],
                    OutletId = r["OutletId"] != DBNull.Value ? (int)r["OutletId"] : outletId,
                    Name = r["Name"].ToString()!,
                    Phone = r["Phone"]?.ToString(),
                    Email = r["Email"]?.ToString(),
                    GSTNumber = r["GSTNumber"]?.ToString(),
                    Address = r["Address"]?.ToString()
                });
            }
            return list;
        }
    }
}
