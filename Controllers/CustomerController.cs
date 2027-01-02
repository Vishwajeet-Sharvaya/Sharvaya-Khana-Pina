using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SharvayaPetPooja.Helpers;
using SharvayaPetPooja.Models;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Controllers
{
    [Authorize]
    [RequireModule(ModuleCodes.CrmLoyalty)]
    public class CustomerController : Controller
    {
        private readonly ICustomerService _customerService;
        public CustomerController(ICustomerService customerService) => _customerService = customerService;

        public async Task<IActionResult> Index(string? search, string? sort)
        {
            var customers = await _customerService.GetCustomersAsync(GetOutletId(), search, sort);
            ViewBag.Search = search;
            ViewBag.Sort = sort;
            return View(customers);
        }

        [HttpGet]
        public IActionResult Create() => View(new Customer());

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Customer model)
        {
            if (!ModelState.IsValid) return View(model);
            await _customerService.CreateCustomerAsync(GetOutletId(), model);
            TempData["Success"] = $"Customer '{model.Name}' added!";
            return RedirectToAction("Index");
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveCustomer([FromBody] Customer model)
        {
            var res = await _customerService.SaveCustomerAsync(GetOutletId(), model);
            return Json(new { success = res.Success, customerId = res.CustomerId, message = res.Message });
        }

        [HttpGet]
        public async Task<IActionResult> SearchJson(string? q)
        {
            var list = await _customerService.SearchQuickAsync(GetOutletId(), q);
            return Json(new { success = true, customers = list });
        }

        [HttpGet]
        public async Task<IActionResult> Reviews(string? source, int? rating, string? search)
        {
            var vm = await _customerService.GetOutletReviewsAsync(GetOutletId(), source, rating, search);
            return View(vm);
        }

        [HttpGet]
        public async Task<IActionResult> LiveReviewsJson(string? source, int? rating, string? search)
        {
            var vm = await _customerService.GetOutletReviewsAsync(GetOutletId(), source, rating, search);
            return Json(new { success = true, data = vm });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> SubmitReview(string customerName, int rating, string comment, string source = "Dine-In", int? orderId = null)
        {
            var ctx = OutletContextHelper.GetTenantContext(HttpContext);
            var res = await _customerService.AddReviewAsync(ctx.CompanyId, ctx.OutletId, customerName, rating, comment, source, orderId, User.Identity?.Name);
            TempData[res.Success ? "Success" : "Error"] = res.Message;
            return RedirectToAction(nameof(Reviews));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ReplyReview(int feedbackId, string reply)
        {
            var res = await _customerService.ReplyToReviewAsync(GetOutletId(), feedbackId, reply, User.Identity?.Name);
            TempData[res.Success ? "Success" : "Error"] = res.Message;
            return RedirectToAction(nameof(Reviews));
        }

        private int GetOutletId() => OutletContextHelper.GetActiveOutletId(HttpContext);
    }
}
