using Microsoft.AspNetCore.Mvc;
using SharvayaPetPooja.Models.DTOs;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Controllers.Api
{
    [Route("api/v1/orders")]
    public class OrdersApiController : ApiBaseController
    {
        private readonly IBillingService _billingService;

        public OrdersApiController(IBillingService billingService)
        {
            _billingService = billingService;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] string? search, [FromQuery] string? type, [FromQuery] string? status, [FromQuery] DateTime? fromDate, [FromQuery] DateTime? toDate)
        {
            var res = await _billingService.GetOrdersListAsync(GetOutletId(), search, type, status, fromDate, toDate);
            if (!res.Success)
                return BadRequest(new { success = false, message = res.Message });

            return Ok(new { success = true, count = res.Data?.Count ?? 0, data = res.Data });
        }

        [HttpGet("running")]
        public async Task<IActionResult> GetRunning()
        {
            var res = await _billingService.GetOrdersListAsync(GetOutletId(), null, null, "Open", null, null);
            if (!res.Success)
                return BadRequest(new { success = false, message = res.Message });

            return Ok(new { success = true, count = res.Data?.Count ?? 0, data = res.Data });
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetById(int id)
        {
            var res = await _billingService.GetReceiptAsync(GetOutletId(), id);
            if (!res.Success || res.Data == null)
                return NotFound(new { success = false, message = res.Message });

            return Ok(new { success = true, data = res.Data });
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] PlaceOrderRequest request)
        {
            if (!ModelState.IsValid)
                return BadRequest(new { success = false, message = "Invalid order payload.", errors = ModelState });

            var res = await _billingService.PlaceOrderAsync(GetOutletId(), GetUserId(), request);
            if (!res.Success)
                return BadRequest(new { success = false, message = res.Message });

            var receipt = await _billingService.GetReceiptAsync(GetOutletId(), res.Data);
            return CreatedAtAction(nameof(GetById), new { id = res.Data }, new
            {
                success = true,
                orderId = res.Data,
                orderNumber = receipt.Data?.Order?.OrderNumber,
                companyId = receipt.Data?.Order?.CompanyId ?? 1,
                finYear = receipt.Data?.Order?.FinYear,
                message = res.Message,
                data = receipt.Data?.Order
            });
        }

        [HttpPost("{id:int}/items")]
        public async Task<IActionResult> AddExtraItems(int id, [FromBody] AddOrderItemsRequest request)
        {
            request.OrderId = id;
            var res = await _billingService.AddItemsToOrderAsync(GetOutletId(), request);
            if (!res.Success)
                return BadRequest(new { success = false, message = res.Message });

            return Ok(new { success = true, message = res.Message, data = res.Data });
        }

        [HttpPost("{id:int}/settle")]
        public async Task<IActionResult> Settle(int id, [FromBody] SettleOrderRequest request)
        {
            request.OrderId = id;
            var res = await _billingService.SettleOrderAsync(GetOutletId(), request);
            if (!res.Success)
                return BadRequest(new { success = false, message = res.Message });

            var receipt = await _billingService.GetReceiptAsync(GetOutletId(), res.Data);
            return Ok(new
            {
                success = true,
                orderId = res.Data,
                orderNumber = receipt.Data?.Order?.OrderNumber,
                message = res.Message,
                data = receipt.Data?.Order
            });
        }
    }
}
