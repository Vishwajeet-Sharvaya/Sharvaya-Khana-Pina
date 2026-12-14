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
                    @"SELECT t.TableId, t.TableNumber, t.Capacity, t.Status, a.AreaName,
                             o.OrderId AS ActiveOrderId, o.TotalAmount AS ActiveOrderTotal, o.CustomerName AS ActiveCustomerName
                      FROM MST_Table t 
                      INNER JOIN MST_FloorArea a ON t.AreaId = a.AreaId
                      LEFT JOIN Orders o ON t.TableId = o.TableId AND o.Status = 'Open'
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

        public async Task<ServiceResponse<bool>> UpdateStatusAsync(int outletId, int tableId, string status)
        {
            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();

                // Validation: Cannot mark Reserved without confirmed reservation or advance bill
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

                    int billCount = 0;
                    using (var checkBill = new SqlCommand(
                        @"SELECT COUNT(*) FROM Orders 
                          WHERE TableId = @TId AND OutletId = @OId 
                            AND CAST(CreatedAt AS DATE) = CAST(GETDATE() AS DATE)", conn))
                    {
                        checkBill.Parameters.AddWithValue("@TId", tableId);
                        checkBill.Parameters.AddWithValue("@OId", outletId);
                        billCount = Convert.ToInt32(await checkBill.ExecuteScalarAsync());
                    }

                    if (resvCount == 0 && billCount == 0)
                    {
                        return ServiceResponse<bool>.Fail("Cannot mark table as Reserved without a valid booking bill or confirmed reservation. Please book via Reservation with booking details or an advance bill.");
                    }
                }
                // Validation: Cannot mark Occupied without an open order
                else if (status == "Occupied")
                {
                    int openOrderCount = 0;
                    using (var checkOrder = new SqlCommand(
                        @"SELECT COUNT(*) FROM Orders 
                          WHERE TableId = @TId AND OutletId = @OId AND Status = 'Open'", conn))
                    {
                        checkOrder.Parameters.AddWithValue("@TId", tableId);
                        checkOrder.Parameters.AddWithValue("@OId", outletId);
                        openOrderCount = Convert.ToInt32(await checkOrder.ExecuteScalarAsync());
                    }

                    if (openOrderCount == 0)
                    {
                        return ServiceResponse<bool>.Fail("Cannot mark table as Occupied without an active order/bill. Please start an order in POS Billing to seat this table.");
                    }
                }

                using var cmd = new SqlCommand("UPDATE MST_Table SET Status = @S WHERE TableId = @Id", conn);
                cmd.Parameters.AddWithValue("@S", status);
                cmd.Parameters.AddWithValue("@Id", tableId);
                await cmd.ExecuteNonQueryAsync();

                return ServiceResponse<bool>.Ok(true, $"Table status successfully updated to {status}.");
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

                // 3. Mark Table Status as Reserved
                using (var cmd = new SqlCommand("UPDATE MST_Table SET Status = 'Reserved' WHERE TableId = @TId", conn, tx))
                {
                    cmd.Parameters.AddWithValue("@TId", request.TableId);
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
