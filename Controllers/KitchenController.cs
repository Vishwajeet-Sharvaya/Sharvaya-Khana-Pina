using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SharvayaPetPooja.Models;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Controllers
{
    [Authorize]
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

        [HttpPost]
        public async Task<IActionResult> UpdateItemStatus(int orderItemId, string status)
        {
            var result = await _kitchenService.UpdateItemStatusAsync(orderItemId, status);
            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                return Json(new { success = result.Success, message = result.Message, orderItemId, status });

            return RedirectToAction("Index");
        }

        [HttpPost]
        public async Task<IActionResult> MarkOrderAllReady(int orderId)
        {
            return await UpdateOrderStatus(orderId, "Ready");
        }

        [HttpPost]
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
