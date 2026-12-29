using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SharvayaPetPooja.Models;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Controllers
{
    [Authorize(Roles = "SuperAdmin,Admin,Manager")]
    public class MenuController : Controller
    {
        private static readonly string[] AllowedImageExtensions = { ".jpg", ".jpeg", ".png", ".webp" };
        private const long MaxImageBytes = 5 * 1024 * 1024; // 5 MB

        private readonly IMenuService _menuService;
        private readonly IWebHostEnvironment _env;

        public MenuController(IMenuService menuService, IWebHostEnvironment env)
        {
            _menuService = menuService;
            _env = env;
        }

        public async Task<IActionResult> Index(int? categoryId, string? search, string? type)
        {
            var itemsRes = await _menuService.GetMenuItemsAsync(GetOutletId(), categoryId, search, type);
            await PopulateCategoriesAsync();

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
            await PopulateCategoriesAsync();
            return View(new MenuItem { IsAvailable = true, IsVeg = true, TaxRate = 5.0m });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(MenuItem model, IFormFile? imageFile)
        {
            if (!ModelState.IsValid)
            {
                await PopulateCategoriesAsync();
                return View(model);
            }

            var imgResult = await ResolveUploadedImageAsync(imageFile, model.ImageUrl, model.Name);
            if (!imgResult.Ok)
            {
                TempData["Error"] = imgResult.Error;
                await PopulateCategoriesAsync();
                return View(model);
            }
            if (!string.IsNullOrWhiteSpace(imgResult.Url))
                model.ImageUrl = imgResult.Url;

            var result = await _menuService.CreateMenuItemAsync(GetOutletId(), model);
            if (!result.Success)
            {
                TempData["Error"] = result.Message;
                await PopulateCategoriesAsync();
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

            await PopulateCategoriesAsync();
            return View(itemRes.Data);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(MenuItem model, IFormFile? imageFile)
        {
            if (!ModelState.IsValid)
            {
                await PopulateCategoriesAsync();
                return View(model);
            }

            var imgResult = await ResolveUploadedImageAsync(imageFile, model.ImageUrl, model.Name);
            if (!imgResult.Ok)
            {
                TempData["Error"] = imgResult.Error;
                await PopulateCategoriesAsync();
                return View(model);
            }
            if (!string.IsNullOrWhiteSpace(imgResult.Url))
                model.ImageUrl = imgResult.Url;

            var result = await _menuService.UpdateMenuItemAsync(GetOutletId(), model);
            if (!result.Success)
            {
                TempData["Error"] = result.Message;
                await PopulateCategoriesAsync();
                return View(model);
            }

            TempData["Success"] = result.Message;
            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> QuickSave(MenuItem model, IFormFile? imageFile)
        {
            if (string.IsNullOrWhiteSpace(model.Name) || model.CategoryId <= 0 || model.Price <= 0)
            {
                TempData["Error"] = "Please provide a valid Dish Name, Category, and Price.";
                return RedirectToAction("Index");
            }

            var imgResult = await ResolveUploadedImageAsync(imageFile, model.ImageUrl, model.Name);
            if (!imgResult.Ok)
            {
                TempData["Error"] = imgResult.Error;
                return RedirectToAction("Index");
            }
            if (!string.IsNullOrWhiteSpace(imgResult.Url))
                model.ImageUrl = imgResult.Url;

            if (model.ItemId > 0)
            {
                var res = await _menuService.UpdateMenuItemAsync(GetOutletId(), model);
                TempData[res.Success ? "Success" : "Error"] = res.Message;
            }
            else
            {
                var res = await _menuService.CreateMenuItemAsync(GetOutletId(), model);
                TempData[res.Success ? "Success" : "Error"] = res.Message;
            }

            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UploadImage(int itemId, IFormFile? imageFile, string? imageUrl)
        {
            if (itemId <= 0)
                return Json(new { success = false, message = "Invalid menu item." });

            var existing = await _menuService.GetMenuItemByIdAsync(GetOutletId(), itemId);
            if (!existing.Success || existing.Data == null)
                return Json(new { success = false, message = "Menu item not found." });

            var imgResult = await ResolveUploadedImageAsync(imageFile, imageUrl, existing.Data.Name);
            if (!imgResult.Ok || string.IsNullOrWhiteSpace(imgResult.Url))
                return Json(new { success = false, message = imgResult.Error ?? "Please select an image file or enter a valid image URL." });

            var updateRes = await _menuService.UpdateMenuItemImageAsync(GetOutletId(), itemId, imgResult.Url);
            if (!updateRes.Success)
                return Json(new { success = false, message = updateRes.Message });

            // Clean up old custom timestamped upload if replaced
            TryDeleteOldCustomImage(existing.Data.ImageUrl, imgResult.Url);

            return Json(new { success = true, imageUrl = imgResult.Url, message = $"Photo updated for {existing.Data.Name}!" });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdatePrice(int itemId, decimal price)
        {
            var res = await _menuService.UpdateMenuItemPriceAsync(GetOutletId(), itemId, price);
            return Json(new { success = res.Success, price, message = res.Message });
        }

        private void TryDeleteOldCustomImage(string? oldUrl, string? newUrl)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(oldUrl) || string.Equals(oldUrl, newUrl, StringComparison.OrdinalIgnoreCase)) return;
                if (!oldUrl.StartsWith("/images/menu/", StringComparison.OrdinalIgnoreCase)) return;
                var fileName = Path.GetFileName(oldUrl);
                // Only remove user-uploaded timestamped files (ending with -<13digits>.ext), never seed photos
                if (!Regex.IsMatch(fileName, @"-\d{13}\.(jpg|jpeg|png|webp)$", RegexOptions.IgnoreCase)) return;
                var fullPath = Path.Combine(_env.WebRootPath, "images", "menu", fileName);
                if (System.IO.File.Exists(fullPath)) System.IO.File.Delete(fullPath);
            }
            catch { }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateCategory(string name)
        {
            var res = await _menuService.CreateCategoryAsync(GetOutletId(), name);
            TempData[res.Success ? "Success" : "Error"] = res.Message;
            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var res = await _menuService.DeleteMenuItemAsync(GetOutletId(), id);
            TempData[res.Success ? "Success" : "Error"] = res.Message;
            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleAvailability(int id)
        {
            var result = await _menuService.ToggleAvailabilityAsync(id);
            if (!result.Success) TempData["Error"] = result.Message;
            return RedirectToAction("Index");
        }

        private async Task PopulateCategoriesAsync()
        {
            var catsRes = await _menuService.GetCategoriesAsync(GetOutletId());
            var list = (catsRes.Data ?? new List<(int Id, string Name)>())
                .Select(c => new Category { CategoryId = c.Id, Name = c.Name })
                .ToList();
            ViewBag.Categories = list;
        }

        private async Task<(bool Ok, string? Url, string? Error)> ResolveUploadedImageAsync(IFormFile? file, string? externalUrl, string? dishName)
        {
            if (file != null && file.Length > 0)
            {
                if (file.Length > MaxImageBytes)
                    return (false, null, "Image file is too large (max 5 MB).");

                var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
                if (!AllowedImageExtensions.Contains(ext))
                    return (false, null, "Only JPG, JPEG, PNG, and WEBP image files are allowed.");

                var slug = Regex.Replace((dishName ?? "dish").ToLowerInvariant(), @"[^a-z0-9]+", "-").Trim('-');
                if (string.IsNullOrEmpty(slug)) slug = "dish";

                var folder = Path.Combine(_env.WebRootPath, "images", "menu");
                Directory.CreateDirectory(folder);

                var fileName = $"{slug}-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}{ext}";
                var fullPath = Path.Combine(folder, fileName);

                await using (var stream = new FileStream(fullPath, FileMode.Create))
                {
                    await file.CopyToAsync(stream);
                }

                return (true, $"/images/menu/{fileName}", null);
            }

            if (!string.IsNullOrWhiteSpace(externalUrl))
            {
                var trimmed = externalUrl.Trim();
                if (trimmed.StartsWith("/images/menu/", StringComparison.OrdinalIgnoreCase))
                {
                    return (true, trimmed, null);
                }

                if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) &&
                    (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
                {
                    // Download external image and store properly in wwwroot/images/menu/
                    try
                    {
                        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
                        http.DefaultRequestHeaders.UserAgent.ParseAdd("SharvyaKhanaPina/1.0");
                        using var resp = await http.GetAsync(uri);
                        if (!resp.IsSuccessStatusCode)
                            return (false, null, "Could not download image from that URL.");

                        var bytes = await resp.Content.ReadAsByteArrayAsync();
                        if (bytes.Length == 0 || bytes.Length > MaxImageBytes)
                            return (false, null, "Downloaded image is empty or exceeds 5 MB.");

                        var ct = resp.Content.Headers.ContentType?.MediaType?.ToLowerInvariant() ?? "";
                        var ext = ct.Contains("png") ? ".png" : ct.Contains("webp") ? ".webp" : ".jpg";

                        var slug = Regex.Replace((dishName ?? "dish").ToLowerInvariant(), @"[^a-z0-9]+", "-").Trim('-');
                        if (string.IsNullOrEmpty(slug)) slug = "dish";

                        var folder = Path.Combine(_env.WebRootPath, "images", "menu");
                        Directory.CreateDirectory(folder);

                        var fileName = $"{slug}-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}{ext}";
                        var fullPath = Path.Combine(folder, fileName);
                        await System.IO.File.WriteAllBytesAsync(fullPath, bytes);

                        return (true, $"/images/menu/{fileName}", null);
                    }
                    catch
                    {
                        return (false, null, "Failed to save image from URL into local menu folder.");
                    }
                }
                return (false, null, "Image URL must start with http://, https://, or /images/menu/.");
            }

            return (true, null, null);
        }

        private int GetOutletId() => SharvayaPetPooja.Helpers.OutletContextHelper.GetActiveOutletId(HttpContext);
    }
}
