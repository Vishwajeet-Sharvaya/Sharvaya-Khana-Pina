using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SharvayaPetPooja.Helpers;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Controllers
{
    [Authorize]
    public class ReportsController : Controller
    {
        private readonly IReportsService _reportsService;
        public ReportsController(IReportsService reportsService) => _reportsService = reportsService;

        public async Task<IActionResult> Index(DateTime? from, DateTime? to)
        {
            from ??= DateTime.Today.AddDays(-30);
            to ??= DateTime.Today;

            var summary = await _reportsService.GetSummaryAndChartsAsync(
                OutletContextHelper.GetActiveOutletId(HttpContext),
                from.Value,
                to.Value);

            ViewBag.From = from.Value.ToString("yyyy-MM-dd");
            ViewBag.To = to.Value.ToString("yyyy-MM-dd");
            ViewBag.TotalOrders = summary.TotalOrders;
            ViewBag.TotalRevenue = summary.TotalRevenue;
            ViewBag.TotalTax = summary.TotalTax;
            ViewBag.TotalDiscount = summary.TotalDiscount;
            ViewBag.DailyLabels = System.Text.Json.JsonSerializer.Serialize(summary.DailyData.Select(d => d.Date).ToList());
            ViewBag.DailyRevenue = System.Text.Json.JsonSerializer.Serialize(summary.DailyData.Select(d => d.Revenue).ToList());
            ViewBag.TopItems = summary.TopItems;

            return View();
        }
    }
}
