using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SharvayaPetPooja.Models.AI;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Controllers
{
    [Authorize]
    [SharvayaPetPooja.Helpers.RequireModule(SharvayaPetPooja.Models.ModuleCodes.AiSuite)]
    public class AIController : Controller
    {
        private readonly IAIService _aiService;

        public AIController(IAIService aiService)
        {
            _aiService = aiService;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var res = await _aiService.GetDashboardAnalyticsAsync(GetOutletId());
            if (!res.Success)
            {
                TempData["Error"] = res.Message;
                return View(new AIDashboardViewModel());
            }

            return View(res.Data);
        }

        [HttpPost]
        [AllowAnonymous]
        public async Task<IActionResult> GetSmartUpsell([FromBody] SmartUpsellRequest request)
        {
            var res = await _aiService.GetSmartUpsellAsync(GetOutletId(), request?.CartItemIds ?? new());
            return Json(new { success = res.Success, items = res.Data ?? new(), message = res.Message });
        }

        [HttpPost]
        [AllowAnonymous]
        public async Task<IActionResult> ParseSmartOrder([FromBody] SmartOrderRequest request)
        {
            var res = await _aiService.ParseSmartOrderPromptAsync(GetOutletId(), request?.Prompt ?? string.Empty);
            return Json(new { 
                success = res.Success && (res.Data?.Success == true), 
                message = res.Data?.Message ?? res.Message, 
                items = res.Data?.Items ?? new(),
                unmatched = res.Data?.UnmatchedWords ?? new()
            });
        }

        [HttpPost]
        [AllowAnonymous]
        public async Task<IActionResult> AskCopilot([FromBody] CopilotQueryRequest request)
        {
            var userName = User.Identity?.IsAuthenticated == true ? User.Identity.Name : null;
            var userRole = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
            var res = await _aiService.ProcessCopilotQueryAsync(
                GetOutletId(),
                request?.Query ?? string.Empty,
                request?.Language ?? "en",
                userName,
                userRole,
                request?.History);
            return Json(new { 
                success = res.Success, 
                answer = res.Data?.Answer ?? "No response", 
                category = res.Data?.Category ?? "General",
                usedLlm = res.Data?.UsedLlm ?? false,
                actions = res.Data?.QuickActions ?? new()
            });
        }

        private int GetOutletId() => SharvayaPetPooja.Helpers.OutletContextHelper.GetActiveOutletId(HttpContext);
    }
}
