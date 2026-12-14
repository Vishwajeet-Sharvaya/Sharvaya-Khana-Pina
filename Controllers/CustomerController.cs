using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SharvayaPetPooja.Helpers;
using SharvayaPetPooja.Models;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Controllers
{
    [Authorize]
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

        [HttpGet]
        public async Task<IActionResult> SearchJson(string? q)
        {
            var list = await _customerService.SearchQuickAsync(GetOutletId(), q);
            return Json(new { success = true, customers = list });
        }

        private int GetOutletId() => OutletContextHelper.GetActiveOutletId(HttpContext);
    }
}
