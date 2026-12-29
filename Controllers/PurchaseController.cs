using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SharvayaPetPooja.Models;
using SharvayaPetPooja.Models.DTOs;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Controllers
{
    [Authorize(Roles = "SuperAdmin,Admin,Manager")]
    public class PurchaseController : Controller
    {
        private readonly IPurchaseService _purchaseService;

        public PurchaseController(IPurchaseService purchaseService)
        {
            _purchaseService = purchaseService;
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? search, string? status, DateTime? fromDate, DateTime? toDate, string? finYear)
        {
            var res = await _purchaseService.GetPurchasesIndexAsync(GetOutletId(), search, status, fromDate, toDate, finYear);
            var createData = await _purchaseService.GetCreatePageDataAsync(GetOutletId());
            ViewBag.CreateModel = createData.Data ?? new PurchaseOrderCreatePageViewModel();

            if (!res.Success)
            {
                TempData["Error"] = res.Message;
                return View(new PurchaseIndexViewModel());
            }

            return View(res.Data);
        }

        [HttpGet]
        public async Task<IActionResult> Create()
        {
            var res = await _purchaseService.GetCreatePageDataAsync(GetOutletId());
            if (!res.Success)
            {
                TempData["Error"] = res.Message;
                return RedirectToAction(nameof(Index));
            }

            return View(res.Data);
        }

        [HttpGet]
        public async Task<IActionResult> GetNextInvoiceNumber(DateTime? invoiceDate)
        {
            var date = invoiceDate ?? DateTime.Today;
            var res = await _purchaseService.GetNextInvoiceNumberAsync(GetOutletId(), date);
            return Json(new
            {
                success = res.Success,
                invoiceNumber = res.Data.InvoiceNumber,
                finYear = res.Data.FinYear,
                companyId = res.Data.CompanyId,
                message = res.Message
            });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateOrder([FromBody] PurchaseOrderCreateDto dto)
        {
            if (!ModelState.IsValid)
            {
                var errors = string.Join("; ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
                return Json(new { success = false, message = string.IsNullOrWhiteSpace(errors) ? "Invalid purchase bill data." : errors });
            }

            var res = await _purchaseService.CreatePurchaseOrderAsync(GetOutletId(), GetUserId(), GetUserName(), dto);
            return Json(new { success = res.Success, poId = res.Data, message = res.Message });
        }

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var res = await _purchaseService.GetPurchaseDetailsAsync(GetOutletId(), id);
            if (!res.Success || res.Data == null)
            {
                TempData["Error"] = res.Message;
                return RedirectToAction(nameof(Index));
            }

            return View(res.Data);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> PostStock(int id)
        {
            var res = await _purchaseService.PostStockAsync(GetOutletId(), id, GetUserName());
            if (res.Success)
                TempData["Success"] = res.Message;
            else
                TempData["Error"] = res.Message;

            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpGet]
        public async Task<IActionResult> StockHistory(int? materialId)
        {
            var res = await _purchaseService.GetStockHistoryAsync(GetOutletId(), materialId, 100);
            ViewBag.SelectedMaterialId = materialId;

            // Also get materials list for filter
            var createData = await _purchaseService.GetCreatePageDataAsync(GetOutletId());
            ViewBag.Materials = createData.Data?.RawMaterials ?? new();

            return View(res.Data ?? new());
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> QuickAddSupplier([FromBody] Supplier supplier)
        {
            var res = await _purchaseService.CreateSupplierAsync(GetOutletId(), supplier);
            return Json(new { success = res.Success, supplierId = res.Data, message = res.Message });
        }

        private int GetOutletId() => SharvayaPetPooja.Helpers.OutletContextHelper.GetActiveOutletId(HttpContext);
        private int GetUserId() => int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var u) ? u : 1;
        private string GetUserName() => User.Identity?.Name ?? "Admin User";
    }
}
