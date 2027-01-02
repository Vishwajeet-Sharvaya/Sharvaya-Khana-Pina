using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SharvayaPetPooja.Helpers;
using SharvayaPetPooja.Models;
using SharvayaPetPooja.Models.DTOs;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Controllers
{
    [Authorize(Roles = "SuperAdmin,Admin,Manager")]
    [RequireModule(ModuleCodes.Inventory)]
    public class InventoryController : Controller
    {
        private readonly IInventoryService _inventoryService;

        public InventoryController(IInventoryService inventoryService)
        {
            _inventoryService = inventoryService;
        }

        public async Task<IActionResult> Index(string? search, string? filter)
        {
            var items = await _inventoryService.GetInventoryListAsync(GetOutletId(), search, filter);
            ViewBag.Search = search;
            ViewBag.Filter = filter;
            return View(items);
        }

        [HttpGet]
        public async Task<IActionResult> ProductMaster(string? search, string? category, bool showInactive = false)
        {
            var res = await _inventoryService.GetProductMasterAsync(GetOutletId(), search, category, showInactive);
            if (!res.Success)
            {
                TempData["Error"] = res.Message;
                return View(new ProductMasterViewModel());
            }
            return View(res.Data);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveProduct([FromBody] ProductMasterSaveDto dto)
        {
            if (!ModelState.IsValid)
            {
                var errors = string.Join("; ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
                return Json(new { success = false, message = string.IsNullOrWhiteSpace(errors) ? "Invalid product details." : errors });
            }

            var res = await _inventoryService.SaveProductAsync(GetOutletId(), dto, GetUserName());
            return Json(new { success = res.Success, materialId = res.Data, message = res.Message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleProductStatus(int id)
        {
            var res = await _inventoryService.ToggleProductStatusAsync(GetOutletId(), id);
            return Json(new { success = res.Success, isActive = res.Data, message = res.Message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteProduct(int id)
        {
            var res = await _inventoryService.DeleteProductAsync(GetOutletId(), id);
            return Json(new { success = res.Success, message = res.Message });
        }

        [HttpGet]
        public async Task<IActionResult> StockPosting(DateTime? fromDate, DateTime? toDate, string? search)
        {
            var res = await _inventoryService.GetStockPostingPageAsync(GetOutletId(), fromDate, toDate, search);
            if (!res.Success)
            {
                TempData["Error"] = res.Message;
                return View(new StockPostingPageViewModel());
            }
            return View(res.Data);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SubmitStockPosting([FromBody] StockPostingCreateDto dto)
        {
            if (!ModelState.IsValid)
            {
                var errors = string.Join("; ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
                return Json(new { success = false, message = string.IsNullOrWhiteSpace(errors) ? "Invalid stock posting data." : errors });
            }

            var res = await _inventoryService.PostStockVoucherAsync(GetOutletId(), GetUserName(), dto);
            return Json(new
            {
                success = res.Success,
                postingId = res.Data.postingId,
                voucherNumber = res.Data.voucherNumber,
                message = res.Message
            });
        }

        [HttpGet]
        public IActionResult Create() => View(new RawMaterial());

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(RawMaterial model)
        {
            if (!ModelState.IsValid) return View(model);

            var dto = new ProductMasterSaveDto
            {
                ProductCode = model.ProductCode,
                Name = model.Name,
                Category = model.Category,
                Unit = model.Unit,
                OpeningStock = model.CurrentStock,
                ReorderLevel = model.ReorderLevel,
                CostPerUnit = model.CostPerUnit,
                HsnCode = model.HsnCode,
                IsActive = true
            };

            var res = await _inventoryService.SaveProductAsync(GetOutletId(), dto, GetUserName());
            if (res.Success)
                TempData["Success"] = res.Message;
            else
                TempData["Error"] = res.Message;

            return RedirectToAction(nameof(Index));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> AdjustStock(int materialId, decimal adjustment, string reason)
        {
            var res = await _inventoryService.AdjustSingleStockAsync(GetOutletId(), materialId, adjustment, reason, GetUserName());
            if (res.Success)
                TempData["Success"] = $"Stock adjusted ({adjustment:+0.##;-0.##}) and logged to stock ledger.";
            else
                TempData["Error"] = res.Message;

            return RedirectToAction(nameof(Index));
        }

        private int GetOutletId() => SharvayaPetPooja.Helpers.OutletContextHelper.GetActiveOutletId(HttpContext);
        private string GetUserName() => User.Identity?.Name ?? "Admin User";
    }
}
