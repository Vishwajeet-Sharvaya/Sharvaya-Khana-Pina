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

        [HttpGet]
        public async Task<IActionResult> TableMaster(string? search, string? area)
        {
            int outletId = GetOutletId();
            var groupedRes = await _tableService.GetTablesGroupedAsync(outletId);
            var areas = await _tableService.GetFloorAreasAsync(outletId);

            var allTables = (groupedRes.Data ?? new List<(string AreaName, List<RestaurantTable> Tables)>())
                .SelectMany(g => g.Tables)
                .OrderBy(t => t.AreaName)
                .ThenBy(t => t.TableNumber)
                .ToList();

            var filtered = allTables;
            if (!string.IsNullOrWhiteSpace(area))
            {
                filtered = filtered.Where(t => string.Equals(t.AreaName, area.Trim(), System.StringComparison.OrdinalIgnoreCase)).ToList();
            }
            if (!string.IsNullOrWhiteSpace(search))
            {
                string q = search.Trim();
                filtered = filtered.Where(t =>
                    t.TableNumber.Contains(q, System.StringComparison.OrdinalIgnoreCase) ||
                    t.AreaName.Contains(q, System.StringComparison.OrdinalIgnoreCase) ||
                    t.Status.Contains(q, System.StringComparison.OrdinalIgnoreCase)
                ).ToList();
            }

            ViewBag.FloorAreas = areas;
            ViewBag.Search = search ?? "";
            ViewBag.SelectedArea = area ?? "";
            ViewBag.TotalTables = allTables.Count;
            ViewBag.TotalAreas = areas.Count;
            ViewBag.TotalSeats = allTables.Sum(t => t.Capacity);
            ViewBag.FreeTables = allTables.Count(t => string.Equals(t.Status, "Free", System.StringComparison.OrdinalIgnoreCase));

            if (!groupedRes.Success) TempData["Error"] = groupedRes.Message;
            return View(filtered);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveTableMaster([FromBody] TableMasterSaveDto dto)
        {
            if (dto == null)
                return Json(new { success = false, message = "Invalid table data." });

            var res = await _tableService.SaveTableAsync(GetOutletId(), dto.TableId, dto.TableNumber, dto.Capacity, dto.AreaId, dto.NewAreaName);
            return Json(new { success = res.Success, message = res.Message });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteTableMaster(int id)
        {
            var res = await _tableService.DeleteTableAsync(GetOutletId(), id);
            return Json(new { success = res.Success, message = res.Message });
        }

        public class TableMasterSaveDto
        {
            public int TableId { get; set; }
            public string TableNumber { get; set; } = "";
            public int Capacity { get; set; } = 4;
            public int? AreaId { get; set; }
            public string? NewAreaName { get; set; }
        }

        private int GetOutletId() => SharvayaPetPooja.Helpers.OutletContextHelper.GetActiveOutletId(HttpContext);
        private int GetUserId() => int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var u) ? u : 1;
    }
}
