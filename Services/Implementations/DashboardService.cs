using System;
using System.Threading.Tasks;
using SharvayaPetPooja.Helpers;
using SharvayaPetPooja.Models;
using SharvayaPetPooja.Models.ViewModels;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Services.Implementations
{
    /// <summary>
    /// Dashboard KPI & summary service backed by dbo.sp_Dashboard_GetSummary.
    /// </summary>
    public class DashboardService : IDashboardService
    {
        private readonly DatabaseHelper _db;
        public DashboardService(DatabaseHelper db) => _db = db;

        public async Task<DashboardViewModel> GetSummaryAsync(int outletId)
        {
            var model = new DashboardViewModel();
            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();
                using var cmd = DatabaseHelper.CreateSpCommand(conn, "dbo.sp_Dashboard_GetSummary", new { OutletId = outletId });
                using var r = await cmd.ExecuteReaderAsync();

                if (await r.ReadAsync())
                {
                    model.TodayOrders = Convert.ToInt32(r["TodayOrders"]);
                    model.TodayRevenue = Convert.ToDecimal(r["TodayRevenue"]);
                    model.TotalTables = Convert.ToInt32(r["TotalTables"]);
                    model.ActiveTables = Convert.ToInt32(r["ActiveTables"]);
                    model.PendingKOTs = Convert.ToInt32(r["PendingKOTs"]);
                    model.TotalCustomers = Convert.ToInt32(r["TotalCustomers"]);
                    model.TodayReservations = Convert.ToInt32(r["TodayReservations"]);
                }

                if (await r.NextResultAsync())
                {
                    while (await r.ReadAsync())
                    {
                        model.TopItems.Add(new TopMenuItem
                        {
                            ItemName = r["ItemName"].ToString()!,
                            TotalQuantity = Convert.ToInt32(r["TotalQuantity"]),
                            TotalRevenue = Convert.ToDecimal(r["TotalRevenue"])
                        });
                    }
                }

                if (await r.NextResultAsync())
                {
                    while (await r.ReadAsync())
                    {
                        model.RecentOrders.Add(new Order
                        {
                            OrderId = Convert.ToInt32(r["OrderId"]),
                            OrderType = r["OrderType"].ToString()!,
                            Status = r["Status"].ToString()!,
                            TotalAmount = Convert.ToDecimal(r["TotalAmount"]),
                            CustomerName = r["CustomerName"] == DBNull.Value ? null : r["CustomerName"].ToString(),
                            TableNumber = r["TableNumber"] == DBNull.Value ? null : r["TableNumber"].ToString(),
                            CreatedAt = Convert.ToDateTime(r["CreatedAt"])
                        });
                    }
                }

                if (await r.NextResultAsync())
                {
                    while (await r.ReadAsync())
                    {
                        model.LowStockItems.Add(new RawMaterial
                        {
                            MaterialId = Convert.ToInt32(r["MaterialId"]),
                            Name = r["Name"].ToString()!,
                            Unit = r["Unit"].ToString()!,
                            CurrentStock = Convert.ToDecimal(r["CurrentStock"]),
                            ReorderLevel = Convert.ToDecimal(r["ReorderLevel"])
                        });
                    }
                }
            }
            catch
            {
                // Keep empty model on fresh/uninitialized DB
            }

            return model;
        }
    }
}
