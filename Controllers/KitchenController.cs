using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SharvayaPetPooja.Models;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Controllers
{
    [Authorize]
    [SharvayaPetPooja.Helpers.RequireModule(ModuleCodes.Kds)]
    public class KitchenController : Controller
    {
        private readonly IKitchenService _kitchenService;
        public KitchenController(IKitchenService kitchenService) => _kitchenService = kitchenService;

        public async Task<IActionResult> Index()
        {
            var result = await _kitchenService.GetKdsOrdersAsync(GetOutletId());
            if (!result.Success)
            {
                TempData["Error"] = result.Message;
                return View(new List<Order>());
            }
            return View(result.Data);
        }

        [HttpGet]
        public async Task<IActionResult> KdsTickJson()
        {
            var result = await _kitchenService.GetKdsOrdersAsync(GetOutletId());
            if (!result.Success || result.Data == null)
                return Json(new { success = false, count = 0, maxOrderId = 0 });

            int maxId = result.Data.Count > 0 ? result.Data.Max(o => o.OrderId) : 0;
            return Json(new { success = true, count = result.Data.Count, maxOrderId = maxId });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateItemStatus(int orderItemId, string status)
        {
            var result = await _kitchenService.UpdateItemStatusAsync(orderItemId, status);
            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                return Json(new { success = result.Success, message = result.Message, orderItemId, status });

            return RedirectToAction("Index");
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkOrderAllReady(int orderId)
        {
            return await UpdateOrderStatus(orderId, "Ready");
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateOrderStatus(int orderId, string status)
        {
            var result = await _kitchenService.UpdateOrderStatusAsync(orderId, status);
            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                return Json(new { success = result.Success, message = result.Message, orderId, status });

            return RedirectToAction("Index");
        }

        private int GetOutletId() => SharvayaPetPooja.Helpers.OutletContextHelper.GetActiveOutletId(HttpContext);
    }
}
