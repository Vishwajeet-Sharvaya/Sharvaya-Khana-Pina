using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SharvayaPetPooja.Models;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Controllers
{
    [Authorize(Roles = "SuperAdmin,Admin,Manager")]
    [SharvayaPetPooja.Helpers.RequireModule(ModuleCodes.Staff)]
    public class StaffController : Controller
    {
        private readonly IStaffService _staffService;

        public StaffController(IStaffService staffService)
        {
            _staffService = staffService;
        }

        public async Task<IActionResult> Index(string? search, int? roleId, bool? activeOnly)
        {
            int outletId = GetOutletId();

            var staffResult = await _staffService.GetStaffListAsync(outletId, search, roleId, activeOnly);
            var rolesResult = await _staffService.GetRolesAsync();

            ViewBag.Roles = rolesResult.Data ?? new List<(int Id, string Name)>();
            ViewBag.Search = search;
            ViewBag.SelectedRoleId = roleId;
            ViewBag.ActiveOnly = activeOnly;

            if (!staffResult.Success)
            {
                TempData["Error"] = staffResult.Message;
            }

            return View(staffResult.Data ?? new List<Employee>());
        }

        [HttpGet]
        public async Task<IActionResult> Create()
        {
            var rolesResult = await _staffService.GetRolesAsync();
            ViewBag.Roles = rolesResult.Data ?? new List<(int Id, string Name)>();
            return View(new Employee());
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Employee model)
        {
            if (!ModelState.IsValid)
            {
                var rolesResult = await _staffService.GetRolesAsync();
                ViewBag.Roles = rolesResult.Data ?? new List<(int Id, string Name)>();
                return View(model);
            }

            var result = await _staffService.CreateStaffAsync(model, GetOutletId());
            if (result.Success)
            {
                TempData["Success"] = result.Message;
                return RedirectToAction(nameof(Index));
            }

            TempData["Error"] = result.Message;
            var roles = await _staffService.GetRolesAsync();
            ViewBag.Roles = roles.Data ?? new List<(int Id, string Name)>();
            return View(model);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit([FromBody] Employee model)
        {
            var result = await _staffService.UpdateStaffAsync(model, GetOutletId());
            return Json(new { success = result.Success, message = result.Message });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleStatus(int empId)
        {
            var result = await _staffService.ToggleStatusAsync(empId, GetOutletId());
            if (result.Success)
                TempData["Success"] = result.Message;
            else
                TempData["Error"] = result.Message;

            return RedirectToAction(nameof(Index));
        }

        private int GetOutletId() => SharvayaPetPooja.Helpers.OutletContextHelper.GetActiveOutletId(HttpContext);
    }
}
