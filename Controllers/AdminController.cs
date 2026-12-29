using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SharvayaPetPooja.Helpers;
using SharvayaPetPooja.Models.DTOs;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Controllers
{
    [Authorize(Roles = "SuperAdmin,Admin")]
    public class AdminController : Controller
    {
        private readonly IAdminService _adminService;
        private readonly INotificationService _notificationService;

        public AdminController(IAdminService adminService, INotificationService notificationService)
        {
            _adminService = adminService;
            _notificationService = notificationService;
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
            int currentOutletId = GetOutletId();
            var data = await _adminService.GetBranchesDataAsync(isSuperAdmin, currentOutletId);

            ViewBag.IsSuperAdmin = isSuperAdmin;
            ViewBag.CurrentOutletId = currentOutletId;
            ViewBag.Outlets = data.Outlets;
            ViewBag.Users = data.Users;
            ViewBag.Roles = data.Roles;
            return View();
        }

        [HttpPost, ValidateAntiForgeryToken]
        [Authorize(Roles = "SuperAdmin")]
        public async Task<IActionResult> CreateOutlet(string outletName, string? address, string? phone, string? email, string? gstNumber)
        {
            if (string.IsNullOrWhiteSpace(outletName))
            {
                TempData["Error"] = "Branch / Outlet Name is required.";
                return RedirectToAction(nameof(Branches));
            }

            try
            {
                int newOutletId = await _adminService.CreateOutletAsync(outletName, address, phone, email, gstNumber);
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
            int targetOutletId = isSuperAdmin && outletId.HasValue && outletId.Value > 0 ? outletId.Value : GetOutletId();

            var res = await _adminService.CreateBranchUserAsync(targetOutletId, roleId, fullName, email, PasswordHelper.Hash(password), isSuperAdmin);
            TempData[res.Success ? "Success" : "Error"] = res.Message;
            return RedirectToAction(nameof(Branches));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateOutletById(int outletId, string outletName, string? address, string? phone, string? email, string? gstNumber, bool isActive = true)
        {
            bool isSuperAdmin = OutletContextHelper.IsSuperAdmin(User);
            int targetOutletId = isSuperAdmin && outletId > 0 ? outletId : GetOutletId();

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
            int currentOutletId = GetOutletId();
            string? pwdHash = string.IsNullOrWhiteSpace(newPassword) ? null : PasswordHelper.Hash(newPassword);

            var res = await _adminService.UpdateBranchUserAsync(userId, fullName, email, roleId, outletId, currentOutletId, pwdHash, isSuperAdmin);
            TempData[res.Success ? "Success" : "Error"] = res.Message;
            return RedirectToAction(nameof(Branches));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleUserStatus(int userId)
        {
            bool isSuperAdmin = OutletContextHelper.IsSuperAdmin(User);
            await _adminService.ToggleUserStatusAsync(userId, GetOutletId(), isSuperAdmin);
            TempData["Success"] = "User status updated.";
            return RedirectToAction(nameof(Branches));
        }

        [HttpPost, ValidateAntiForgeryToken]
        [Authorize(Roles = "SuperAdmin")]
        public IActionResult SwitchOutlet(int outletId, string? returnUrl = null)
        {
            if (outletId > 0)
            {
                HttpContext.Session.SetInt32(OutletContextHelper.SessionKey, outletId);
            }
            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
                return Redirect(returnUrl);
            return RedirectToAction("Index", "Dashboard");
        }

        [HttpGet]
        [Authorize(Roles = "SuperAdmin")]
        public async Task<IActionResult> GetOutletsJson()
        {
            var rows = await _adminService.GetActiveOutletsAsync();
            var outlets = rows.Select(o => new { outletId = o.OutletId, outletName = o.OutletName });
            return Json(new { activeOutletId = GetOutletId(), outlets });
        }

        private int GetOutletId() => OutletContextHelper.GetActiveOutletId(HttpContext);
    }
}
