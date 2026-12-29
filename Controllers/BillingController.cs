using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SharvayaPetPooja.Models.DTOs;
using SharvayaPetPooja.Models.ViewModels;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Controllers
{
    [Authorize]
    public class BillingController : Controller
    {
        private readonly IBillingService _billingService;
        private readonly INotificationService _notificationService;

        public BillingController(IBillingService billingService, INotificationService notificationService)
        {
            _billingService = billingService;
            _notificationService = notificationService;
        }

        public async Task<IActionResult> Index()
        {
            var result = await _billingService.GetBillingViewModelAsync(GetOutletId());
            if (!result.Success)
            {
                TempData["Error"] = result.Message;
                return View(new BillingViewModel());
            }
            return View(result.Data);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> PlaceOrder([FromBody] PlaceOrderRequest request)
        {
            if (!ModelState.IsValid)
            {
                var errors = string.Join("; ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
                return Json(new { success = false, message = string.IsNullOrWhiteSpace(errors) ? "Invalid order data." : errors });
            }

            var result = await _billingService.PlaceOrderAsync(GetOutletId(), GetUserId(), request);
            if (!result.Success)
            {
                return Json(new { success = false, message = result.Message });
            }

            // Retrieve receipt to get total formatted
            var receiptRes = await _billingService.GetReceiptAsync(GetOutletId(), result.Data);
            string totalFormatted = receiptRes.Success && receiptRes.Data?.Order != null
                ? receiptRes.Data.Order.TotalAmount.ToString("N2")
                : "0.00";

            // Only dispatch final paid E-Bill when settled/paid (not for open KOT holding)
            string? waLink = null;
            if (!request.SendKotOnly)
            {
                try
                {
                    var notifyRes = await _notificationService.SendOrderEBillAsync(result.Data, GetOutletId(), overrideEmail: request.CustomerEmail);
                    waLink = notifyRes.Data?.WhatsAppDirectUrl;
                }
                catch { /* Notification failure shouldn't fail order placement */ }
            }

            return Json(new
            {
                success = true,
                orderId = result.Data,
                orderNumber = receiptRes.Data?.Order?.OrderNumber ?? $"ORD-{result.Data}",
                companyId = receiptRes.Data?.Order?.CompanyId ?? 1,
                finYear = receiptRes.Data?.Order?.FinYear ?? "",
                isKotOnly = request.SendKotOnly,
                message = result.Message,
                total = totalFormatted,
                whatsAppUrl = waLink,
                customerEmail = !request.SendKotOnly && !string.IsNullOrWhiteSpace(request.CustomerEmail) ? request.CustomerEmail.Trim() : null
            });
        }

        [HttpGet]
        public async Task<IActionResult> GetOpenOrder(int? orderId, int? tableId)
        {
            var res = await _billingService.GetOpenOrderDetailsAsync(GetOutletId(), orderId, tableId);
            return Json(new { success = res.Success, order = res.Data, message = res.Message });
        }

        [HttpGet]
        public async Task<IActionResult> OverdueKotsJson()
        {
            var res = await _billingService.GetOrdersListAsync(GetOutletId(), null, null, "Open", null, null);
            if (!res.Success || res.Data == null)
                return Json(new { success = false, count = 0, orders = Array.Empty<object>() });

            var now = DateTime.Now;
            var overdue = res.Data
                .Where(o => string.Equals(o.Status, "Open", StringComparison.OrdinalIgnoreCase)
                            && (now - o.CreatedAt).TotalMinutes >= 60)
                .OrderByDescending(o => o.OrderId)
                .Select(o => new
                {
                    orderId = o.OrderId,
                    orderNumber = string.IsNullOrWhiteSpace(o.OrderNumber) ? $"KOT #{o.OrderId}" : o.OrderNumber,
                    tableNumber = o.TableNumber,
                    orderType = o.OrderType,
                    customerName = o.CustomerName,
                    totalAmount = o.TotalAmount,
                    elapsedMinutes = Math.Max(60, (int)(now - o.CreatedAt).TotalMinutes),
                    createdTime = o.CreatedAt.ToString("hh:mm tt")
                })
                .ToList();

            return Json(new { success = true, count = overdue.Count, orders = overdue });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> AddItemsToOrder([FromBody] AddOrderItemsRequest request)
        {
            if (!ModelState.IsValid)
            {
                var errors = string.Join("; ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
                return Json(new { success = false, message = string.IsNullOrWhiteSpace(errors) ? "Invalid extra item data." : errors });
            }

            var res = await _billingService.AddItemsToOrderAsync(GetOutletId(), request);
            return Json(new { success = res.Success, order = res.Data, message = res.Message });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> SettleOrder([FromBody] SettleOrderRequest request)
        {
            if (!ModelState.IsValid)
            {
                var errors = string.Join("; ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
                return Json(new { success = false, message = string.IsNullOrWhiteSpace(errors) ? "Invalid settlement data." : errors });
            }

            var res = await _billingService.SettleOrderAsync(GetOutletId(), request);
            if (!res.Success)
            {
                return Json(new { success = false, message = res.Message });
            }

            var receiptRes = await _billingService.GetReceiptAsync(GetOutletId(), res.Data);
            string totalFormatted = receiptRes.Success && receiptRes.Data?.Order != null
                ? receiptRes.Data.Order.TotalAmount.ToString("N2")
                : "0.00";

            string? waLink = null;
            try
            {
                var notifyRes = await _notificationService.SendOrderEBillAsync(res.Data, GetOutletId(), overrideEmail: request.CustomerEmail);
                waLink = notifyRes.Data?.WhatsAppDirectUrl;
            }
            catch { }

            return Json(new
            {
                success = true,
                orderId = res.Data,
                orderNumber = receiptRes.Data?.Order?.OrderNumber ?? $"ORD-{res.Data}",
                companyId = receiptRes.Data?.Order?.CompanyId ?? 1,
                finYear = receiptRes.Data?.Order?.FinYear ?? "",
                total = totalFormatted,
                whatsAppUrl = waLink,
                customerEmail = string.IsNullOrWhiteSpace(request.CustomerEmail) ? null : request.CustomerEmail.Trim(),
                message = res.Message
            });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelOrder(int orderId, string reason)
        {
            var res = await _billingService.CancelOpenOrderAsync(GetOutletId(), orderId, reason);
            return Json(new { success = res.Success, message = res.Message });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> DispatchEBill(int orderId, bool sendSms = true, bool sendWhatsApp = true, bool sendEmail = true)
        {
            var res = await _notificationService.SendOrderEBillAsync(orderId, GetOutletId(), sendSms, sendWhatsApp, sendEmail);
            return Json(new { 
                success = res.Success, 
                message = res.Message, 
                whatsAppUrl = res.Data?.WhatsAppDirectUrl 
            });
        }

        [HttpGet]
        public async Task<IActionResult> Receipt(int id)
        {
            var result = await _billingService.GetReceiptAsync(GetOutletId(), id);
            if (!result.Success || result.Data == null)
            {
                return NotFound(result.Message);
            }
            return View(result.Data);
        }

        [HttpGet]
        public async Task<IActionResult> GetRecentOrdersJson(int limit = 20)
        {
            var result = await _billingService.GetRecentOrdersAsync(GetOutletId(), limit);
            if (!result.Success)
            {
                return Json(new { success = false, message = result.Message, orders = Array.Empty<object>() });
            }
            return Json(new { success = true, orders = result.Data });
        }

        [HttpGet]
        public async Task<IActionResult> Orders(string? search, string? type, string? status, DateTime? fromDate, DateTime? toDate)
        {
            var result = await _billingService.GetOrdersListAsync(GetOutletId(), search, type, status, fromDate, toDate);
            ViewBag.Search = search;
            ViewBag.SelectedType = type;
            ViewBag.SelectedStatus = status;
            ViewBag.FromDate = fromDate?.ToString("yyyy-MM-dd");
            ViewBag.ToDate = toDate?.ToString("yyyy-MM-dd");

            if (!result.Success)
            {
                TempData["Error"] = result.Message;
                return View(new List<Models.Order>());
            }

            return View(result.Data);
        }

        [HttpGet]
        public async Task<IActionResult> Kot()
        {
            var result = await _billingService.GetOrdersListAsync(GetOutletId(), null, null, null, null, null);
            if (!result.Success || result.Data == null)
            {
                TempData["Error"] = result.Message;
                return View(new List<Models.Order>());
            }

            var relevant = result.Data
                .Where(o => o.Status == "Open" || (o.Status == "Closed" && (o.ClosedAt ?? o.CreatedAt).Date == DateTime.Today))
                .ToList();

            return View(relevant);
        }

        private int GetOutletId() => SharvayaPetPooja.Helpers.OutletContextHelper.GetActiveOutletId(HttpContext);
        private int GetUserId() => int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var u) ? u : 1;
    }
}
