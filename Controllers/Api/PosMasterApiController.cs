using Microsoft.AspNetCore.Mvc;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Controllers.Api
{
    [Route("api/v1")]
    public class PosMasterApiController : ApiBaseController
    {
        private readonly IBillingService _billingService;
        private readonly IInventoryService _inventoryService;
        private readonly IKitchenService _kitchenService;

        public PosMasterApiController(
            IBillingService billingService,
            IInventoryService inventoryService,
            IKitchenService kitchenService)
        {
            _billingService = billingService;
            _inventoryService = inventoryService;
            _kitchenService = kitchenService;
        }

        [HttpGet("menu")]
        public async Task<IActionResult> GetMenu()
        {
            var res = await _billingService.GetBillingViewModelAsync(GetOutletId());
            if (!res.Success || res.Data == null)
                return BadRequest(new { success = false, message = res.Message });

            return Ok(new
            {
                success = true,
                categories = res.Data.Categories,
                items = res.Data.MenuItems
            });
        }

        [HttpGet("tables")]
        public async Task<IActionResult> GetTables()
        {
            var res = await _billingService.GetBillingViewModelAsync(GetOutletId());
            if (!res.Success || res.Data == null)
                return BadRequest(new { success = false, message = res.Message });

            return Ok(new
            {
                success = true,
                tables = res.Data.Tables,
                openOrders = res.Data.OpenOrders
            });
        }

        [HttpGet("inventory/products")]
        public async Task<IActionResult> GetProducts([FromQuery] string? search, [FromQuery] string? category, [FromQuery] bool showInactive = false)
        {
            var res = await _inventoryService.GetProductMasterAsync(GetOutletId(), search, category, showInactive);
            if (!res.Success)
                return BadRequest(new { success = false, message = res.Message });

            return Ok(new { success = true, data = res.Data });
        }

        [HttpGet("inventory/stock-posting")]
        public async Task<IActionResult> GetStockPosting([FromQuery] DateTime? fromDate, [FromQuery] DateTime? toDate, [FromQuery] string? search)
        {
            var res = await _inventoryService.GetStockPostingPageAsync(GetOutletId(), fromDate, toDate, search);
            if (!res.Success)
                return BadRequest(new { success = false, message = res.Message });

            return Ok(new { success = true, data = res.Data });
        }

        [HttpGet("kitchen/kots")]
        public async Task<IActionResult> GetKitchenKots()
        {
            var res = await _kitchenService.GetKdsOrdersAsync(GetOutletId());
            if (!res.Success)
                return BadRequest(new { success = false, message = res.Message });

            return Ok(new { success = true, count = res.Data?.Count ?? 0, data = res.Data });
        }
    }
}
