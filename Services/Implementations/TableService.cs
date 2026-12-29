using System;
using System.Collections.Generic;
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
    public class TableService : ITableService
    {
        private readonly DatabaseHelper _db;
        public TableService(DatabaseHelper db) => _db = db;

        public async Task<ServiceResponse<List<(string AreaName, List<RestaurantTable> Tables)>>> GetTablesGroupedAsync(int outletId)
        {
            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();
                using var cmd = new SqlCommand(
                    @"SELECT t.TableId, t.AreaId, t.TableNumber, t.Capacity, t.Status, a.AreaName,
                             o.OrderId AS ActiveOrderId, o.TotalAmount AS ActiveOrderTotal, o.CustomerName AS ActiveCustomerName
                      FROM MST_Table t 
                      INNER JOIN MST_FloorArea a ON t.AreaId = a.AreaId
                      OUTER APPLY (
                          SELECT TOP 1 OrderId, TotalAmount, CustomerName
                          FROM Orders
                          WHERE TableId = t.TableId AND OutletId = @OId AND Status = 'Open'
                          ORDER BY OrderId DESC
                      ) o
                      WHERE a.OutletId = @OId 
                      ORDER BY a.AreaName, t.TableNumber", conn);
                cmd.Parameters.AddWithValue("@OId", outletId);

                var allTables = new List<RestaurantTable>();
                using (var r = await cmd.ExecuteReaderAsync())
                {
                    while (await r.ReadAsync())
                    {
                        allTables.Add(new RestaurantTable
                        {
                            TableId = (int)r["TableId"],
                            AreaId = (int)r["AreaId"],
                            TableNumber = r["TableNumber"].ToString()!,
                            Capacity = (int)r["Capacity"],
                            Status = r["Status"].ToString()!,
                            AreaName = r["AreaName"].ToString()!,
                            ActiveOrderId = r["ActiveOrderId"] == DBNull.Value ? null : (int)r["ActiveOrderId"],
                            ActiveOrderTotal = r["ActiveOrderTotal"] == DBNull.Value ? null : (decimal)r["ActiveOrderTotal"],
                            ActiveCustomerName = r["ActiveCustomerName"] == DBNull.Value ? null : r["ActiveCustomerName"].ToString()
                        });
                    }
                }

                var grouped = allTables.GroupBy(t => t.AreaName).Select(g => (g.Key, g.ToList())).ToList();
                return ServiceResponse<List<(string AreaName, List<RestaurantTable> Tables)>>.Ok(grouped);
            }
            catch (Exception ex)
            {
                return ServiceResponse<List<(string AreaName, List<RestaurantTable> Tables)>>.Fail($"Failed to load tables: {ex.Message}");
            }
        }

        public async Task<List<(int AreaId, string AreaName)>> GetFloorAreasAsync(int outletId)
        {
            var list = new List<(int, string)>();
            using var conn = _db.GetConnection();
            await conn.OpenAsync();
            using var cmd = new SqlCommand("SELECT AreaId, AreaName FROM MST_FloorArea WHERE OutletId = @OId ORDER BY AreaName", conn);
            cmd.Parameters.AddWithValue("@OId", outletId);
            using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                list.Add(((int)r["AreaId"], r["AreaName"].ToString()!));
            }
            return list;
        }

        public async Task<ServiceResponse<bool>> SaveTableAsync(int outletId, int tableId, string tableNumber, int capacity, int? areaId, string? newAreaName)
        {
            tableNumber = (tableNumber ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(tableNumber))
                return ServiceResponse<bool>.Fail("Table name / number is required.");

            capacity = Math.Clamp(capacity <= 0 ? 4 : capacity, 1, 50);

            using var conn = _db.GetConnection();
            await conn.OpenAsync();
            using var tx = conn.BeginTransaction();

            try
            {
                int resolvedAreaId = areaId ?? 0;

                // Create or reuse floor area if user typed a new area name
                if (!string.IsNullOrWhiteSpace(newAreaName))
                {
                    string cleanArea = newAreaName.Trim();
                    using (var findCmd = new SqlCommand("SELECT TOP 1 AreaId FROM MST_FloorArea WHERE OutletId = @OId AND LOWER(AreaName) = LOWER(@Nm)", conn, tx))
                    {
                        findCmd.Parameters.AddWithValue("@OId", outletId);
                        findCmd.Parameters.AddWithValue("@Nm", cleanArea);
                        var existing = await findCmd.ExecuteScalarAsync();
                        if (existing != null && existing != DBNull.Value)
                        {
                            resolvedAreaId = Convert.ToInt32(existing);
                        }
                        else
                        {
                            using var insArea = new SqlCommand("INSERT INTO MST_FloorArea (OutletId, AreaName) VALUES (@OId, @Nm); SELECT SCOPE_IDENTITY();", conn, tx);
                            insArea.Parameters.AddWithValue("@OId", outletId);
                            insArea.Parameters.AddWithValue("@Nm", cleanArea);
                            resolvedAreaId = Convert.ToInt32(await insArea.ExecuteScalarAsync());
                        }
                    }
                }

                if (resolvedAreaId <= 0)
                {
                    using var defArea = new SqlCommand("SELECT TOP 1 AreaId FROM MST_FloorArea WHERE OutletId = @OId ORDER BY AreaId ASC", conn, tx);
                    defArea.Parameters.AddWithValue("@OId", outletId);
                    var found = await defArea.ExecuteScalarAsync();
                    if (found != null && found != DBNull.Value)
                    {
                        resolvedAreaId = Convert.ToInt32(found);
                    }
                    else
                    {
                        using var insDef = new SqlCommand("INSERT INTO MST_FloorArea (OutletId, AreaName) VALUES (@OId, N'Main Hall'); SELECT SCOPE_IDENTITY();", conn, tx);
                        insDef.Parameters.AddWithValue("@OId", outletId);
                        resolvedAreaId = Convert.ToInt32(await insDef.ExecuteScalarAsync());
                    }
                }

                // Prevent duplicate table numbers in the same outlet
                using (var dupCmd = new SqlCommand(@"
                    SELECT COUNT(*) FROM MST_Table t
                    INNER JOIN MST_FloorArea a ON t.AreaId = a.AreaId
                    WHERE a.OutletId = @OId AND LOWER(t.TableNumber) = LOWER(@Num) AND t.TableId <> @TId", conn, tx))
                {
                    dupCmd.Parameters.AddWithValue("@OId", outletId);
                    dupCmd.Parameters.AddWithValue("@Num", tableNumber);
                    dupCmd.Parameters.AddWithValue("@TId", tableId);
                    if (Convert.ToInt32(await dupCmd.ExecuteScalarAsync()) > 0)
                    {
                        await tx.RollbackAsync();
                        return ServiceResponse<bool>.Fail($"Table '{tableNumber}' already exists in this outlet.");
                    }
                }

                if (tableId <= 0)
                {
                    using var ins = new SqlCommand("INSERT INTO MST_Table (AreaId, TableNumber, Capacity, Status) VALUES (@AId, @Num, @Cap, 'Free')", conn, tx);
                    ins.Parameters.AddWithValue("@AId", resolvedAreaId);
                    ins.Parameters.AddWithValue("@Num", tableNumber);
                    ins.Parameters.AddWithValue("@Cap", capacity);
                    await ins.ExecuteNonQueryAsync();
                    await tx.CommitAsync();
                    return ServiceResponse<bool>.Ok(true, $"Table '{tableNumber}' added successfully!");
                }
                else
                {
                    using var upd = new SqlCommand(@"
                        UPDATE t
                        SET t.TableNumber = @Num, t.Capacity = @Cap, t.AreaId = @AId
                        FROM MST_Table t
                        INNER JOIN MST_FloorArea a ON t.AreaId = a.AreaId
                        WHERE t.TableId = @TId AND a.OutletId = @OId", conn, tx);
                    upd.Parameters.AddWithValue("@Num", tableNumber);
                    upd.Parameters.AddWithValue("@Cap", capacity);
                    upd.Parameters.AddWithValue("@AId", resolvedAreaId);
                    upd.Parameters.AddWithValue("@TId", tableId);
                    upd.Parameters.AddWithValue("@OId", outletId);
                    await upd.ExecuteNonQueryAsync();
                    await tx.CommitAsync();
                    return ServiceResponse<bool>.Ok(true, $"Table '{tableNumber}' updated successfully!");
                }
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                return ServiceResponse<bool>.Fail($"Failed to save table: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<bool>> DeleteTableAsync(int outletId, int tableId)
        {
            using var conn = _db.GetConnection();
            await conn.OpenAsync();
            using var tx = conn.BeginTransaction();

            try
            {
                using (var chk = new SqlCommand("SELECT COUNT(*) FROM Orders WHERE TableId = @TId AND OutletId = @OId AND Status = 'Open'", conn, tx))
                {
                    chk.Parameters.AddWithValue("@TId", tableId);
                    chk.Parameters.AddWithValue("@OId", outletId);
                    if (Convert.ToInt32(await chk.ExecuteScalarAsync()) > 0)
                    {
                        await tx.RollbackAsync();
                        return ServiceResponse<bool>.Fail("Cannot delete a table with an active Open order. Settle or cancel the bill first.");
                    }
                }

                // Detach historical closed orders/reservations & remove table QR tokens before deleting table
                foreach (var sql in new[]
                {
                    "UPDATE Orders SET TableId = NULL WHERE TableId = @TId",
                    "UPDATE Reservations SET TableId = NULL WHERE TableId = @TId",
                    "UPDATE QR_OrderRequest SET TableId = NULL WHERE TableId = @TId",
                    "DELETE FROM QR_TableToken WHERE TableId = @TId",
                    "DELETE FROM QR_TableDesignSetting WHERE TableId = @TId"
                })
                {
                    using var c = new SqlCommand(sql, conn, tx);
                    c.Parameters.AddWithValue("@TId", tableId);
                    await c.ExecuteNonQueryAsync();
                }

                using (var del = new SqlCommand(@"
                    DELETE t FROM MST_Table t
                    INNER JOIN MST_FloorArea a ON t.AreaId = a.AreaId
                    WHERE t.TableId = @TId AND a.OutletId = @OId", conn, tx))
                {
                    del.Parameters.AddWithValue("@TId", tableId);
                    del.Parameters.AddWithValue("@OId", outletId);
                    await del.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();
                return ServiceResponse<bool>.Ok(true, "Table deleted successfully.");
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                return ServiceResponse<bool>.Fail($"Failed to delete table: {ex.Message}");
            }
        }

        private static readonly HashSet<string> AllowedStatuses = new(StringComparer.Ordinal)
        {
            "Free", "Occupied", "Reserved", "Cleaning"
        };

        public async Task<ServiceResponse<bool>> UpdateStatusAsync(int outletId, int tableId, string status)
        {
            status = (status ?? string.Empty).Trim();
            if (!AllowedStatuses.Contains(status))
                return ServiceResponse<bool>.Fail($"Invalid table status '{status}'. Allowed: Free, Occupied, Reserved, Cleaning.");

            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();

                // Verify table belongs to active outlet
                string? currentStatus = null;
                using (var chkTbl = new SqlCommand(
                    @"SELECT t.Status
                      FROM MST_Table t
                      INNER JOIN MST_FloorArea a ON t.AreaId = a.AreaId
                      WHERE t.TableId = @TId AND a.OutletId = @OId", conn))
                {
                    chkTbl.Parameters.AddWithValue("@TId", tableId);
                    chkTbl.Parameters.AddWithValue("@OId", outletId);
                    var raw = await chkTbl.ExecuteScalarAsync();
                    if (raw == null || raw == DBNull.Value)
                        return ServiceResponse<bool>.Fail("Table not found in the active outlet.");
                    currentStatus = raw.ToString();
                }

                // Count active Open orders on this table
                int openOrderCount = 0;
                using (var checkOrder = new SqlCommand(
                    @"SELECT COUNT(*) FROM Orders
                      WHERE TableId = @TId AND OutletId = @OId AND Status = 'Open'", conn))
                {
                    checkOrder.Parameters.AddWithValue("@TId", tableId);
                    checkOrder.Parameters.AddWithValue("@OId", outletId);
                    openOrderCount = Convert.ToInt32(await checkOrder.ExecuteScalarAsync());
                }

                // Cannot release/clean/reserve a table that still has an unpaid Open order
                if (openOrderCount > 0 && status != "Occupied")
                {
                    return ServiceResponse<bool>.Fail($"Cannot mark table as {status} while an active Open order exists. Please settle or cancel the bill first.");
                }

                // Cannot mark Occupied without an active open order
                if (status == "Occupied" && openOrderCount == 0)
                {
                    return ServiceResponse<bool>.Fail("Cannot mark table as Occupied without an active order/bill. Please start an order in POS Billing to seat this table.");
                }

                // Cannot mark Reserved without an active Confirmed/Reserved reservation for today
                if (status == "Reserved")
                {
                    int resvCount = 0;
                    using (var checkResv = new SqlCommand(
                        @"SELECT COUNT(*) FROM Reservations
                          WHERE TableId = @TId AND OutletId = @OId
                            AND CAST(ResvDate AS DATE) = CAST(GETDATE() AS DATE)
                            AND Status IN ('Confirmed', 'Reserved')", conn))
                    {
                        checkResv.Parameters.AddWithValue("@TId", tableId);
                        checkResv.Parameters.AddWithValue("@OId", outletId);
                        resvCount = Convert.ToInt32(await checkResv.ExecuteScalarAsync());
                    }

                    if (resvCount == 0)
                    {
                        return ServiceResponse<bool>.Fail("Cannot mark table as Reserved without an active reservation for today. Use 'Reserve with Bill...' instead.");
                    }
                }

                // When releasing a Reserved table back to Free/Cleaning, mark today's active reservations Cancelled/Completed if releasing to Free
                if (string.Equals(currentStatus, "Reserved", StringComparison.OrdinalIgnoreCase) && status == "Free")
                {
                    using var relResv = new SqlCommand(
                        @"UPDATE Reservations
                          SET Status = 'Cancelled'
                          WHERE TableId = @TId AND OutletId = @OId
                            AND CAST(ResvDate AS DATE) = CAST(GETDATE() AS DATE)
                            AND Status IN ('Confirmed', 'Reserved')", conn);
                    relResv.Parameters.AddWithValue("@TId", tableId);
                    relResv.Parameters.AddWithValue("@OId", outletId);
                    await relResv.ExecuteNonQueryAsync();
                }

                using var cmd = new SqlCommand(
                    @"UPDATE t SET t.Status = @S
                      FROM MST_Table t
                      INNER JOIN MST_FloorArea a ON t.AreaId = a.AreaId
                      WHERE t.TableId = @Id AND a.OutletId = @OId", conn);
                cmd.Parameters.AddWithValue("@S", status);
                cmd.Parameters.AddWithValue("@Id", tableId);
                cmd.Parameters.AddWithValue("@OId", outletId);
                await cmd.ExecuteNonQueryAsync();

                return ServiceResponse<bool>.Ok(true, $"Table status updated to {status}.");
            }
            catch (Exception ex)
            {
                return ServiceResponse<bool>.Fail($"Failed to update table status: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<int>> ReserveWithBillAsync(int outletId, int userId, ReserveTableRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.CustomerName))
                return ServiceResponse<int>.Fail("Customer Name is required.");
            if (string.IsNullOrWhiteSpace(request.Phone))
                return ServiceResponse<int>.Fail("Mobile phone number is required.");

            using var conn = _db.GetConnection();
            await conn.OpenAsync();
            using var tx = conn.BeginTransaction();

            try
            {
                // 0. Ensure table belongs to outlet and is Free (no active Open order or existing reservation today)
                string? currentStatus = null;
                using (var chk = new SqlCommand(
                    @"SELECT t.Status
                      FROM MST_Table t
                      INNER JOIN MST_FloorArea a ON t.AreaId = a.AreaId
                      WHERE t.TableId = @TId AND a.OutletId = @OId", conn, tx))
                {
                    chk.Parameters.AddWithValue("@TId", request.TableId);
                    chk.Parameters.AddWithValue("@OId", outletId);
                    var raw = await chk.ExecuteScalarAsync();
                    if (raw == null || raw == DBNull.Value)
                    {
                        await tx.RollbackAsync();
                        return ServiceResponse<int>.Fail("Table not found in the active outlet.");
                    }
                    currentStatus = raw.ToString();
                }

                using (var openChk = new SqlCommand(
                    "SELECT COUNT(*) FROM Orders WHERE TableId = @TId AND OutletId = @OId AND Status = 'Open'", conn, tx))
                {
                    openChk.Parameters.AddWithValue("@TId", request.TableId);
                    openChk.Parameters.AddWithValue("@OId", outletId);
                    if (Convert.ToInt32(await openChk.ExecuteScalarAsync()) > 0 ||
                        string.Equals(currentStatus, "Occupied", StringComparison.OrdinalIgnoreCase))
                    {
                        await tx.RollbackAsync();
                        return ServiceResponse<int>.Fail("Cannot reserve an Occupied table or a table with an active Open order.");
                    }
                }

                if (string.Equals(currentStatus, "Reserved", StringComparison.OrdinalIgnoreCase))
                {
                    await tx.RollbackAsync();
                    return ServiceResponse<int>.Fail("This table is already Reserved for today.");
                }

                if (string.Equals(currentStatus, "Cleaning", StringComparison.OrdinalIgnoreCase))
                {
                    await tx.RollbackAsync();
                    return ServiceResponse<int>.Fail("This table is currently Cleaning. Mark it Free before reserving.");
                }

                // 1. Create Confirmed Reservation
                int resvId;
                using (var cmd = new SqlCommand(
                    @"INSERT INTO Reservations(OutletId, CustomerName, Phone, GuestCount, TableId, ResvDate, ResvTime, Status, Notes)
                      VALUES(@OId, @Name, @Phone, @Guests, @TableId, CAST(GETDATE() AS DATE), CAST(GETDATE() AS TIME), 'Confirmed', @Notes);
                      SELECT SCOPE_IDENTITY();", conn, tx))
                {
                    cmd.Parameters.AddWithValue("@OId", outletId);
                    cmd.Parameters.AddWithValue("@Name", request.CustomerName.Trim());
                    cmd.Parameters.AddWithValue("@Phone", request.Phone.Trim());
                    cmd.Parameters.AddWithValue("@Guests", request.GuestCount <= 0 ? 2 : request.GuestCount);
                    cmd.Parameters.AddWithValue("@TableId", request.TableId);
                    cmd.Parameters.AddWithValue("@Notes", (object?)request.Notes ?? "Table reserved with advance booking deposit");
                    resvId = Convert.ToInt32(await cmd.ExecuteScalarAsync());
                }

                // 2. Generate Advance Booking Bill if advanceAmount > 0
                int? orderId = null;
                if (request.AdvanceAmount > 0)
                {
                    using (var cmd = new SqlCommand(
                        @"INSERT INTO Orders(OutletId, TableId, UserId, OrderType, Status, SubTotal, TaxAmount, TotalAmount, PaymentMode, CustomerName, CustomerPhone, Notes, ClosedAt)
                          VALUES(@OId, @TId, @UId, 'DineIn', 'Closed', @SubTotal, 0, @Total, @PM, @CN, @CP, @Notes, GETDATE());
                          SELECT SCOPE_IDENTITY();", conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@OId", outletId);
                        cmd.Parameters.AddWithValue("@TId", request.TableId);
                        cmd.Parameters.AddWithValue("@UId", userId);
                        cmd.Parameters.AddWithValue("@SubTotal", request.AdvanceAmount);
                        cmd.Parameters.AddWithValue("@Total", request.AdvanceAmount);
                        cmd.Parameters.AddWithValue("@PM", string.IsNullOrWhiteSpace(request.PaymentMode) ? "Cash" : request.PaymentMode);
                        cmd.Parameters.AddWithValue("@CN", request.CustomerName.Trim());
                        cmd.Parameters.AddWithValue("@CP", request.Phone.Trim());
                        cmd.Parameters.AddWithValue("@Notes", $"Advance Table Booking Deposit (Resv #{resvId})");
                        orderId = Convert.ToInt32(await cmd.ExecuteScalarAsync());
                    }

                    using (var cmd = new SqlCommand(
                        "INSERT INTO Payments(OrderId, Amount, Mode) VALUES(@OId, @A, @M)", conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@OId", orderId.Value);
                        cmd.Parameters.AddWithValue("@A", request.AdvanceAmount);
                        cmd.Parameters.AddWithValue("@M", string.IsNullOrWhiteSpace(request.PaymentMode) ? "Cash" : request.PaymentMode);
                        await cmd.ExecuteNonQueryAsync();
                    }
                }

                // 3. Mark Table Status as Reserved (scoped to outlet)
                using (var cmd = new SqlCommand(
                    @"UPDATE t SET t.Status = 'Reserved'
                      FROM MST_Table t
                      INNER JOIN MST_FloorArea a ON t.AreaId = a.AreaId
                      WHERE t.TableId = @TId AND a.OutletId = @OId", conn, tx))
                {
                    cmd.Parameters.AddWithValue("@TId", request.TableId);
                    cmd.Parameters.AddWithValue("@OId", outletId);
                    await cmd.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();

                string msg = $"Table reserved successfully for {request.CustomerName} (Resv #{resvId})!" + 
                             (orderId.HasValue ? $" Advance Bill #{orderId.Value} generated." : "");

                return ServiceResponse<int>.Ok(orderId ?? resvId, msg);
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                return ServiceResponse<int>.Fail($"Failed to reserve table: {ex.Message}");
            }
        }
    }
}
