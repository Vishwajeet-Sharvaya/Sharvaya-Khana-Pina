using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SharvayaPetPooja.Helpers;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Controllers
{
    [Authorize]
    public class DashboardController : Controller
    {
        private readonly IDashboardService _dashboardService;
        public DashboardController(IDashboardService dashboardService) => _dashboardService = dashboardService;

        public async Task<IActionResult> Index()
        {
            var model = await _dashboardService.GetSummaryAsync(OutletContextHelper.GetActiveOutletId(HttpContext));
            return View(model);
        }
    }
}
