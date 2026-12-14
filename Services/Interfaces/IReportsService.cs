using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace SharvayaPetPooja.Services.Interfaces
{
    public class ReportsSummaryResult
    {
        public int TotalOrders { get; set; }
        public decimal TotalRevenue { get; set; }
        public decimal TotalTax { get; set; }
        public decimal TotalDiscount { get; set; }
        public List<(string Date, decimal Revenue)> DailyData { get; set; } = new();
        public List<(string Name, int Qty, decimal Rev)> TopItems { get; set; } = new();
    }

    public interface IReportsService
    {
        Task<ReportsSummaryResult> GetSummaryAndChartsAsync(int outletId, DateTime from, DateTime to);
    }
}
