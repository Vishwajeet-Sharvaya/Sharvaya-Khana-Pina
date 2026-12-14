using System;
using System.Threading.Tasks;
using SharvayaPetPooja.Helpers;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Services.Implementations
{
    /// <summary>
    /// Sales & analytical reports service backed by dbo.sp_Reports_GetSummaryAndCharts.
    /// </summary>
    public class ReportsService : IReportsService
    {
        private readonly DatabaseHelper _db;
        public ReportsService(DatabaseHelper db) => _db = db;

        public async Task<ReportsSummaryResult> GetSummaryAndChartsAsync(int outletId, DateTime from, DateTime to)
        {
            var res = new ReportsSummaryResult();
            using var conn = _db.GetConnection();
            await conn.OpenAsync();
            using var cmd = DatabaseHelper.CreateSpCommand(conn, "dbo.sp_Reports_GetSummaryAndCharts", new
            {
                OutletId = outletId,
                FromDate = from.Date,
                ToDate = to.Date
            });
            using var r = await cmd.ExecuteReaderAsync();

            if (await r.ReadAsync())
            {
                res.TotalOrders = Convert.ToInt32(r["TotalOrders"]);
                res.TotalRevenue = Convert.ToDecimal(r["TotalRevenue"]);
                res.TotalTax = Convert.ToDecimal(r["TotalTax"]);
                res.TotalDiscount = Convert.ToDecimal(r["TotalDiscount"]);
            }

            if (await r.NextResultAsync())
            {
                while (await r.ReadAsync())
                {
                    res.DailyData.Add((Convert.ToDateTime(r["OrderDate"]).ToString("dd MMM"), Convert.ToDecimal(r["Revenue"])));
                }
            }

            if (await r.NextResultAsync())
            {
                while (await r.ReadAsync())
                {
                    res.TopItems.Add((r["ItemName"].ToString()!, Convert.ToInt32(r["TotalQuantity"]), Convert.ToDecimal(r["TotalRevenue"])));
                }
            }

            return res;
        }
    }
}
