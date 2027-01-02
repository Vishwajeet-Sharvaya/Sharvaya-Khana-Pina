using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SharvayaPetPooja.Helpers;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Controllers
{
    [Authorize(Roles = "SuperAdmin,Admin,Manager")]
    [RequireModule(SharvayaPetPooja.Models.ModuleCodes.Reports)]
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

        [HttpGet]
        public async Task<IActionResult> ZReport(DateTime? date, [FromServices] IBillingService billingService)
        {
            var reportDate = (date ?? DateTime.Today).Date;
            var ordersRes = await billingService.GetOrdersListAsync(
                OutletContextHelper.GetActiveOutletId(HttpContext),
                null, null, null, reportDate, reportDate);

            var allOrders = ordersRes.Data ?? new List<Models.Order>();
            var closed = allOrders.Where(o => string.Equals(o.Status, "Closed", StringComparison.OrdinalIgnoreCase)).ToList();
            var cancelled = allOrders.Where(o => string.Equals(o.Status, "Cancelled", StringComparison.OrdinalIgnoreCase)).ToList();
            var open = allOrders.Where(o => string.Equals(o.Status, "Open", StringComparison.OrdinalIgnoreCase)).ToList();

            ViewBag.ReportDate = reportDate;
            ViewBag.ClosedCount = closed.Count;
            ViewBag.CancelledCount = cancelled.Count;
            ViewBag.OpenCount = open.Count;
            ViewBag.GrossSales = closed.Sum(o => o.SubTotal);
            ViewBag.TotalDiscount = closed.Sum(o => o.DiscountAmount);
            ViewBag.TotalTax = closed.Sum(o => o.TaxAmount);
            ViewBag.NetRevenue = closed.Sum(o => o.TotalAmount);
            ViewBag.CashTotal = closed.Where(o => string.Equals(o.PaymentMode, "Cash", StringComparison.OrdinalIgnoreCase)).Sum(o => o.TotalAmount);
            ViewBag.UpiTotal = closed.Where(o => string.Equals(o.PaymentMode, "UPI", StringComparison.OrdinalIgnoreCase)).Sum(o => o.TotalAmount);
            ViewBag.CardTotal = closed.Where(o => string.Equals(o.PaymentMode, "Card", StringComparison.OrdinalIgnoreCase)).Sum(o => o.TotalAmount);
            ViewBag.OtherPayTotal = closed.Where(o =>
                !string.Equals(o.PaymentMode, "Cash", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(o.PaymentMode, "UPI", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(o.PaymentMode, "Card", StringComparison.OrdinalIgnoreCase)).Sum(o => o.TotalAmount);

            return View(closed);
        }
    }
}
