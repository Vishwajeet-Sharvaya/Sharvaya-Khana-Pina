using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using SharvayaPetPooja.Common;
using SharvayaPetPooja.Helpers;
using SharvayaPetPooja.Models;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Services.Implementations
{
    public class ReservationService : IReservationService
    {
        private readonly DatabaseHelper _db;
        public ReservationService(DatabaseHelper db) => _db = db;

        public async Task<ServiceResponse<List<Reservation>>> GetReservationsAsync(int outletId, string? search, string? status, DateTime? date)
        {
            try
            {
                var reservations = new List<Reservation>();
                using var conn = _db.GetConnection();
                await conn.OpenAsync();

                var query = @"SELECT r.ResvId, r.OutletId, r.CustomerName, r.Phone, r.GuestCount, r.TableId,
                                     r.ResvDate, r.ResvTime, r.Status, r.Notes, r.CreatedAt, t.TableNumber
                              FROM Reservations r LEFT JOIN MST_Table t ON r.TableId = t.TableId
                              WHERE r.OutletId = @OId";

                if (!string.IsNullOrWhiteSpace(search))
                    query += " AND (r.CustomerName LIKE @Search OR r.Phone LIKE @Search OR t.TableNumber LIKE @Search)";
                if (!string.IsNullOrWhiteSpace(status))
                    query += " AND r.Status = @Status";
                if (date.HasValue)
                    query += " AND r.ResvDate = @ResvDate";

                query += " ORDER BY r.ResvDate DESC, r.ResvTime DESC";

                using (var cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@OId", outletId);
                    if (!string.IsNullOrWhiteSpace(search)) cmd.Parameters.AddWithValue("@Search", $"%{search.Trim()}%");
                    if (!string.IsNullOrWhiteSpace(status)) cmd.Parameters.AddWithValue("@Status", status);
                    if (date.HasValue) cmd.Parameters.AddWithValue("@ResvDate", date.Value.Date);

                    using var reader = await cmd.ExecuteReaderAsync();
                    while (await reader.ReadAsync())
                    {
                        reservations.Add(new Reservation
                        {
                            ResvId = (int)reader["ResvId"],
                            OutletId = (int)reader["OutletId"],
                            CustomerName = reader["CustomerName"].ToString()!,
                            Phone = reader["Phone"] == DBNull.Value ? null : reader["Phone"].ToString(),
                            GuestCount = (int)reader["GuestCount"],
                            TableId = reader["TableId"] == DBNull.Value ? null : (int)reader["TableId"],
                            TableNumber = reader["TableNumber"] == DBNull.Value ? null : reader["TableNumber"].ToString(),
                            ResvDate = (DateTime)reader["ResvDate"],
                            ResvTime = (TimeSpan)reader["ResvTime"],
                            Status = reader["Status"].ToString()!,
                            Notes = reader["Notes"] == DBNull.Value ? null : reader["Notes"].ToString(),
                            CreatedAt = (DateTime)reader["CreatedAt"]
                        });
                    }
                }

                return ServiceResponse<List<Reservation>>.Ok(reservations);
            }
            catch (Exception ex)
            {
                return ServiceResponse<List<Reservation>>.Fail($"Error loading reservations: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<int>> CreateReservationAsync(int outletId, Reservation reservation)
        {
            if (string.IsNullOrWhiteSpace(reservation.CustomerName))
                return ServiceResponse<int>.Fail("Customer Name is required.");

            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();

                // Validate table status if a table is assigned
                if (reservation.TableId.HasValue)
                {
                    using var chkTbl = new SqlCommand(
                        @"SELECT t.Status,
                                 (SELECT COUNT(*) FROM Orders o WHERE o.TableId = t.TableId AND o.OutletId = @OId AND o.Status = 'Open') AS OpenCnt
                          FROM MST_Table t
                          INNER JOIN MST_FloorArea a ON t.AreaId = a.AreaId
                          WHERE t.TableId = @TId AND a.OutletId = @OId", conn);
                    chkTbl.Parameters.AddWithValue("@TId", reservation.TableId.Value);
                    chkTbl.Parameters.AddWithValue("@OId", outletId);
                    using var tr = await chkTbl.ExecuteReaderAsync();
                    if (!await tr.ReadAsync())
                        return ServiceResponse<int>.Fail("Selected table not found in this outlet.");

                    var tblStatus = tr["Status"]?.ToString() ?? "Free";
                    var openCnt = Convert.ToInt32(tr["OpenCnt"]);
                    if (reservation.ResvDate.Date == DateTime.Today &&
                        (openCnt > 0 || string.Equals(tblStatus, "Occupied", StringComparison.OrdinalIgnoreCase)))
                    {
                        return ServiceResponse<int>.Fail("Cannot reserve an Occupied table with an active order for today.");
                    }
                }

                int resvId;
                using (var cmd = new SqlCommand(
                    @"INSERT INTO Reservations(OutletId, CustomerName, Phone, GuestCount, TableId, ResvDate, ResvTime, Status, Notes)
                      VALUES(@OId, @Name, @Phone, @Guests, @TableId, @Date, @Time, @Status, @Notes);
                      SELECT SCOPE_IDENTITY();", conn))
                {
                    cmd.Parameters.AddWithValue("@OId", outletId);
                    cmd.Parameters.AddWithValue("@Name", reservation.CustomerName.Trim());
                    cmd.Parameters.AddWithValue("@Phone", (object?)reservation.Phone ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@Guests", reservation.GuestCount);
                    cmd.Parameters.AddWithValue("@TableId", (object?)reservation.TableId ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@Date", reservation.ResvDate.Date);
                    cmd.Parameters.AddWithValue("@Time", reservation.ResvTime);
                    cmd.Parameters.AddWithValue("@Status", string.IsNullOrEmpty(reservation.Status) ? "Confirmed" : reservation.Status);
                    cmd.Parameters.AddWithValue("@Notes", (object?)reservation.Notes ?? DBNull.Value);
                    resvId = Convert.ToInt32(await cmd.ExecuteScalarAsync());
                }

                // Only mark table Reserved immediately if reservation is for today and table is currently Free
                if (reservation.TableId.HasValue && reservation.ResvDate.Date == DateTime.Today)
                {
                    using var updateTable = new SqlCommand(
                        @"UPDATE t SET t.Status = 'Reserved'
                          FROM MST_Table t
                          INNER JOIN MST_FloorArea a ON t.AreaId = a.AreaId
                          WHERE t.TableId = @TId AND a.OutletId = @OId AND t.Status = 'Free'", conn);
                    updateTable.Parameters.AddWithValue("@TId", reservation.TableId.Value);
                    updateTable.Parameters.AddWithValue("@OId", outletId);
                    await updateTable.ExecuteNonQueryAsync();
                }

                return ServiceResponse<int>.Ok(resvId, "Reservation confirmed successfully.");
            }
            catch (Exception ex)
            {
                return ServiceResponse<int>.Fail($"Failed to create reservation: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<bool>> UpdateReservationStatusAsync(int resvId, string status)
        {
            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();
                using var tx = conn.BeginTransaction();

                int? tableId = null;
                int outletId = 0;
                using (var getCmd = new SqlCommand("SELECT TableId, OutletId FROM Reservations WHERE ResvId = @Id", conn, tx))
                {
                    getCmd.Parameters.AddWithValue("@Id", resvId);
                    using var r = await getCmd.ExecuteReaderAsync();
                    if (!await r.ReadAsync())
                    {
                        await tx.RollbackAsync();
                        return ServiceResponse<bool>.Fail("Reservation not found.");
                    }
                    if (r["TableId"] != DBNull.Value) tableId = Convert.ToInt32(r["TableId"]);
                    outletId = Convert.ToInt32(r["OutletId"]);
                }

                using (var cmd = new SqlCommand("UPDATE Reservations SET Status = @Status WHERE ResvId = @Id", conn, tx))
                {
                    cmd.Parameters.AddWithValue("@Status", status);
                    cmd.Parameters.AddWithValue("@Id", resvId);
                    await cmd.ExecuteNonQueryAsync();
                }

                // Automatically release the table back to Free when reservation ends/cancels (if no open order or other active reservation today)
                if (tableId.HasValue && status is "Cancelled" or "Completed" or "NoShow")
                {
                    using var releaseCmd = new SqlCommand(
                        @"UPDATE t SET t.Status = 'Free'
                          FROM MST_Table t
                          INNER JOIN MST_FloorArea a ON t.AreaId = a.AreaId
                          WHERE t.TableId = @TId AND a.OutletId = @OId
                            AND t.Status = 'Reserved'
                            AND NOT EXISTS (SELECT 1 FROM Orders o WHERE o.TableId = t.TableId AND o.OutletId = @OId AND o.Status = 'Open')
                            AND NOT EXISTS (
                                SELECT 1 FROM Reservations r
                                WHERE r.TableId = t.TableId AND r.OutletId = @OId
                                  AND CAST(r.ResvDate AS DATE) = CAST(GETDATE() AS DATE)
                                  AND r.Status IN ('Confirmed', 'Reserved')
                            )", conn, tx);
                    releaseCmd.Parameters.AddWithValue("@TId", tableId.Value);
                    releaseCmd.Parameters.AddWithValue("@OId", outletId);
                    await releaseCmd.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();
                return ServiceResponse<bool>.Ok(true, $"Reservation updated to {status}");
            }
            catch (Exception ex)
            {
                return ServiceResponse<bool>.Fail($"Error updating reservation status: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<List<RestaurantTable>>> GetFreeTablesAsync(int outletId)
        {
            try
            {
                var tables = new List<RestaurantTable>();
                using var conn = _db.GetConnection();
                await conn.OpenAsync();
                using (var cmd = new SqlCommand(
                    @"SELECT t.TableId, t.TableNumber, t.Capacity, t.Status, a.AreaName
                      FROM MST_Table t INNER JOIN MST_FloorArea a ON t.AreaId = a.AreaId
                      WHERE a.OutletId = @OId AND t.Status = 'Free'
                      ORDER BY a.AreaName, t.TableNumber", conn))
                {
                    cmd.Parameters.AddWithValue("@OId", outletId);
                    using var r = await cmd.ExecuteReaderAsync();
                    while (await r.ReadAsync())
                    {
                        tables.Add(new RestaurantTable
                        {
                            TableId = (int)r["TableId"],
                            TableNumber = r["TableNumber"].ToString()!,
                            Capacity = (int)r["Capacity"],
                            Status = r["Status"].ToString()!,
                            AreaName = r["AreaName"].ToString()!
                        });
                    }
                }
                return ServiceResponse<List<RestaurantTable>>.Ok(tables);
            }
            catch (Exception ex)
            {
                return ServiceResponse<List<RestaurantTable>>.Fail($"Error loading free tables: {ex.Message}");
            }
        }
    }
}
