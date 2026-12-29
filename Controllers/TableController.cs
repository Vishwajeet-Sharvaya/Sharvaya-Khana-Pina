using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SharvayaPetPooja.Models;
using SharvayaPetPooja.Models.DTOs;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Controllers
{
    [Authorize]
    public class TableController : Controller
    {
        private readonly ITableService _tableService;
        public TableController(ITableService tableService) => _tableService = tableService;

        public async Task<IActionResult> Index()
        {
            int outletId = GetOutletId();
            var result = await _tableService.GetTablesGroupedAsync(outletId);
            ViewBag.FloorAreas = await _tableService.GetFloorAreasAsync(outletId);
            if (!result.Success)
            {
                TempData["Error"] = result.Message;
                return View(new List<(string AreaName, List<RestaurantTable> Tables)>());
            }
            return View(result.Data);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveTable(int tableId, string tableNumber, int capacity, int? areaId, string? newAreaName)
        {
            if (tableId > 0)
            {
                TempData["Error"] = "Existing tables cannot be edited.";
                return RedirectToAction("Index");
            }
            var res = await _tableService.SaveTableAsync(GetOutletId(), 0, tableNumber, capacity, areaId, newAreaName);
            TempData[res.Success ? "Success" : "Error"] = res.Message;
            return RedirectToAction("Index");
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteTable(int tableId)
        {
            var res = await _tableService.DeleteTableAsync(GetOutletId(), tableId);
            TempData[res.Success ? "Success" : "Error"] = res.Message;
            return RedirectToAction("Index");
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStatus(int tableId, string status)
        {
            var result = await _tableService.UpdateStatusAsync(GetOutletId(), tableId, status);
            if (!result.Success)
            {
                if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                    return Json(new { success = false, message = result.Message });

                TempData["Error"] = result.Message;
                return RedirectToAction("Index");
            }

            TempData["Success"] = result.Message;
            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                return Json(new { success = true, tableId, status, message = result.Message });

            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ReserveWithBill(ReserveTableRequest request)
        {
            if (!ModelState.IsValid)
            {
                var errors = string.Join("; ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
                TempData["Error"] = errors;
                return RedirectToAction("Index");
            }

            var result = await _tableService.ReserveWithBillAsync(GetOutletId(), GetUserId(), request);
            if (!result.Success)
            {
                TempData["Error"] = result.Message;
                return RedirectToAction("Index");
            }

            TempData["Success"] = result.Message;
            if (request.AdvanceAmount > 0)
            {
                TempData["PrintReceiptId"] = result.Data;
            }

            return RedirectToAction("Index");
        }

        private int GetOutletId() => SharvayaPetPooja.Helpers.OutletContextHelper.GetActiveOutletId(HttpContext);
        private int GetUserId() => int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var u) ? u : 1;
    }
}
