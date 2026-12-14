using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SharvayaPetPooja.Models.DTOs;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Controllers
{
    [AllowAnonymous]
    public class QrMenuController : Controller
    {
        private readonly IQrMenuService _qrService;

        public QrMenuController(IQrMenuService qrService)
        {
            _qrService = qrService;
        }

        [HttpGet("/qr/{token}")]
        public async Task<IActionResult> Index(string token)
        {
            var res = await _qrService.ValidateTokenAndLoadMenuAsync(token);
            if (!res.Success || res.Data == null)
            {
                ViewBag.ErrorMessage = res.Message;
                return View("InvalidQr");
            }
            return View(res.Data);
        }

        [HttpPost("/qr/order")]
        public async Task<IActionResult> PlaceOrder([FromBody] QrPlaceOrderRequest request)
        {
            if (!ModelState.IsValid)
                return BadRequest(new { success = false, message = "Please add at least one dish to your order." });

            var res = await _qrService.SubmitGuestOrderRequestAsync(request);
            return Json(new { success = res.Success, order = res.Data, message = res.Message });
        }

        [HttpGet("/qr/status/{token}/{qrRequestId:long}")]
        public async Task<IActionResult> OrderStatus(string token, long qrRequestId)
        {
            var res = await _qrService.GetGuestOrderStatusAsync(token, qrRequestId);
            return Json(new { success = res.Success, order = res.Data, message = res.Message });
        }
    }
}
