using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SharvayaPetPooja.Models;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Controllers
{
    [Authorize]
    public class MenuController : Controller
    {
        private readonly IMenuService _menuService;
        public MenuController(IMenuService menuService) => _menuService = menuService;

        public async Task<IActionResult> Index(int? categoryId, string? search, string? type)
        {
            var itemsRes = await _menuService.GetMenuItemsAsync(GetOutletId(), categoryId, search, type);
            var catsRes = await _menuService.GetCategoriesAsync(GetOutletId());

            ViewBag.Categories = catsRes.Data ?? new List<(int, string)>();
            ViewBag.SelectedCategory = categoryId;
            ViewBag.Search = search;
            ViewBag.SelectedType = type;

            if (!itemsRes.Success)
            {
                TempData["Error"] = itemsRes.Message;
                return View(new List<MenuItem>());
            }
            return View(itemsRes.Data);
        }

        [HttpGet]
        public async Task<IActionResult> Create()
        {
            var catsRes = await _menuService.GetCategoriesAsync(GetOutletId());
            ViewBag.Categories = catsRes.Data ?? new List<(int, string)>();
            return View(new MenuItem { IsAvailable = true, IsVeg = true, TaxRate = 5.0m });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(MenuItem model)
        {
            if (!ModelState.IsValid)
            {
                var catsRes = await _menuService.GetCategoriesAsync(GetOutletId());
                ViewBag.Categories = catsRes.Data ?? new List<(int, string)>();
                return View(model);
            }

            var result = await _menuService.CreateMenuItemAsync(GetOutletId(), model);
            if (!result.Success)
            {
                TempData["Error"] = result.Message;
                var catsRes = await _menuService.GetCategoriesAsync(GetOutletId());
                ViewBag.Categories = catsRes.Data ?? new List<(int, string)>();
                return View(model);
            }

            TempData["Success"] = result.Message;
            return RedirectToAction("Index");
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var itemRes = await _menuService.GetMenuItemByIdAsync(GetOutletId(), id);
            if (!itemRes.Success || itemRes.Data == null) return NotFound();

            var catsRes = await _menuService.GetCategoriesAsync(GetOutletId());
            ViewBag.Categories = catsRes.Data ?? new List<(int, string)>();
            return View(itemRes.Data);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(MenuItem model)
        {
            if (!ModelState.IsValid)
            {
                var catsRes = await _menuService.GetCategoriesAsync(GetOutletId());
                ViewBag.Categories = catsRes.Data ?? new List<(int, string)>();
                return View(model);
            }

            var result = await _menuService.UpdateMenuItemAsync(GetOutletId(), model);
            if (!result.Success)
            {
                TempData["Error"] = result.Message;
                var catsRes = await _menuService.GetCategoriesAsync(GetOutletId());
                ViewBag.Categories = catsRes.Data ?? new List<(int, string)>();
                return View(model);
            }

            TempData["Success"] = result.Message;
            return RedirectToAction("Index");
        }

        [HttpPost]
        public async Task<IActionResult> ToggleAvailability(int id)
        {
            var result = await _menuService.ToggleAvailabilityAsync(id);
            if (!result.Success) TempData["Error"] = result.Message;
            return RedirectToAction("Index");
        }

        private int GetOutletId() => SharvayaPetPooja.Helpers.OutletContextHelper.GetActiveOutletId(HttpContext);
    }
}
