using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SharvayaPetPooja.Helpers;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Controllers
{
    public class OnlineOrderDto
    {
        public int OnlineOrderId { get; set; }
        public string Platform { get; set; } = "Zomato";
        public string ExternalOrderId { get; set; } = "";
        public string CustomerName { get; set; } = "";
        public string? CustomerPhone { get; set; }
        public decimal Amount { get; set; }
        public decimal PlatformCommission { get; set; }
        public string Status { get; set; } = "New";
        public DateTime ReceivedAt { get; set; }
        public string? Items { get; set; }
    }

    [Authorize]
    [RequireModule(SharvayaPetPooja.Models.ModuleCodes.OnlineOrders)]
    public class OnlineOrdersController : Controller
    {
        private readonly IOnlineOrdersService _onlineOrdersService;
        public OnlineOrdersController(IOnlineOrdersService onlineOrdersService) => _onlineOrdersService = onlineOrdersService;

        public async Task<IActionResult> Index()
        {
            var list = await _onlineOrdersService.GetOrdersAsync(OutletContextHelper.GetActiveOutletId(HttpContext));
            return View(list);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> SimulateIncomingOrder(string platform)
        {
            var msg = await _onlineOrdersService.SimulateIncomingOrderAsync(
                OutletContextHelper.GetActiveOutletId(HttpContext),
                platform);
            TempData["Success"] = msg;
            return RedirectToAction("Index");
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStatus(int id, string status)
        {
            await _onlineOrdersService.UpdateStatusAsync(id, status);
            return RedirectToAction("Index");
        }
    }
}
