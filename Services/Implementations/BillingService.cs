using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using SharvayaPetPooja.Common;
using SharvayaPetPooja.Helpers;
using SharvayaPetPooja.Models;
using SharvayaPetPooja.Models.DTOs;
using SharvayaPetPooja.Models.ViewModels;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Services.Implementations
{
    public class BillingService : IBillingService
    {
        private readonly DatabaseHelper _db;
        private static volatile bool _orderSchemaEnsured = false;

        public BillingService(DatabaseHelper db) => _db = db;

        private static async Task EnsureOrderSchemaAsync(SqlConnection conn)
        {
            if (_orderSchemaEnsured) return;

            const string ddlSql = @"
                IF COL_LENGTH('dbo.MST_Outlet', 'CompanyId') IS NULL
                    ALTER TABLE dbo.MST_Outlet ADD CompanyId INT NOT NULL CONSTRAINT DF_MST_Outlet_CompanyId_Ord DEFAULT 1;

                IF COL_LENGTH('dbo.Orders', 'CompanyId') IS NULL
                    ALTER TABLE dbo.Orders ADD CompanyId INT NOT NULL CONSTRAINT DF_Orders_CompanyId DEFAULT 1;

                IF COL_LENGTH('dbo.Orders', 'FinYear') IS NULL
                    ALTER TABLE dbo.Orders ADD FinYear NVARCHAR(20) NOT NULL CONSTRAINT DF_Orders_FinYear DEFAULT '';

                IF COL_LENGTH('dbo.Orders', 'OrderNumber') IS NULL
                    ALTER TABLE dbo.Orders ADD OrderNumber NVARCHAR(50) NOT NULL CONSTRAINT DF_Orders_OrderNumber DEFAULT '';

                IF COL_LENGTH('dbo.StockTransactions', 'CompanyId') IS NULL
                    ALTER TABLE dbo.StockTransactions ADD CompanyId INT NOT NULL CONSTRAINT DF_StockTransactions_CompanyId_Ord DEFAULT 1;

                IF COL_LENGTH('dbo.StockTransactions', 'FinYear') IS NULL
                    ALTER TABLE dbo.StockTransactions ADD FinYear NVARCHAR(20) NOT NULL CONSTRAINT DF_StockTransactions_FinYear_Ord DEFAULT '';";

            using (var ddlCmd = new SqlCommand(ddlSql, conn))
            {
                await ddlCmd.ExecuteNonQueryAsync();
            }

            const string backfillSql = @"
                UPDATE dbo.Orders
                SET FinYear = CASE
                    WHEN MONTH(ISNULL(CreatedAt, GETDATE())) >= 4
                        THEN CAST(YEAR(ISNULL(CreatedAt, GETDATE())) AS VARCHAR(4)) + '-' + CAST(YEAR(ISNULL(CreatedAt, GETDATE())) + 1 AS VARCHAR(4))
                    ELSE CAST(YEAR(ISNULL(CreatedAt, GETDATE())) - 1 AS VARCHAR(4)) + '-' + CAST(YEAR(ISNULL(CreatedAt, GETDATE())) AS VARCHAR(4))
                END
                WHERE FinYear IS NULL OR LTRIM(RTRIM(FinYear)) = '';

                ;WITH MissingOrd AS (
                    SELECT
                        o.OrderId,
                        'ORD-' + UPPER(LEFT(DATENAME(MONTH, ISNULL(o.CreatedAt, GETDATE())), 3)) + '-' +
                        RIGHT('000' + CAST(
                            ROW_NUMBER() OVER (
                                PARTITION BY o.CompanyId, o.OutletId, o.FinYear, YEAR(ISNULL(o.CreatedAt, GETDATE())), MONTH(ISNULL(o.CreatedAt, GETDATE()))
                                ORDER BY o.OrderId
                            ) + ISNULL((
                                SELECT MAX(TRY_CAST(SUBSTRING(o2.OrderNumber, 9, 20) AS INT))
                                FROM dbo.Orders o2
                                WHERE o2.CompanyId = o.CompanyId
                                  AND o2.OutletId = o.OutletId
                                  AND o2.FinYear = o.FinYear
                                  AND YEAR(ISNULL(o2.CreatedAt, GETDATE())) = YEAR(ISNULL(o.CreatedAt, GETDATE()))
                                  AND MONTH(ISNULL(o2.CreatedAt, GETDATE())) = MONTH(ISNULL(o.CreatedAt, GETDATE()))
                                  AND o2.OrderNumber LIKE 'ORD-[A-Za-z][A-Za-z][A-Za-z]-%'
                            ), 0) AS VARCHAR(10)
                        ), 3) AS NewOrdNo
                    FROM dbo.Orders o
                    WHERE o.OrderNumber IS NULL OR LTRIM(RTRIM(o.OrderNumber)) = ''
                )
                UPDATE o
                SET o.OrderNumber = m.NewOrdNo
                FROM dbo.Orders o
                INNER JOIN MissingOrd m ON o.OrderId = m.OrderId;

                UPDATE dbo.Orders
                SET OrderNumber = UPPER(OrderNumber)
                WHERE OrderNumber LIKE 'ORD-[A-Za-z][A-Za-z][A-Za-z]-%'
                  AND OrderNumber COLLATE Latin1_General_CS_AS <> UPPER(OrderNumber);";

            using (var backfillCmd = new SqlCommand(backfillSql, conn))
            {
                await backfillCmd.ExecuteNonQueryAsync();
            }

            _orderSchemaEnsured = true;
        }

        private static async Task<int> GetCompanyIdForOutletAsync(SqlConnection conn, int outletId, SqlTransaction? tx = null)
        {
            using var cmd = new SqlCommand("SELECT ISNULL(CompanyId, 1) FROM MST_Outlet WHERE OutletId = @OId", conn, tx);
            cmd.Parameters.AddWithValue("@OId", outletId);
            var scalar = await cmd.ExecuteScalarAsync();
            return scalar != null && scalar != DBNull.Value ? Convert.ToInt32(scalar) : 1;
        }

        private static async Task<string> GenerateNextOrderNumberAsync(
            SqlConnection conn, int companyId, int outletId, DateTime orderDate, SqlTransaction? tx = null)
        {
            string finYear = FinYearHelper.GetFinYear(orderDate);
            string prefix = FinYearHelper.GetOrderMonthPrefix(orderDate); // e.g. "ORD-Dec-"

            using var cmd = new SqlCommand(@"
                SELECT ISNULL(MAX(TRY_CAST(SUBSTRING(OrderNumber, LEN(@Prefix) + 1, 20) AS INT)), 0)
                FROM Orders WITH (UPDLOCK, HOLDLOCK)
                WHERE CompanyId = @CompanyId
                  AND OutletId = @OId
                  AND FinYear = @FinYear
                  AND YEAR(CreatedAt) = @Yr
                  AND MONTH(CreatedAt) = @Mo
                  AND OrderNumber LIKE @PrefixLike;", conn, tx);

            cmd.Parameters.AddWithValue("@Prefix", prefix);
            cmd.Parameters.AddWithValue("@PrefixLike", prefix + "%");
            cmd.Parameters.AddWithValue("@CompanyId", companyId);
            cmd.Parameters.AddWithValue("@OId", outletId);
            cmd.Parameters.AddWithValue("@FinYear", finYear);
            cmd.Parameters.AddWithValue("@Yr", orderDate.Year);
            cmd.Parameters.AddWithValue("@Mo", orderDate.Month);

            var scalar = await cmd.ExecuteScalarAsync();
            int maxSeq = scalar != null && scalar != DBNull.Value ? Convert.ToInt32(scalar) : 0;
            return FinYearHelper.FormatOrderNumber(orderDate, maxSeq + 1);
        }

        public async Task<ServiceResponse<BillingViewModel>> GetBillingViewModelAsync(int outletId)
        {
            try
            {
                var vm = new BillingViewModel();
                using var conn = _db.GetConnection();
                await conn.OpenAsync();
                await EnsureOrderSchemaAsync(conn);

                using (var cmd = new SqlCommand("SELECT CategoryId, Name FROM MST_Category WHERE OutletId = @OId AND IsActive = 1 ORDER BY DisplayOrder", conn))
                {
                    cmd.Parameters.AddWithValue("@OId", outletId);
                    using var r = await cmd.ExecuteReaderAsync();
                    while (await r.ReadAsync())
                        vm.Categories.Add(new Category { CategoryId = (int)r["CategoryId"], Name = r["Name"].ToString()! });
                }

                using (var cmd = new SqlCommand(
                    @"SELECT m.ItemId, m.CategoryId, c.Name AS CatName, m.Name, m.Price, m.TaxRate, m.IsVeg, m.ShortCode, m.ImageUrl
                      FROM MST_MenuItem m INNER JOIN MST_Category c ON m.CategoryId = c.CategoryId
                      WHERE c.OutletId = @OId AND m.IsAvailable = 1 ORDER BY m.ItemId DESC", conn))
                {
                    cmd.Parameters.AddWithValue("@OId", outletId);
                    using var r = await cmd.ExecuteReaderAsync();
                    while (await r.ReadAsync())
                        vm.MenuItems.Add(new MenuItem { 
                            ItemId = (int)r["ItemId"], 
                            CategoryId = (int)r["CategoryId"], 
                            CategoryName = r["CatName"].ToString()!, 
                            Name = r["Name"].ToString()!, 
                            Price = (decimal)r["Price"], 
                            TaxRate = (decimal)r["TaxRate"], 
                            IsVeg = (bool)r["IsVeg"],
                            ShortCode = r["ShortCode"] == DBNull.Value ? null : r["ShortCode"].ToString(),
                            ImageUrl = r["ImageUrl"] == DBNull.Value ? null : r["ImageUrl"].ToString()
                        });
                }

                using (var cmd = new SqlCommand(
                    @"SELECT t.TableId, t.TableNumber, t.Capacity, t.Status, a.AreaName,
                             o.OrderId AS ActiveOrderId, o.TotalAmount AS ActiveOrderTotal, o.CustomerName AS ActiveCustomerName
                      FROM MST_Table t
                      INNER JOIN MST_FloorArea a ON t.AreaId = a.AreaId
                      LEFT JOIN Orders o ON t.TableId = o.TableId AND o.Status = 'Open'
                      WHERE a.OutletId = @OId ORDER BY t.TableNumber", conn))
                {
                    cmd.Parameters.AddWithValue("@OId", outletId);
                    using var r = await cmd.ExecuteReaderAsync();
                    while (await r.ReadAsync())
                        vm.Tables.Add(new RestaurantTable
                        {
                            TableId = (int)r["TableId"],
                            TableNumber = r["TableNumber"].ToString()!,
                            Capacity = (int)r["Capacity"],
                            Status = r["Status"].ToString()!,
                            AreaName = r["AreaName"].ToString()!,
                            ActiveOrderId = r["ActiveOrderId"] == DBNull.Value ? null : (int)r["ActiveOrderId"],
                            ActiveOrderTotal = r["ActiveOrderTotal"] == DBNull.Value ? null : (decimal)r["ActiveOrderTotal"],
                            ActiveCustomerName = r["ActiveCustomerName"] == DBNull.Value ? null : r["ActiveCustomerName"].ToString()
                        });
                }

                using (var cmd = new SqlCommand(
                    @"SELECT o.OrderId, ISNULL(o.CompanyId, 1) AS CompanyId, ISNULL(o.FinYear, '') AS FinYear, ISNULL(o.OrderNumber, '') AS OrderNumber,
                             o.TableId, o.OrderType, o.TotalAmount, o.CustomerName, o.CreatedAt, t.TableNumber
                      FROM Orders o
                      LEFT JOIN MST_Table t ON o.TableId = t.TableId
                      WHERE o.OutletId = @OId AND o.Status = 'Open'
                      ORDER BY o.OrderId DESC", conn))
                {
                    cmd.Parameters.AddWithValue("@OId", outletId);
                    using var r = await cmd.ExecuteReaderAsync();
                    while (await r.ReadAsync())
                    {
                        vm.OpenOrders.Add(new Order
                        {
                            OrderId = (int)r["OrderId"],
                            CompanyId = Convert.ToInt32(r["CompanyId"]),
                            FinYear = r["FinYear"]?.ToString() ?? "",
                            OrderNumber = string.IsNullOrWhiteSpace(r["OrderNumber"]?.ToString()) ? $"ORD-{r["OrderId"]}" : r["OrderNumber"].ToString()!,
                            TableId = r["TableId"] == DBNull.Value ? null : (int)r["TableId"],
                            TableNumber = r["TableNumber"] == DBNull.Value ? null : r["TableNumber"].ToString(),
                            OrderType = r["OrderType"].ToString()!,
                            Status = "Open",
                            TotalAmount = (decimal)r["TotalAmount"],
                            CustomerName = r["CustomerName"] == DBNull.Value ? null : r["CustomerName"].ToString(),
                            CreatedAt = (DateTime)r["CreatedAt"]
                        });
                    }
                }

                return ServiceResponse<BillingViewModel>.Ok(vm);
            }
            catch (Exception ex)
            {
                return ServiceResponse<BillingViewModel>.Fail($"Error loading billing view model: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<int>> PlaceOrderAsync(int outletId, int userId, PlaceOrderRequest request)
        {
            if (request == null || request.Items == null || !request.Items.Any())
                return ServiceResponse<int>.Fail("Order cannot be empty. Please select at least one item.");

            using var conn = _db.GetConnection();
            await conn.OpenAsync();
            await EnsureOrderSchemaAsync(conn);
            using var tx = conn.BeginTransaction();

            try
            {
                bool isKotOnly = request.SendKotOnly;
                DateTime now = DateTime.Now;
                int companyId = await GetCompanyIdForOutletAsync(conn, outletId, tx);
                string finYear = FinYearHelper.GetFinYear(now);

                // Validate Dine-In table state before placing a new order
                if (request.OrderType == "DineIn" && request.TableId.HasValue)
                {
                    string? tblStatus = null;
                    using (var tblChk = new SqlCommand(
                        @"SELECT t.Status
                          FROM MST_Table t
                          INNER JOIN MST_FloorArea a ON t.AreaId = a.AreaId
                          WHERE t.TableId = @TId AND a.OutletId = @OId", conn, tx))
                    {
                        tblChk.Parameters.AddWithValue("@TId", request.TableId.Value);
                        tblChk.Parameters.AddWithValue("@OId", outletId);
                        var raw = await tblChk.ExecuteScalarAsync();
                        if (raw == null || raw == DBNull.Value)
                        {
                            await tx.RollbackAsync();
                            return ServiceResponse<int>.Fail("Selected table not found in this outlet.");
                        }
                        tblStatus = raw.ToString();
                    }

                    using var openCheck = new SqlCommand(
                        "SELECT TOP 1 OrderId FROM Orders WHERE OutletId = @OId AND TableId = @TId AND Status = 'Open'", conn, tx);
                    openCheck.Parameters.AddWithValue("@OId", outletId);
                    openCheck.Parameters.AddWithValue("@TId", request.TableId.Value);
                    var openObj = await openCheck.ExecuteScalarAsync();

                    if (openObj != null && openObj != DBNull.Value)
                    {
                        if (isKotOnly)
                        {
                            int existingOpenOrderId = Convert.ToInt32(openObj);
                            await AppendItemsInternalAsync(conn, tx, outletId, existingOpenOrderId, request.Items, request.Notes, isExtra: true);
                            await tx.CommitAsync();
                            return ServiceResponse<int>.Ok(existingOpenOrderId, $"Extra KOT added to running Order #{existingOpenOrderId}.");
                        }
                        await tx.RollbackAsync();
                        return ServiceResponse<int>.Fail($"This table already has an active Open order (#{openObj}). Please use Extra / Settle on that order.");
                    }

                    if (string.Equals(tblStatus, "Cleaning", StringComparison.OrdinalIgnoreCase))
                    {
                        await tx.RollbackAsync();
                        return ServiceResponse<int>.Fail("This table is currently Cleaning. Mark it Ready (Free) before seating guests.");
                    }
                }

                decimal subTotal = request.Items.Sum(i => i.Quantity * i.UnitPrice);
                decimal taxAmount = Math.Round(subTotal * 0.05m, 2);
                decimal total = subTotal + taxAmount;
                string orderStatus = isKotOnly ? "Open" : "Closed";
                string paymentMode = isKotOnly ? "Pending" : request.PaymentMode;

                string orderNumber = await GenerateNextOrderNumberAsync(conn, companyId, outletId, now, tx);

                int orderId;
                using (var cmd = new SqlCommand(
                    @"INSERT INTO Orders(CompanyId,OutletId,FinYear,OrderNumber,TableId,UserId,OrderType,Status,SubTotal,TaxAmount,TotalAmount,PaymentMode,CustomerName,CustomerPhone,Notes,CreatedAt,ClosedAt)
                      VALUES(@CompanyId,@OId,@FinYear,@OrdNo,@TId,@UId,@OT,@OrdStatus,@ST,@TA,@TOT,@PM,@CN,@CP,@N,@CreatedAt, CASE WHEN @OrdStatus = 'Closed' THEN @CreatedAt ELSE NULL END);
                      SELECT SCOPE_IDENTITY();", conn, tx))
                {
                    cmd.Parameters.AddWithValue("@CompanyId", companyId);
                    cmd.Parameters.AddWithValue("@OId", outletId);
                    cmd.Parameters.AddWithValue("@FinYear", finYear);
                    cmd.Parameters.AddWithValue("@OrdNo", orderNumber);
                    cmd.Parameters.AddWithValue("@TId", (object?)request.TableId ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@UId", userId);
                    cmd.Parameters.AddWithValue("@OT", request.OrderType);
                    cmd.Parameters.AddWithValue("@OrdStatus", orderStatus);
                    cmd.Parameters.AddWithValue("@ST", subTotal);
                    cmd.Parameters.AddWithValue("@TA", taxAmount);
                    cmd.Parameters.AddWithValue("@TOT", total);
                    cmd.Parameters.AddWithValue("@PM", paymentMode);
                    cmd.Parameters.AddWithValue("@CN", (object?)request.CustomerName ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@CP", (object?)request.CustomerPhone ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@N", (object?)request.Notes ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@CreatedAt", now);
                    var scalar = await cmd.ExecuteScalarAsync();
                    orderId = Convert.ToInt32(scalar);
                }

                foreach (var item in request.Items)
                {
                    using var cmd = new SqlCommand(
                        "INSERT INTO OrderItems(OrderId,ItemId,Quantity,UnitPrice,Addons,KOTStatus) VALUES(@OId,@IId,@Q,@UP,@Addons,'Sent')", conn, tx);
                    cmd.Parameters.AddWithValue("@OId", orderId);
                    cmd.Parameters.AddWithValue("@IId", item.ItemId);
                    cmd.Parameters.AddWithValue("@Q", item.Quantity);
                    cmd.Parameters.AddWithValue("@UP", item.UnitPrice);
                    cmd.Parameters.AddWithValue("@Addons", string.IsNullOrWhiteSpace(item.Notes) ? DBNull.Value : item.Notes.Trim());
                    await cmd.ExecuteNonQueryAsync();
                }

                // Log KOT slip for Kitchen
                var kotSummary = string.Join(", ", request.Items.Select(i =>
                    $"{i.Quantity}x {i.ItemName ?? ("Item #" + i.ItemId)}" + (string.IsNullOrWhiteSpace(i.Notes) ? "" : $" [{i.Notes.Trim()}]")));
                using (var kotCmd = new SqlCommand("INSERT INTO KOTs(OrderId, PrintedAt, Items) VALUES(@OId, GETDATE(), @Items)", conn, tx))
                {
                    kotCmd.Parameters.AddWithValue("@OId", orderId);
                    kotCmd.Parameters.AddWithValue("@Items", kotSummary);
                    await kotCmd.ExecuteNonQueryAsync();
                }

                // Automatically record Outgoing stock (SALE_OUT) based on RecipeItems / direct product match
                await DeductStockForOrderItemsAsync(conn, tx, outletId, orderId, request.Items);

                if (!isKotOnly)
                {
                    using var payCmd = new SqlCommand(
                        "INSERT INTO Payments(OrderId,Amount,Mode) VALUES(@OId,@A,@M)", conn, tx);
                    payCmd.Parameters.AddWithValue("@OId", orderId);
                    payCmd.Parameters.AddWithValue("@A", total);
                    payCmd.Parameters.AddWithValue("@M", paymentMode);
                    await payCmd.ExecuteNonQueryAsync();
                }

                if (request.TableId.HasValue && request.OrderType == "DineIn")
                {
                    // Check in today's reservation if seating a Reserved table
                    using (var arrCmd = new SqlCommand(
                        @"UPDATE Reservations
                          SET Status = 'Arrived'
                          WHERE TableId = @TId AND OutletId = @OId
                            AND CAST(ResvDate AS DATE) = CAST(GETDATE() AS DATE)
                            AND Status IN ('Confirmed', 'Reserved')", conn, tx))
                    {
                        arrCmd.Parameters.AddWithValue("@TId", request.TableId.Value);
                        arrCmd.Parameters.AddWithValue("@OId", outletId);
                        await arrCmd.ExecuteNonQueryAsync();
                    }

                    // Send KOT keeps table Occupied; quick Pay Now moves it to Cleaning
                    string nextTableStatus = isKotOnly ? "Occupied" : "Cleaning";
                    using var cmd = new SqlCommand(
                        @"UPDATE t SET t.Status = @TSt
                          FROM MST_Table t
                          INNER JOIN MST_FloorArea a ON t.AreaId = a.AreaId
                          WHERE t.TableId = @TId AND a.OutletId = @OId", conn, tx);
                    cmd.Parameters.AddWithValue("@TSt", nextTableStatus);
                    cmd.Parameters.AddWithValue("@TId", request.TableId.Value);
                    cmd.Parameters.AddWithValue("@OId", outletId);
                    await cmd.ExecuteNonQueryAsync();
                }

                await UpsertCustomerAsync(conn, tx, outletId, request.CustomerName, request.CustomerPhone, request.CustomerEmail,
                    isKotOnly ? 0m : total, incrementVisit: !isKotOnly);

                await tx.CommitAsync();
                return ServiceResponse<int>.Ok(orderId, isKotOnly
                    ? $"KOT sent to kitchen for {orderNumber}."
                    : $"{orderNumber} settled and receipt ready.");
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                return ServiceResponse<int>.Fail($"Failed to place order: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<Order>> GetOpenOrderDetailsAsync(int outletId, int? orderId, int? tableId)
        {
            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();
                await EnsureOrderSchemaAsync(conn);

                var sql = @"SELECT TOP 1 o.OrderId, ISNULL(o.CompanyId, 1) AS CompanyId, o.OutletId, ISNULL(o.FinYear, '') AS FinYear, ISNULL(o.OrderNumber, '') AS OrderNumber,
                                         o.TableId, o.OrderType, o.Status,
                                         o.SubTotal, o.TaxAmount, o.DiscountAmount, o.TotalAmount,
                                         o.PaymentMode, o.CustomerName, o.CustomerPhone, o.Notes, o.CreatedAt,
                                         t.TableNumber
                            FROM Orders o
                            LEFT JOIN MST_Table t ON o.TableId = t.TableId
                            WHERE o.OutletId = @OId AND o.Status = 'Open' ";
                if (orderId.HasValue) sql += "AND o.OrderId = @OrderId";
                else if (tableId.HasValue) sql += "AND o.TableId = @TableId ORDER BY o.OrderId DESC";
                else return ServiceResponse<Order>.Fail("Order ID or Table ID is required.");

                Order? order = null;
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@OId", outletId);
                    if (orderId.HasValue) cmd.Parameters.AddWithValue("@OrderId", orderId.Value);
                    if (tableId.HasValue) cmd.Parameters.AddWithValue("@TableId", tableId.Value);

                    using var r = await cmd.ExecuteReaderAsync();
                    if (await r.ReadAsync())
                    {
                        order = new Order
                        {
                            OrderId = (int)r["OrderId"],
                            CompanyId = Convert.ToInt32(r["CompanyId"]),
                            OutletId = (int)r["OutletId"],
                            FinYear = r["FinYear"]?.ToString() ?? "",
                            OrderNumber = string.IsNullOrWhiteSpace(r["OrderNumber"]?.ToString()) ? $"ORD-{r["OrderId"]}" : r["OrderNumber"].ToString()!,
                            TableId = r["TableId"] == DBNull.Value ? null : (int)r["TableId"],
                            TableNumber = r["TableNumber"] == DBNull.Value ? null : r["TableNumber"].ToString(),
                            OrderType = r["OrderType"].ToString()!,
                            Status = r["Status"].ToString()!,
                            SubTotal = (decimal)r["SubTotal"],
                            TaxAmount = (decimal)r["TaxAmount"],
                            DiscountAmount = (decimal)r["DiscountAmount"],
                            TotalAmount = (decimal)r["TotalAmount"],
                            PaymentMode = r["PaymentMode"]?.ToString(),
                            CustomerName = r["CustomerName"] == DBNull.Value ? null : r["CustomerName"].ToString(),
                            CustomerPhone = r["CustomerPhone"] == DBNull.Value ? null : r["CustomerPhone"].ToString(),
                            Notes = r["Notes"] == DBNull.Value ? null : r["Notes"].ToString(),
                            CreatedAt = (DateTime)r["CreatedAt"]
                        };
                    }
                }

                if (order == null)
                    return ServiceResponse<Order>.Fail("No open running order found.");

                using (var itemCmd = new SqlCommand(
                    @"SELECT oi.OrderItemId, oi.OrderId, oi.ItemId, oi.Quantity, oi.UnitPrice, oi.KOTStatus, mi.Name AS ItemName
                      FROM OrderItems oi INNER JOIN MST_MenuItem mi ON oi.ItemId = mi.ItemId
                      WHERE oi.OrderId = @OrderId
                      ORDER BY oi.OrderItemId ASC", conn))
                {
                    itemCmd.Parameters.AddWithValue("@OrderId", order.OrderId);
                    using var ir = await itemCmd.ExecuteReaderAsync();
                    while (await ir.ReadAsync())
                    {
                        order.Items.Add(new OrderItem
                        {
                            OrderItemId = (int)ir["OrderItemId"],
                            OrderId = (int)ir["OrderId"],
                            ItemId = (int)ir["ItemId"],
                            ItemName = ir["ItemName"].ToString()!,
                            Quantity = (int)ir["Quantity"],
                            UnitPrice = (decimal)ir["UnitPrice"],
                            KOTStatus = ir["KOTStatus"].ToString()!
                        });
                    }
                }

                return ServiceResponse<Order>.Ok(order);
            }
            catch (Exception ex)
            {
                return ServiceResponse<Order>.Fail($"Failed to load running order: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<Order>> AddItemsToOrderAsync(int outletId, AddOrderItemsRequest request)
        {
            if (request == null || request.Items == null || !request.Items.Any())
                return ServiceResponse<Order>.Fail("Please select at least one extra item to add.");

            using var conn = _db.GetConnection();
            await conn.OpenAsync();
            using var tx = conn.BeginTransaction();

            try
            {
                string? status = null;
                using (var chk = new SqlCommand("SELECT Status FROM Orders WHERE OrderId = @OId AND OutletId = @OutId", conn, tx))
                {
                    chk.Parameters.AddWithValue("@OId", request.OrderId);
                    chk.Parameters.AddWithValue("@OutId", outletId);
                    status = (await chk.ExecuteScalarAsync())?.ToString();
                }

                if (status == null)
                    return ServiceResponse<Order>.Fail($"Order #{request.OrderId} not found.");
                if (!status.Equals("Open", StringComparison.OrdinalIgnoreCase))
                    return ServiceResponse<Order>.Fail($"Order #{request.OrderId} is already {status} and cannot accept extra KOT items.");

                await AppendItemsInternalAsync(conn, tx, outletId, request.OrderId, request.Items, request.Notes, isExtra: true);
                await tx.CommitAsync();

                var updated = await GetOpenOrderDetailsAsync(outletId, request.OrderId, null);
                updated.Message = $"Extra KOT sent to kitchen for Order #{request.OrderId}.";
                return updated;
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                return ServiceResponse<Order>.Fail($"Failed to add extra items: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<int>> SettleOrderAsync(int outletId, SettleOrderRequest request)
        {
            using var conn = _db.GetConnection();
            await conn.OpenAsync();
            using var tx = conn.BeginTransaction();

            try
            {
                int? tableId = null;
                string? status = null, existingName = null, existingPhone = null;
                decimal subTotal = 0m, taxAmount = 0m;

                using (var cmd = new SqlCommand(
                    @"SELECT Status, TableId, SubTotal, TaxAmount, CustomerName, CustomerPhone
                      FROM Orders WHERE OrderId = @OrderId AND OutletId = @OId", conn, tx))
                {
                    cmd.Parameters.AddWithValue("@OrderId", request.OrderId);
                    cmd.Parameters.AddWithValue("@OId", outletId);
                    using var r = await cmd.ExecuteReaderAsync();
                    if (!await r.ReadAsync())
                        return ServiceResponse<int>.Fail($"Order #{request.OrderId} not found.");

                    status = r["Status"].ToString();
                    tableId = r["TableId"] == DBNull.Value ? null : (int)r["TableId"];
                    subTotal = Convert.ToDecimal(r["SubTotal"]);
                    taxAmount = Convert.ToDecimal(r["TaxAmount"]);
                    existingName = r["CustomerName"] == DBNull.Value ? null : r["CustomerName"].ToString();
                    existingPhone = r["CustomerPhone"] == DBNull.Value ? null : r["CustomerPhone"].ToString();
                }

                if (!string.Equals(status, "Open", StringComparison.OrdinalIgnoreCase))
                    return ServiceResponse<int>.Fail($"Order #{request.OrderId} is already {status}.");

                decimal discount = Math.Max(0m, request.DiscountAmount);
                decimal finalTotal = Math.Max(0m, subTotal + taxAmount - discount);

                string? finalName = !string.IsNullOrWhiteSpace(request.CustomerName) ? request.CustomerName.Trim() : existingName;
                string? finalPhone = !string.IsNullOrWhiteSpace(request.CustomerPhone) ? request.CustomerPhone.Trim() : existingPhone;
                string? finalEmail = !string.IsNullOrWhiteSpace(request.CustomerEmail) ? request.CustomerEmail.Trim() : null;

                using (var upd = new SqlCommand(
                    @"UPDATE Orders
                      SET DiscountAmount = @Disc,
                          TotalAmount = @Tot,
                          PaymentMode = @PM,
                          CustomerName = @CN,
                          CustomerPhone = @CP,
                          Status = 'Closed',
                          ClosedAt = GETDATE()
                      WHERE OrderId = @OrderId AND OutletId = @OId", conn, tx))
                {
                    upd.Parameters.AddWithValue("@Disc", discount);
                    upd.Parameters.AddWithValue("@Tot", finalTotal);
                    upd.Parameters.AddWithValue("@PM", request.PaymentMode);
                    upd.Parameters.AddWithValue("@CN", (object?)finalName ?? DBNull.Value);
                    upd.Parameters.AddWithValue("@CP", (object?)finalPhone ?? DBNull.Value);
                    upd.Parameters.AddWithValue("@OrderId", request.OrderId);
                    upd.Parameters.AddWithValue("@OId", outletId);
                    await upd.ExecuteNonQueryAsync();
                }

                using (var payCmd = new SqlCommand(
                    "INSERT INTO Payments(OrderId, Amount, Mode) VALUES(@OrderId, @Amt, @Mode)", conn, tx))
                {
                    payCmd.Parameters.AddWithValue("@OrderId", request.OrderId);
                    payCmd.Parameters.AddWithValue("@Amt", finalTotal);
                    payCmd.Parameters.AddWithValue("@Mode", request.PaymentMode);
                    await payCmd.ExecuteNonQueryAsync();
                }

                if (tableId.HasValue)
                {
                    // Move table to Cleaning only when no other Open order remains on it
                    using var tblCmd = new SqlCommand(
                        @"UPDATE t SET t.Status = 'Cleaning'
                          FROM MST_Table t
                          INNER JOIN MST_FloorArea a ON t.AreaId = a.AreaId
                          WHERE t.TableId = @TId AND a.OutletId = @OId
                            AND NOT EXISTS (SELECT 1 FROM Orders o WHERE o.TableId = @TId AND o.OutletId = @OId AND o.Status = 'Open')", conn, tx);
                    tblCmd.Parameters.AddWithValue("@TId", tableId.Value);
                    tblCmd.Parameters.AddWithValue("@OId", outletId);
                    await tblCmd.ExecuteNonQueryAsync();
                }

                await UpsertCustomerAsync(conn, tx, outletId, finalName, finalPhone, finalEmail, finalTotal, incrementVisit: true);

                await tx.CommitAsync();
                return ServiceResponse<int>.Ok(request.OrderId, $"Order #{request.OrderId} settled cleanly via {request.PaymentMode}.");
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                return ServiceResponse<int>.Fail($"Failed to settle order: {ex.Message}");
            }
        }

        private static async Task AppendItemsInternalAsync(SqlConnection conn, SqlTransaction tx, int outletId, int orderId, List<OrderItemRequest> items, string? notes, bool isExtra)
        {
            foreach (var item in items)
            {
                using var cmd = new SqlCommand(
                    "INSERT INTO OrderItems(OrderId,ItemId,Quantity,UnitPrice,Addons,KOTStatus) VALUES(@OId,@IId,@Q,@UP,@Addons,'Sent')", conn, tx);
                cmd.Parameters.AddWithValue("@OId", orderId);
                cmd.Parameters.AddWithValue("@IId", item.ItemId);
                cmd.Parameters.AddWithValue("@Q", item.Quantity);
                cmd.Parameters.AddWithValue("@UP", item.UnitPrice);
                cmd.Parameters.AddWithValue("@Addons", string.IsNullOrWhiteSpace(item.Notes) ? DBNull.Value : item.Notes.Trim());
                await cmd.ExecuteNonQueryAsync();
            }

            var prefix = isExtra ? "[EXTRA KOT] " : "";
            var kotSummary = prefix + string.Join(", ", items.Select(i =>
                $"{i.Quantity}x {i.ItemName ?? ("Item #" + i.ItemId)}" + (string.IsNullOrWhiteSpace(i.Notes) ? "" : $" [{i.Notes.Trim()}]")));
            using (var kotCmd = new SqlCommand("INSERT INTO KOTs(OrderId, PrintedAt, Items) VALUES(@OId, GETDATE(), @Items)", conn, tx))
            {
                kotCmd.Parameters.AddWithValue("@OId", orderId);
                kotCmd.Parameters.AddWithValue("@Items", kotSummary);
                await kotCmd.ExecuteNonQueryAsync();
            }

            // Deduct outgoing stock for extra sold items
            await DeductStockForOrderItemsAsync(conn, tx, outletId, orderId, items);

            // Recalculate running order subtotal, GST, and total from all OrderItems
            decimal subTotal = 0m, discount = 0m;
            using (var sumCmd = new SqlCommand(
                @"SELECT ISNULL(SUM(Quantity * UnitPrice), 0) FROM OrderItems WHERE OrderId = @OId", conn, tx))
            {
                sumCmd.Parameters.AddWithValue("@OId", orderId);
                subTotal = Convert.ToDecimal(await sumCmd.ExecuteScalarAsync());
            }

            using (var discCmd = new SqlCommand("SELECT ISNULL(DiscountAmount, 0) FROM Orders WHERE OrderId = @OId", conn, tx))
            {
                discCmd.Parameters.AddWithValue("@OId", orderId);
                discount = Convert.ToDecimal(await discCmd.ExecuteScalarAsync());
            }

            decimal taxAmount = Math.Round(subTotal * 0.05m, 2);
            decimal total = Math.Max(0m, subTotal + taxAmount - discount);

            using (var updCmd = new SqlCommand(
                @"UPDATE Orders SET SubTotal = @ST, TaxAmount = @TA, TotalAmount = @TOT,
                  Notes = CASE WHEN @N IS NOT NULL AND LTRIM(RTRIM(@N)) <> '' THEN @N ELSE Notes END
                  WHERE OrderId = @OId", conn, tx))
            {
                updCmd.Parameters.AddWithValue("@ST", subTotal);
                updCmd.Parameters.AddWithValue("@TA", taxAmount);
                updCmd.Parameters.AddWithValue("@TOT", total);
                updCmd.Parameters.AddWithValue("@N", (object?)notes ?? DBNull.Value);
                updCmd.Parameters.AddWithValue("@OId", orderId);
                await updCmd.ExecuteNonQueryAsync();
            }
        }

        private static async Task DeductStockForOrderItemsAsync(SqlConnection conn, SqlTransaction tx, int outletId, int orderId, List<OrderItemRequest> items)
        {
            if (items == null || !items.Any()) return;

            // Aggregate stock usage across all sold dishes (MaterialId -> total qty, unit, cost, source descriptions)
            var deductions = new Dictionary<int, (decimal qty, string unit, decimal cost, List<string> sources)>();

            foreach (var item in items)
            {
                var foundMappings = new List<(int matId, decimal perUnitQty, string unit, decimal cost)>();

                using (var recCmd = new SqlCommand(
                    @"SELECT r.MaterialId, r.QuantityUsed, rm.Unit, rm.CostPerUnit
                      FROM MST_RecipeItem r
                      INNER JOIN MST_Product rm ON r.MaterialId = rm.MaterialId
                      WHERE r.ItemId = @ItemId AND rm.OutletId = @OId AND ISNULL(rm.IsActive, 1) = 1", conn, tx))
                {
                    recCmd.Parameters.AddWithValue("@ItemId", item.ItemId);
                    recCmd.Parameters.AddWithValue("@OId", outletId);
                    using var rr = await recCmd.ExecuteReaderAsync();
                    while (await rr.ReadAsync())
                    {
                        foundMappings.Add((
                            Convert.ToInt32(rr["MaterialId"]),
                            Convert.ToDecimal(rr["QuantityUsed"]),
                            rr["Unit"]?.ToString() ?? "kg",
                            Convert.ToDecimal(rr["CostPerUnit"])
                        ));
                    }
                }

                // Fallback: exact match by product name if no explicit RecipeItems link exists
                if (!foundMappings.Any() && !string.IsNullOrWhiteSpace(item.ItemName))
                {
                    using var directCmd = new SqlCommand(
                        @"SELECT TOP 1 MaterialId, Unit, CostPerUnit
                          FROM MST_Product
                          WHERE OutletId = @OId AND ISNULL(IsActive, 1) = 1 AND LOWER(Name) = LOWER(@Nm)", conn, tx);
                    directCmd.Parameters.AddWithValue("@OId", outletId);
                    directCmd.Parameters.AddWithValue("@Nm", item.ItemName.Trim());
                    using var dr = await directCmd.ExecuteReaderAsync();
                    if (await dr.ReadAsync())
                    {
                        foundMappings.Add((
                            Convert.ToInt32(dr["MaterialId"]),
                            1.0m,
                            dr["Unit"]?.ToString() ?? "pcs",
                            Convert.ToDecimal(dr["CostPerUnit"])
                        ));
                    }
                }

                foreach (var map in foundMappings)
                {
                    decimal qtyUsed = Math.Round(item.Quantity * map.perUnitQty, 3);
                    if (qtyUsed <= 0) continue;

                    string label = $"{item.Quantity}x {item.ItemName ?? ("Item #" + item.ItemId)}";
                    if (deductions.TryGetValue(map.matId, out var cur))
                    {
                        cur.qty += qtyUsed;
                        cur.sources.Add(label);
                        deductions[map.matId] = cur;
                    }
                    else
                    {
                        deductions[map.matId] = (qtyUsed, map.unit, map.cost, new List<string> { label });
                    }
                }
            }

            foreach (var kv in deductions)
            {
                int matId = kv.Key;
                var info = kv.Value;

                decimal prevStock = 0m;
                using (var getCmd = new SqlCommand(
                    "SELECT CurrentStock FROM MST_Product WHERE MaterialId = @MId AND OutletId = @OId", conn, tx))
                {
                    getCmd.Parameters.AddWithValue("@MId", matId);
                    getCmd.Parameters.AddWithValue("@OId", outletId);
                    var scalar = await getCmd.ExecuteScalarAsync();
                    if (scalar != null && scalar != DBNull.Value)
                        prevStock = Convert.ToDecimal(scalar);
                }

                decimal newStock = prevStock - info.qty;

                using (var updCmd = new SqlCommand(
                    "UPDATE MST_Product SET CurrentStock = @NewStock WHERE MaterialId = @MId AND OutletId = @OId", conn, tx))
                {
                    updCmd.Parameters.AddWithValue("@NewStock", newStock);
                    updCmd.Parameters.AddWithValue("@MId", matId);
                    updCmd.Parameters.AddWithValue("@OId", outletId);
                    await updCmd.ExecuteNonQueryAsync();
                }

                int stockCompanyId = await GetCompanyIdForOutletAsync(conn, outletId, tx);
                string stockFinYear = FinYearHelper.GetFinYear(DateTime.Now);

                using (var logCmd = new SqlCommand(
                    @"INSERT INTO StockTransactions(
                          CompanyId, OutletId, FinYear, MaterialId, TransactionType, Quantity, Unit, PreviousStock, NewStock, CostPerUnit,
                          ReferenceType, ReferenceId, Notes, CreatedBy, CreatedAt
                      )
                      VALUES(
                          @CompanyId, @OId, @FinYear, @MId, 'SALE_OUT', @Qty, @Unit, @Prev, @New, @Cost,
                          'ORDER_SALE', @OrderId, @Notes, 'POS Sale', GETDATE()
                      )", conn, tx))
                {
                    logCmd.Parameters.AddWithValue("@CompanyId", stockCompanyId);
                    logCmd.Parameters.AddWithValue("@OId", outletId);
                    logCmd.Parameters.AddWithValue("@FinYear", stockFinYear);
                    logCmd.Parameters.AddWithValue("@MId", matId);
                    logCmd.Parameters.AddWithValue("@Qty", info.qty);
                    logCmd.Parameters.AddWithValue("@Unit", info.unit);
                    logCmd.Parameters.AddWithValue("@Prev", prevStock);
                    logCmd.Parameters.AddWithValue("@New", newStock);
                    logCmd.Parameters.AddWithValue("@Cost", info.cost);
                    logCmd.Parameters.AddWithValue("@OrderId", orderId);
                    logCmd.Parameters.AddWithValue("@Notes", $"Sale Order #{orderId}: {string.Join(", ", info.sources.Distinct())}");
                    await logCmd.ExecuteNonQueryAsync();
                }
            }
        }

        private static async Task UpsertCustomerAsync(SqlConnection conn, SqlTransaction tx, int outletId, string? rawName, string? rawPhone, string? rawEmail, decimal spendDelta, bool incrementVisit)
        {
            var cName = string.IsNullOrWhiteSpace(rawName) ? null : rawName.Trim();
            var cPhone = string.IsNullOrWhiteSpace(rawPhone) ? null : rawPhone.Trim();
            var cEmail = string.IsNullOrWhiteSpace(rawEmail) ? null : rawEmail.Trim();

            if (cName == null && cPhone == null && cEmail == null) return;

            int? existingCustId = null;
            if (cPhone != null || cEmail != null)
            {
                using var findCmd = new SqlCommand(
                    @"SELECT TOP 1 CustomerId FROM MST_Customer
                      WHERE OutletId = @OId
                        AND ((@Ph IS NOT NULL AND Phone = @Ph) OR (@Em IS NOT NULL AND Email = @Em))",
                    conn, tx);
                findCmd.Parameters.AddWithValue("@OId", outletId);
                findCmd.Parameters.AddWithValue("@Ph", (object?)cPhone ?? DBNull.Value);
                findCmd.Parameters.AddWithValue("@Em", (object?)cEmail ?? DBNull.Value);
                var found = await findCmd.ExecuteScalarAsync();
                if (found != null && found != DBNull.Value)
                    existingCustId = Convert.ToInt32(found);
            }

            var pts = incrementVisit ? Math.Floor(spendDelta / 100m) : 0m;
            if (existingCustId.HasValue)
            {
                using var updCmd = new SqlCommand(
                    @"UPDATE MST_Customer
                      SET Name = COALESCE(@Nm, Name),
                          Phone = COALESCE(@Ph, Phone),
                          Email = COALESCE(@Em, Email),
                          TotalVisits = TotalVisits + @Vis,
                          TotalSpend = TotalSpend + @Tot,
                          LoyaltyPoints = LoyaltyPoints + @Pts
                      WHERE CustomerId = @CId",
                    conn, tx);
                updCmd.Parameters.AddWithValue("@Nm", (object?)cName ?? DBNull.Value);
                updCmd.Parameters.AddWithValue("@Ph", (object?)cPhone ?? DBNull.Value);
                updCmd.Parameters.AddWithValue("@Em", (object?)cEmail ?? DBNull.Value);
                updCmd.Parameters.AddWithValue("@Vis", incrementVisit ? 1 : 0);
                updCmd.Parameters.AddWithValue("@Tot", spendDelta);
                updCmd.Parameters.AddWithValue("@Pts", pts);
                updCmd.Parameters.AddWithValue("@CId", existingCustId.Value);
                await updCmd.ExecuteNonQueryAsync();
            }
            else
            {
                using var insCmd = new SqlCommand(
                    @"INSERT INTO MST_Customer(OutletId, Name, Phone, Email, TotalVisits, TotalSpend, LoyaltyPoints)
                      VALUES(@OId, @Nm, @Ph, @Em, @Vis, @Tot, @Pts)",
                    conn, tx);
                insCmd.Parameters.AddWithValue("@OId", outletId);
                insCmd.Parameters.AddWithValue("@Nm", cName ?? (cPhone ?? cEmail!));
                insCmd.Parameters.AddWithValue("@Ph", (object?)cPhone ?? DBNull.Value);
                insCmd.Parameters.AddWithValue("@Em", (object?)cEmail ?? DBNull.Value);
                insCmd.Parameters.AddWithValue("@Vis", incrementVisit ? 1 : 0);
                insCmd.Parameters.AddWithValue("@Tot", spendDelta);
                insCmd.Parameters.AddWithValue("@Pts", pts);
                await insCmd.ExecuteNonQueryAsync();
            }
        }

        public async Task<ServiceResponse<ReceiptViewModel>> GetReceiptAsync(int outletId, int orderId)
        {
            try
            {
                var vm = new ReceiptViewModel();
                using var conn = _db.GetConnection();
                await conn.OpenAsync();
                await EnsureOrderSchemaAsync(conn);

                using (var cmd = new SqlCommand("SELECT OutletName, Address, Phone, Email, GSTNumber FROM MST_Outlet WHERE OutletId = @OId", conn))
                {
                    cmd.Parameters.AddWithValue("@OId", outletId);
                    using var r = await cmd.ExecuteReaderAsync();
                    if (await r.ReadAsync())
                    {
                        vm.OutletName = r["OutletName"].ToString()!;
                        vm.Address = r["Address"] == DBNull.Value ? null : r["Address"].ToString();
                        vm.Phone = r["Phone"] == DBNull.Value ? null : r["Phone"].ToString();
                        vm.Email = r["Email"] == DBNull.Value ? null : r["Email"].ToString();
                        vm.GSTNumber = r["GSTNumber"] == DBNull.Value ? null : r["GSTNumber"].ToString();
                    }
                }

                using (var cmd = new SqlCommand(
                    @"SELECT o.OrderId, ISNULL(o.CompanyId, 1) AS CompanyId, ISNULL(o.FinYear, '') AS FinYear, ISNULL(o.OrderNumber, '') AS OrderNumber,
                             o.OrderType, o.Status, o.SubTotal, o.TaxAmount, o.DiscountAmount, o.TotalAmount,
                             o.PaymentMode, o.CustomerName, o.CustomerPhone, o.Notes, o.CreatedAt, o.ClosedAt,
                             t.TableNumber, u.FullName AS CashierName
                      FROM Orders o
                      LEFT JOIN MST_Table t ON o.TableId = t.TableId
                      LEFT JOIN MST_User u ON o.UserId = u.UserId
                      WHERE o.OrderId = @OrderId AND o.OutletId = @OId", conn))
                {
                    cmd.Parameters.AddWithValue("@OrderId", orderId);
                    cmd.Parameters.AddWithValue("@OId", outletId);
                    using var r = await cmd.ExecuteReaderAsync();
                    if (await r.ReadAsync())
                    {
                        vm.Order = new Order
                        {
                            OrderId = (int)r["OrderId"],
                            CompanyId = Convert.ToInt32(r["CompanyId"]),
                            OutletId = outletId,
                            FinYear = r["FinYear"]?.ToString() ?? "",
                            OrderNumber = string.IsNullOrWhiteSpace(r["OrderNumber"]?.ToString()) ? $"ORD-{r["OrderId"]}" : r["OrderNumber"].ToString()!,
                            OrderType = r["OrderType"].ToString()!,
                            Status = r["Status"].ToString()!,
                            SubTotal = (decimal)r["SubTotal"],
                            TaxAmount = (decimal)r["TaxAmount"],
                            DiscountAmount = (decimal)r["DiscountAmount"],
                            TotalAmount = (decimal)r["TotalAmount"],
                            PaymentMode = r["PaymentMode"] == DBNull.Value ? null : r["PaymentMode"].ToString(),
                            CustomerName = r["CustomerName"] == DBNull.Value ? null : r["CustomerName"].ToString(),
                            CustomerPhone = r["CustomerPhone"] == DBNull.Value ? null : r["CustomerPhone"].ToString(),
                            Notes = r["Notes"] == DBNull.Value ? null : r["Notes"].ToString(),
                            CreatedAt = (DateTime)r["CreatedAt"],
                            ClosedAt = r["ClosedAt"] == DBNull.Value ? null : (DateTime)r["ClosedAt"],
                            TableNumber = r["TableNumber"] == DBNull.Value ? null : r["TableNumber"].ToString()
                        };
                        vm.CashierName = r["CashierName"] == DBNull.Value ? "Staff" : r["CashierName"].ToString()!;
                    }
                }

                if (vm.Order == null)
                    return ServiceResponse<ReceiptViewModel>.Fail("Receipt not found.");

                using (var cmd = new SqlCommand(
                    @"SELECT oi.Quantity, oi.UnitPrice, mi.Name AS ItemName
                      FROM OrderItems oi INNER JOIN MST_MenuItem mi ON oi.ItemId = mi.ItemId
                      WHERE oi.OrderId = @OrderId", conn))
                {
                    cmd.Parameters.AddWithValue("@OrderId", orderId);
                    using var r = await cmd.ExecuteReaderAsync();
                    while (await r.ReadAsync())
                    {
                        vm.Order.Items.Add(new OrderItem
                        {
                            ItemName = r["ItemName"].ToString()!,
                            Quantity = (int)r["Quantity"],
                            UnitPrice = (decimal)r["UnitPrice"]
                        });
                    }
                }

                return ServiceResponse<ReceiptViewModel>.Ok(vm);
            }
            catch (Exception ex)
            {
                return ServiceResponse<ReceiptViewModel>.Fail($"Error generating receipt: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<List<RecentOrderDto>>> GetRecentOrdersAsync(int outletId, int limit)
        {
            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();
                await EnsureOrderSchemaAsync(conn);

                var list = new List<RecentOrderDto>();
                using (var cmd = new SqlCommand(
                    @"SELECT TOP (@Limit) o.OrderId, ISNULL(o.CompanyId, 1) AS CompanyId, ISNULL(o.FinYear, '') AS FinYear, ISNULL(o.OrderNumber, '') AS OrderNumber,
                             o.OrderType, o.Status, o.TotalAmount, o.PaymentMode,
                             o.CustomerName, o.CreatedAt, ISNULL(t.TableNumber, '—') AS TableNumber,
                             (SELECT COUNT(*) FROM OrderItems WHERE OrderId = o.OrderId) AS ItemCount,
                             (SELECT STRING_AGG(CONCAT(Quantity, 'x ', mi.Name), ', ') 
                              FROM OrderItems oi INNER JOIN MST_MenuItem mi ON oi.ItemId = mi.ItemId 
                              WHERE oi.OrderId = o.OrderId) AS ItemsSummary
                      FROM Orders o
                      LEFT JOIN MST_Table t ON o.TableId = t.TableId
                      WHERE o.OutletId = @OId
                      ORDER BY o.OrderId DESC", conn))
                {
                    cmd.Parameters.AddWithValue("@Limit", limit);
                    cmd.Parameters.AddWithValue("@OId", outletId);
                    using var r = await cmd.ExecuteReaderAsync();
                    while (await r.ReadAsync())
                    {
                        var dt = (DateTime)r["CreatedAt"];
                        var mins = (int)(DateTime.Now - dt).TotalMinutes;
                        string timeAgo = mins < 1 ? "Just now" : mins < 60 ? $"{mins}m ago" : $"{mins / 60}h {mins % 60}m ago";

                        list.Add(new RecentOrderDto
                        {
                            OrderId = (int)r["OrderId"],
                            CompanyId = Convert.ToInt32(r["CompanyId"]),
                            FinYear = r["FinYear"]?.ToString() ?? "",
                            OrderNumber = string.IsNullOrWhiteSpace(r["OrderNumber"]?.ToString()) ? $"ORD-{r["OrderId"]}" : r["OrderNumber"].ToString()!,
                            OrderType = r["OrderType"].ToString()!,
                            Status = r["Status"].ToString()!,
                            TotalAmount = ((decimal)r["TotalAmount"]).ToString("N2"),
                            PaymentMode = r["PaymentMode"] == DBNull.Value ? "Cash" : r["PaymentMode"].ToString()!,
                            CustomerName = r["CustomerName"] == DBNull.Value ? "Walk-in Guest" : r["CustomerName"].ToString()!,
                            TimeAgo = timeAgo,
                            CreatedAt = dt.ToString("hh:mm tt"),
                            TableNumber = r["TableNumber"].ToString()!,
                            ItemCount = (int)r["ItemCount"],
                            ItemsSummary = r["ItemsSummary"] == DBNull.Value ? "" : r["ItemsSummary"].ToString()!
                        });
                    }
                }

                return ServiceResponse<List<RecentOrderDto>>.Ok(list);
            }
            catch (Exception ex)
            {
                return ServiceResponse<List<RecentOrderDto>>.Fail($"Error fetching recent orders: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<List<Order>>> GetOrdersListAsync(int outletId, string? search, string? type, string? status, DateTime? fromDate, DateTime? toDate)
        {
            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();
                await EnsureOrderSchemaAsync(conn);

                var query = @"SELECT o.OrderId, ISNULL(o.CompanyId, 1) AS CompanyId, ISNULL(o.FinYear, '') AS FinYear, ISNULL(o.OrderNumber, '') AS OrderNumber,
                                     o.OrderType, o.Status, o.SubTotal, o.TaxAmount, o.DiscountAmount, o.TotalAmount,
                                     o.PaymentMode, o.CustomerName, o.CustomerPhone, o.Notes, o.CreatedAt, o.ClosedAt,
                                     t.TableNumber, u.FullName AS WaiterName
                              FROM Orders o
                              LEFT JOIN MST_Table t ON o.TableId = t.TableId
                              LEFT JOIN MST_User u ON o.UserId = u.UserId
                              WHERE o.OutletId = @OId";

                if (!string.IsNullOrWhiteSpace(search))
                    query += " AND (o.OrderNumber LIKE @Search OR CAST(o.OrderId AS VARCHAR) LIKE @Search OR o.CustomerName LIKE @Search OR o.CustomerPhone LIKE @Search OR t.TableNumber LIKE @Search)";
                if (!string.IsNullOrWhiteSpace(type))
                    query += " AND o.OrderType = @Type";
                if (!string.IsNullOrWhiteSpace(status))
                    query += " AND o.Status = @Status";
                if (fromDate.HasValue)
                    query += " AND o.CreatedAt >= @FromDate";
                if (toDate.HasValue)
                    query += " AND o.CreatedAt <= @ToDate";

                query += " ORDER BY o.OrderId DESC";

                var orders = new List<Order>();
                using (var cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@OId", outletId);
                    if (!string.IsNullOrWhiteSpace(search)) cmd.Parameters.AddWithValue("@Search", $"%{search.Trim()}%");
                    if (!string.IsNullOrWhiteSpace(type)) cmd.Parameters.AddWithValue("@Type", type);
                    if (!string.IsNullOrWhiteSpace(status)) cmd.Parameters.AddWithValue("@Status", status);
                    if (fromDate.HasValue) cmd.Parameters.AddWithValue("@FromDate", fromDate.Value.Date);
                    if (toDate.HasValue) cmd.Parameters.AddWithValue("@ToDate", toDate.Value.Date.AddDays(1).AddTicks(-1));

                    using var r = await cmd.ExecuteReaderAsync();
                    while (await r.ReadAsync())
                    {
                        orders.Add(new Order
                        {
                            OrderId = (int)r["OrderId"],
                            CompanyId = Convert.ToInt32(r["CompanyId"]),
                            OutletId = outletId,
                            FinYear = r["FinYear"]?.ToString() ?? "",
                            OrderNumber = string.IsNullOrWhiteSpace(r["OrderNumber"]?.ToString()) ? $"ORD-{r["OrderId"]}" : r["OrderNumber"].ToString()!,
                            OrderType = r["OrderType"].ToString()!,
                            Status = r["Status"].ToString()!,
                            SubTotal = (decimal)r["SubTotal"],
                            TaxAmount = (decimal)r["TaxAmount"],
                            DiscountAmount = (decimal)r["DiscountAmount"],
                            TotalAmount = (decimal)r["TotalAmount"],
                            PaymentMode = r["PaymentMode"] == DBNull.Value ? null : r["PaymentMode"].ToString(),
                            CustomerName = r["CustomerName"] == DBNull.Value ? null : r["CustomerName"].ToString(),
                            CustomerPhone = r["CustomerPhone"] == DBNull.Value ? null : r["CustomerPhone"].ToString(),
                            Notes = r["Notes"] == DBNull.Value ? null : r["Notes"].ToString(),
                            CreatedAt = (DateTime)r["CreatedAt"],
                            ClosedAt = r["ClosedAt"] == DBNull.Value ? null : (DateTime)r["ClosedAt"],
                            TableNumber = r["TableNumber"] == DBNull.Value ? null : r["TableNumber"].ToString(),
                            WaiterName = r["WaiterName"] == DBNull.Value ? null : r["WaiterName"].ToString()
                        });
                    }
                }

                foreach (var o in orders)
                {
                    using var itemCmd = new SqlCommand(
                        @"SELECT oi.OrderItemId, oi.OrderId, oi.ItemId, oi.Quantity, oi.UnitPrice, oi.KOTStatus, mi.Name AS ItemName
                          FROM OrderItems oi INNER JOIN MST_MenuItem mi ON oi.ItemId = mi.ItemId
                          WHERE oi.OrderId = @OrderId", conn);
                    itemCmd.Parameters.AddWithValue("@OrderId", o.OrderId);
                    using var ir = await itemCmd.ExecuteReaderAsync();
                    while (await ir.ReadAsync())
                    {
                        o.Items.Add(new OrderItem
                        {
                            OrderItemId = (int)ir["OrderItemId"],
                            OrderId = (int)ir["OrderId"],
                            ItemId = (int)ir["ItemId"],
                            ItemName = ir["ItemName"].ToString()!,
                            Quantity = (int)ir["Quantity"],
                            UnitPrice = (decimal)ir["UnitPrice"],
                            KOTStatus = ir["KOTStatus"].ToString()!
                        });
                    }
                }

                return ServiceResponse<List<Order>>.Ok(orders);
            }
            catch (Exception ex)
            {
                return ServiceResponse<List<Order>>.Fail($"Error fetching orders list: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<bool>> CancelOpenOrderAsync(int outletId, int orderId, string reason)
        {
            if (orderId <= 0) return ServiceResponse<bool>.Fail("Invalid order ID.");
            string cleanReason = string.IsNullOrWhiteSpace(reason) ? "Cancelled by cashier" : reason.Trim();

            using var conn = _db.GetConnection();
            await conn.OpenAsync();
            using var tx = conn.BeginTransaction();
            try
            {
                int? tableId = null;
                using (var chk = new SqlCommand(
                    "SELECT TableId, Status FROM Orders WHERE OrderId = @OId AND OutletId = @OutId", conn, tx))
                {
                    chk.Parameters.AddWithValue("@OId", orderId);
                    chk.Parameters.AddWithValue("@OutId", outletId);
                    using var r = await chk.ExecuteReaderAsync();
                    if (!await r.ReadAsync())
                        return ServiceResponse<bool>.Fail("Order not found.");
                    if (!string.Equals(r["Status"]?.ToString(), "Open", StringComparison.OrdinalIgnoreCase))
                        return ServiceResponse<bool>.Fail("Only open/running KOTs can be cancelled.");
                    if (r["TableId"] != DBNull.Value) tableId = Convert.ToInt32(r["TableId"]);
                }

                using (var upd = new SqlCommand(
                    @"UPDATE Orders
                      SET Status = 'Cancelled',
                          ClosedAt = GETDATE(),
                          Notes = LTRIM(RTRIM(ISNULL(Notes, '') + CASE WHEN ISNULL(Notes, '') = '' THEN '' ELSE ' | ' END + '[VOID: ' + @Reason + ']'))
                      WHERE OrderId = @OId AND OutletId = @OutId", conn, tx))
                {
                    upd.Parameters.AddWithValue("@Reason", cleanReason);
                    upd.Parameters.AddWithValue("@OId", orderId);
                    upd.Parameters.AddWithValue("@OutId", outletId);
                    await upd.ExecuteNonQueryAsync();
                }

                using (var updItems = new SqlCommand(
                    "UPDATE OrderItems SET KOTStatus = 'Cancelled' WHERE OrderId = @OId", conn, tx))
                {
                    updItems.Parameters.AddWithValue("@OId", orderId);
                    await updItems.ExecuteNonQueryAsync();
                }

                if (tableId.HasValue)
                {
                    // Only release table if no other Open order exists; revert to Reserved if today's reservation is still active
                    using var releaseTbl = new SqlCommand(
                        @"UPDATE t
                          SET t.Status = CASE
                              WHEN EXISTS (
                                  SELECT 1 FROM Reservations r
                                  WHERE r.TableId = @TId AND r.OutletId = @OId
                                    AND CAST(r.ResvDate AS DATE) = CAST(GETDATE() AS DATE)
                                    AND r.Status IN ('Confirmed', 'Reserved')
                              ) THEN 'Reserved'
                              ELSE 'Free'
                          END
                          FROM MST_Table t
                          INNER JOIN MST_FloorArea a ON t.AreaId = a.AreaId
                          WHERE t.TableId = @TId AND a.OutletId = @OId
                            AND NOT EXISTS (SELECT 1 FROM Orders o WHERE o.TableId = @TId AND o.OutletId = @OId AND o.Status = 'Open')", conn, tx);
                    releaseTbl.Parameters.AddWithValue("@TId", tableId.Value);
                    releaseTbl.Parameters.AddWithValue("@OId", outletId);
                    await releaseTbl.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();
                return ServiceResponse<bool>.Ok(true, $"KOT #{orderId} cancelled and table released.");
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                return ServiceResponse<bool>.Fail($"Failed to cancel KOT: {ex.Message}");
            }
        }
    }
}
