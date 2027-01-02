using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SharvayaPetPooja.Helpers;
using SharvayaPetPooja.Models;
using SharvayaPetPooja.Models.DTOs;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Controllers
{
    [Authorize(Roles = "SuperAdmin,Admin")]
    public class AdminController : Controller
    {
        private readonly IAdminService _adminService;
        private readonly INotificationService _notificationService;
        private readonly IModuleService _moduleService;

        public AdminController(IAdminService adminService, INotificationService notificationService, IModuleService moduleService)
        {
            _adminService = adminService;
            _notificationService = notificationService;
            _moduleService = moduleService;
        }

        public async Task<IActionResult> Index(string tab = "outlet")
        {
            int outletId = GetOutletId();
            var result = await _notificationService.GetSettingsAsync(outletId);
            ViewBag.ActiveTab = tab;
            return View(result.Data ?? new IntegrationSettingsViewModel { OutletId = outletId });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateOutlet(string outletName, string? address, string? phone, string? email, string? gstNumber)
        {
            int outletId = GetOutletId();
            try
            {
                await _adminService.UpdateOutletAsync(outletId, outletName, address, phone, email, gstNumber);
                TempData["Success"] = "Outlet profile updated successfully!";
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Failed to update outlet: " + ex.Message;
            }
            return RedirectToAction(nameof(Index), new { tab = "outlet" });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveSmsSettings(SmsSettingsDto model)
        {
            int outletId = GetOutletId();
            var res = await _notificationService.SaveSmsSettingsAsync(model, outletId);
            if (res.Success)
                TempData["Success"] = res.Message;
            else
                TempData["Error"] = res.Message;

            return RedirectToAction(nameof(Index), new { tab = "sms" });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveMetaSettings(MetaSettingsDto model)
        {
            int outletId = GetOutletId();
            var res = await _notificationService.SaveMetaSettingsAsync(model, outletId);
            if (res.Success)
                TempData["Success"] = res.Message;
            else
                TempData["Error"] = res.Message;

            return RedirectToAction(nameof(Index), new { tab = "meta" });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveEmailSettings(EmailSettingsDto model)
        {
            int outletId = GetOutletId();
            var res = await _notificationService.SaveEmailSettingsAsync(model, outletId);
            if (res.Success)
                TempData["Success"] = res.Message;
            else
                TempData["Error"] = res.Message;

            return RedirectToAction(nameof(Index), new { tab = "email" });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> SendTestSms(string phone, string message)
        {
            int outletId = GetOutletId();
            if (string.IsNullOrWhiteSpace(phone))
            {
                TempData["Error"] = "Please provide a valid recipient phone number.";
                return RedirectToAction(nameof(Index), new { tab = "sms" });
            }

            var res = await _notificationService.SendSmsAsync(phone, message ?? "Sharvya Khana Pina: This is a test SMS verification from POS.", null, outletId, "Test");
            if (res.Success)
                TempData["Success"] = $"Test SMS {res.Data?.Status.ToLower()} to {phone}!";
            else
                TempData["Error"] = res.Message;

            return RedirectToAction(nameof(Index), new { tab = "sms" });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> SendTestWhatsApp(string phone, string message)
        {
            int outletId = GetOutletId();
            if (string.IsNullOrWhiteSpace(phone))
            {
                TempData["Error"] = "Please provide a valid recipient mobile number.";
                return RedirectToAction(nameof(Index), new { tab = "meta" });
            }

            var text = message ?? "👋 *Sharvya Khana Pina POS*: This is a test Meta WhatsApp notification! Your integration is active.";
            var res = await _notificationService.SendWhatsAppAsync(phone, text, null, null, outletId, "Test");

            if (res.Success)
                TempData["Success"] = $"Test WhatsApp message {res.Data?.Status.ToLower()} to {phone}!";
            else
                TempData["Error"] = res.Message;

            return RedirectToAction(nameof(Index), new { tab = "meta" });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> SendTestEmail(string email, string? subject, string? body)
        {
            int outletId = GetOutletId();
            if (string.IsNullOrWhiteSpace(email))
            {
                TempData["Error"] = "Please provide a valid recipient email address.";
                return RedirectToAction(nameof(Index), new { tab = "email" });
            }

            var html = body ?? $@"
                <div style='font-family:Arial,sans-serif;padding:20px;border:1px solid #e2e8f0;border-radius:8px;'>
                    <h3 style='color:#ff6b00;margin:0 0 10px;'>Sharvya Khana Pina Test Email</h3>
                    <p>Congratulations! Your SMTP Email integration is configured and active.</p>
                    <p style='color:#64748b;font-size:12px;'>Dispatched from Sharvya Khana Pina POS at {DateTime.Now:dd MMM yyyy, hh:mm tt}</p>
                </div>";

            var res = await _notificationService.SendEmailAsync(email, subject ?? "Sharvya Khana Pina: Test Email Notification", html, outletId, "Test");
            if (res.Success)
                TempData["Success"] = $"Test Email {res.Data?.Status.ToLower()} to {email}!";
            else
                TempData["Error"] = res.Message;

            return RedirectToAction(nameof(Index), new { tab = "email" });
        }

        [HttpGet]
        public async Task<IActionResult> GetLogs()
        {
            int outletId = GetOutletId();
            var res = await _notificationService.GetLogsAsync(outletId, 50);
            return Json(res.Data ?? new List<NotificationLogDto>());
        }

        [HttpGet]
        public async Task<IActionResult> Branches()
        {
            bool isSuperAdmin = OutletContextHelper.IsSuperAdmin(User);
            bool canManageBranches = isSuperAdmin || User.IsInRole("Admin");
            int currentOutletId = GetOutletId();
            int companyId = OutletContextHelper.GetActiveCompanyId(HttpContext);
            var data = await _adminService.GetBranchesDataAsync(canManageBranches, currentOutletId, companyId);
            var company = await _moduleService.GetCompanyInfoAsync(companyId);

            ViewBag.IsSuperAdmin = isSuperAdmin;
            ViewBag.CanManageBranches = canManageBranches;
            ViewBag.CurrentOutletId = currentOutletId;
            ViewBag.PlanName = company.PlanName;
            ViewBag.MaxBranches = company.MaxBranches;
            ViewBag.CanAddBranch = !company.MaxBranches.HasValue || data.Outlets.Count < company.MaxBranches.Value;
            ViewBag.Outlets = data.Outlets;
            ViewBag.Users = data.Users;
            ViewBag.Roles = data.Roles;
            return View();
        }

        [HttpPost, ValidateAntiForgeryToken]
        [Authorize(Roles = "SuperAdmin,Admin")]
        public async Task<IActionResult> CreateOutlet(string outletName, string? address, string? phone, string? email, string? gstNumber)
        {
            if (string.IsNullOrWhiteSpace(outletName))
            {
                TempData["Error"] = "Branch / Outlet Name is required.";
                return RedirectToAction(nameof(Branches));
            }

            try
            {
                int companyId = OutletContextHelper.GetActiveCompanyId(HttpContext);
                var company = await _moduleService.GetCompanyInfoAsync(companyId);
                if (company.MaxBranches.HasValue)
                {
                    var existing = await _adminService.GetBranchesDataAsync(true, GetOutletId(), companyId);
                    if (existing.Outlets.Count >= company.MaxBranches.Value)
                    {
                        TempData["Error"] = $"Branch limit reached ({existing.Outlets.Count}/{company.MaxBranches.Value}) on your {company.PlanName} Plan. Upgrade to Pro (up to 5 branches) or Enterprise (Unlimited) to add more branches.";
                        return RedirectToAction(nameof(Branches));
                    }
                }

                int newOutletId = await _adminService.CreateOutletAsync(outletName, address, phone, email, gstNumber, companyId);
                TempData["Success"] = $"New branch '{outletName.Trim()}' (Outlet #{newOutletId}) created with starter tables!";
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"Could not create branch: {ex.Message}";
            }

            return RedirectToAction(nameof(Branches));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateBranchUser(string fullName, string email, string password, int roleId, int? outletId)
        {
            if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            {
                TempData["Error"] = "Full Name, Email, and Password are required.";
                return RedirectToAction(nameof(Branches));
            }

            bool isSuperAdmin = OutletContextHelper.IsSuperAdmin(User);
            bool canManageBranches = isSuperAdmin || User.IsInRole("Admin");
            int targetOutletId = GetOutletId();

            if (canManageBranches && outletId.HasValue && outletId.Value > 0)
            {
                int myCompanyId = OutletContextHelper.GetActiveCompanyId(HttpContext);
                int targetCompanyId = await _moduleService.GetCompanyIdForOutletAsync(outletId.Value);
                if (targetCompanyId == myCompanyId)
                    targetOutletId = outletId.Value;
            }

            var res = await _adminService.CreateBranchUserAsync(targetOutletId, roleId, fullName, email, PasswordHelper.Hash(password), canManageBranches);
            TempData[res.Success ? "Success" : "Error"] = res.Message;
            return RedirectToAction(nameof(Branches));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateOutletById(int outletId, string outletName, string? address, string? phone, string? email, string? gstNumber, bool isActive = true)
        {
            bool canManageBranches = OutletContextHelper.IsSuperAdmin(User) || User.IsInRole("Admin");
            int targetOutletId = GetOutletId();

            if (canManageBranches && outletId > 0)
            {
                int myCompanyId = OutletContextHelper.GetActiveCompanyId(HttpContext);
                int targetCompanyId = await _moduleService.GetCompanyIdForOutletAsync(outletId);
                if (targetCompanyId == myCompanyId)
                    targetOutletId = outletId;
            }

            if (string.IsNullOrWhiteSpace(outletName))
            {
                TempData["Error"] = "Outlet Name is required.";
                return RedirectToAction(nameof(Branches));
            }

            await _adminService.UpdateOutletAsync(targetOutletId, outletName, address, phone, email, gstNumber, isActive);
            TempData["Success"] = $"Outlet #{targetOutletId} updated successfully.";
            return RedirectToAction(nameof(Branches));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateBranchUser(int userId, string fullName, string email, int roleId, int? outletId, string? newPassword)
        {
            if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(email))
            {
                TempData["Error"] = "Full Name and Email are required.";
                return RedirectToAction(nameof(Branches));
            }

            bool isSuperAdmin = OutletContextHelper.IsSuperAdmin(User);
            bool canManageBranches = isSuperAdmin || User.IsInRole("Admin");
            int currentOutletId = GetOutletId();
            int? validatedOutletId = outletId;

            if (canManageBranches && outletId.HasValue && outletId.Value > 0)
            {
                int myCompanyId = OutletContextHelper.GetActiveCompanyId(HttpContext);
                int targetCompanyId = await _moduleService.GetCompanyIdForOutletAsync(outletId.Value);
                if (targetCompanyId != myCompanyId)
                    validatedOutletId = currentOutletId;
            }

            string? pwdHash = string.IsNullOrWhiteSpace(newPassword) ? null : PasswordHelper.Hash(newPassword);

            var res = await _adminService.UpdateBranchUserAsync(userId, fullName, email, roleId, validatedOutletId, currentOutletId, pwdHash, canManageBranches);
            TempData[res.Success ? "Success" : "Error"] = res.Message;
            return RedirectToAction(nameof(Branches));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleUserStatus(int userId)
        {
            bool canManageBranches = OutletContextHelper.IsSuperAdmin(User) || User.IsInRole("Admin");
            await _adminService.ToggleUserStatusAsync(userId, GetOutletId(), canManageBranches);
            TempData["Success"] = "User status updated.";
            return RedirectToAction(nameof(Branches));
        }

        [HttpPost, ValidateAntiForgeryToken]
        [Authorize(Roles = "SuperAdmin,Admin")]
        public async Task<IActionResult> SwitchOutlet(int outletId, string? returnUrl = null)
        {
            bool switched = false;
            if (outletId > 0)
            {
                int myCompanyId = OutletContextHelper.GetActiveCompanyId(HttpContext);
                int targetCompanyId = await _moduleService.GetCompanyIdForOutletAsync(outletId);
                // Strictly allow switching only within the user's own company
                if (targetCompanyId == myCompanyId)
                {
                    HttpContext.Session.SetInt32(OutletContextHelper.SessionKey, outletId);
                    switched = true;
                }
            }
            if (string.Equals(Request.Headers["X-Requested-With"], "SP-AJAX", StringComparison.OrdinalIgnoreCase))
            {
                return Json(new { success = switched, outletId });
            }
            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
                return Redirect(returnUrl);
            return RedirectToAction("Index", "Dashboard");
        }

        // ================= MULTI-COMPANY & PLUG-IN / PLUG-OUT MODULES (SuperAdmin) =================

        [HttpGet]
        [Authorize(Roles = "SuperAdmin")]
        public async Task<IActionResult> CompanyDashboard(int? companyId = null, int? outletId = null, string? range = null, DateTime? fromDate = null, DateTime? toDate = null)
        {
            var vm = await _moduleService.GetCompanyDashboardAsync(companyId, outletId, range, fromDate, toDate);
            return View(vm);
        }

        [HttpGet]
        [Authorize(Roles = "SuperAdmin")]
        public async Task<IActionResult> CompanyDashboardDrilldown(string metric, int? companyId = null, int? outletId = null, string? range = null, DateTime? fromDate = null, DateTime? toDate = null)
        {
            var data = await _moduleService.GetCompanyDashboardDrilldownAsync(metric, companyId, outletId, range, fromDate, toDate);
            return Json(new { success = true, data });
        }

        [HttpGet]
        [Authorize(Roles = "SuperAdmin")]
        public async Task<IActionResult> Companies()
        {
            var companies = await _moduleService.GetAllCompaniesAsync();
            ViewBag.ModuleCatalog = ModuleCodes.Catalog;
            ViewBag.ActiveCompanyId = OutletContextHelper.GetActiveCompanyId(HttpContext);
            return View(companies);
        }

        [HttpPost, ValidateAntiForgeryToken]
        [Authorize(Roles = "SuperAdmin")]
        public async Task<IActionResult> CreateCompany([FromBody] CreateCompanyRequest req)
        {
            var res = await _moduleService.CreateCompanyAsync(req);
            return Json(new { success = res.Success, companyId = res.Data, message = res.Message });
        }

        [HttpPost, ValidateAntiForgeryToken]
        [Authorize(Roles = "SuperAdmin")]
        public async Task<IActionResult> UpdateCompany([FromBody] UpdateCompanyRequest req)
        {
            var res = await _moduleService.UpdateCompanyAsync(req);
            return Json(new { success = res.Success, message = res.Message });
        }

        [HttpPost, ValidateAntiForgeryToken]
        [Authorize(Roles = "SuperAdmin")]
        public async Task<IActionResult> ToggleModule([FromBody] ToggleModuleRequest req)
        {
            if (req == null) return Json(new { success = false, message = "Invalid request." });
            var res = await _moduleService.SetCompanyModuleAsync(req.CompanyId, req.ModuleCode, req.IsEnabled);
            return Json(new { success = res.Success, message = res.Message });
        }

        [HttpPost, ValidateAntiForgeryToken]
        [Authorize(Roles = "SuperAdmin")]
        public async Task<IActionResult> ApplyPlanPreset(int companyId, string planName)
        {
            var res = await _moduleService.ApplyPlanPresetAsync(companyId, planName);
            return Json(new { success = res.Success, message = res.Message });
        }

        [HttpGet]
        [Authorize(Roles = "SuperAdmin,Admin")]
        public async Task<IActionResult> GetOutletsJson(string? q = null)
        {
            int myCompanyId = OutletContextHelper.GetActiveCompanyId(HttpContext);
            var companyInfo = await _moduleService.GetCompanyInfoAsync(myCompanyId);
            var outlets = await _moduleService.SearchCompanyOutletsAsync(myCompanyId, q);
            return Json(new
            {
                activeOutletId = GetOutletId(),
                companyId = myCompanyId,
                companyName = companyInfo.CompanyName,
                planName = companyInfo.PlanName,
                outlets
            });
        }

        private int GetOutletId() => OutletContextHelper.GetActiveOutletId(HttpContext);
    }
}
