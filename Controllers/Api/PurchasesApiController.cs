using Microsoft.AspNetCore.Mvc;
using SharvayaPetPooja.Models.DTOs;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Controllers.Api
{
    [Route("api/v1/purchases")]
    public class PurchasesApiController : ApiBaseController
    {
        private readonly IPurchaseService _purchaseService;

        public PurchasesApiController(IPurchaseService purchaseService)
        {
            _purchaseService = purchaseService;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] string? search, [FromQuery] string? status, [FromQuery] DateTime? fromDate, [FromQuery] DateTime? toDate, [FromQuery] string? finYear)
        {
            var res = await _purchaseService.GetPurchasesIndexAsync(GetOutletId(), search, status, fromDate, toDate, finYear);
            if (!res.Success)
                return BadRequest(new { success = false, message = res.Message });

            return Ok(new { success = true, data = res.Data });
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetById(int id)
        {
            var res = await _purchaseService.GetPurchaseDetailsAsync(GetOutletId(), id);
            if (!res.Success || res.Data == null)
                return NotFound(new { success = false, message = res.Message });

            return Ok(new { success = true, data = res.Data });
        }

        [HttpGet("next-invoice")]
        public async Task<IActionResult> GetNextInvoice([FromQuery] DateTime? invoiceDate)
        {
            var res = await _purchaseService.GetNextInvoiceNumberAsync(GetOutletId(), invoiceDate ?? DateTime.Today);
            if (!res.Success)
                return BadRequest(new { success = false, message = res.Message });

            return Ok(new
            {
                success = true,
                invoiceNumber = res.Data.InvoiceNumber,
                finYear = res.Data.FinYear,
                companyId = res.Data.CompanyId
            });
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] PurchaseOrderCreateDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(new { success = false, message = "Invalid purchase payload.", errors = ModelState });

            var res = await _purchaseService.CreatePurchaseOrderAsync(GetOutletId(), GetUserId(), GetUserName(), dto);
            if (!res.Success)
                return BadRequest(new { success = false, message = res.Message });

            var details = await _purchaseService.GetPurchaseDetailsAsync(GetOutletId(), res.Data);
            return CreatedAtAction(nameof(GetById), new { id = res.Data }, new
            {
                success = true,
                poId = res.Data,
                invoiceNumber = details.Data?.PurchaseOrder?.InvoiceNumber,
                message = res.Message,
                data = details.Data?.PurchaseOrder
            });
        }

        [HttpPost("{id:int}/post-stock")]
        public async Task<IActionResult> PostStock(int id)
        {
            var res = await _purchaseService.PostStockAsync(GetOutletId(), id, GetUserName());
            if (!res.Success)
                return BadRequest(new { success = false, message = res.Message });

            return Ok(new { success = true, message = res.Message });
        }
    }
}
