using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Caching.Memory;
using SharvayaPetPooja.Helpers;
using SharvayaPetPooja.Models.ViewModels;
using SharvayaPetPooja.Services.Interfaces;
using System.Security.Claims;
using System.Security.Cryptography;

namespace SharvayaPetPooja.Controllers
{
    public class AccountController : Controller
    {
        private readonly DatabaseHelper _db;
        private readonly INotificationService _notificationService;
        private readonly IMemoryCache _cache;
        private readonly ILogger<AccountController> _logger;

        public AccountController(
            DatabaseHelper db,
            INotificationService notificationService,
            IMemoryCache cache,
            ILogger<AccountController> logger)
        {
            _db = db;
            _notificationService = notificationService;
            _cache = cache;
            _logger = logger;
        }

        private sealed class PasswordOtpRecord
        {
            public int UserId { get; set; }
            public int OutletId { get; set; }
            public string Email { get; set; } = "";
            public string OtpHash { get; set; } = "";
            public DateTime ExpiresUtc { get; set; }
            public DateTime SentUtc { get; set; }
            public int FailedAttempts { get; set; }
        }

        public sealed class SendOtpRequest
        {
            public string Email { get; set; } = "";
        }

        public sealed class ResetPasswordOtpRequest
        {
            public string Email { get; set; } = "";
            public string Otp { get; set; } = "";
            public string NewPassword { get; set; } = "";
            public string ConfirmPassword { get; set; } = "";
        }

        private static bool HasColumn(System.Data.IDataRecord r, string name)
        {
            for (int i = 0; i < r.FieldCount; i++)
                if (string.Equals(r.GetName(i), name, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> Login(string? returnUrl = null)
        {
            // Always show a fresh login prompt when opening the login URL or root app URL
            if (User.Identity?.IsAuthenticated == true)
            {
                await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                HttpContext.Session.Clear();
                // Clear current request principal so @Html.AntiForgeryToken() issues an anonymous token
                // matching the post-signout POST request (prevents HTTP 400 on first login)
                HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity());
            }

            return View(new LoginViewModel { ReturnUrl = returnUrl, RememberMe = false });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            try
            {
                var identifier = model.Email.Trim();
                var hash = PasswordHelper.Hash(model.Password);

                var user = await _db.QuerySpFirstOrDefaultAsync("dbo.sp_Auth_ValidateLogin", r => new
                {
                    UserId = r["UserId"].ToString()!,
                    FullName = r["FullName"].ToString()!,
                    Email = r["Email"].ToString()!,
                    RoleName = r["RoleName"].ToString()!,
                    OutletId = r["OutletId"].ToString()!,
                    CompanyId = HasColumn(r, "CompanyId") && r["CompanyId"] != DBNull.Value ? r["CompanyId"].ToString()! : "1",
                    CompanyName = HasColumn(r, "CompanyName") && r["CompanyName"] != DBNull.Value ? r["CompanyName"].ToString()! : "Sharvaya Khana Pina",
                    CompanyIsActive = !HasColumn(r, "CompanyIsActive") || r["CompanyIsActive"] == DBNull.Value || Convert.ToBoolean(r["CompanyIsActive"]),
                    CompanyExpiryDate = HasColumn(r, "CompanyExpiryDate") && r["CompanyExpiryDate"] != DBNull.Value ? (DateTime?)Convert.ToDateTime(r["CompanyExpiryDate"]) : null
                }, new { Identifier = identifier, PasswordHash = hash });

                if (user != null)
                {
                    if (!string.Equals(user.RoleName, "SuperAdmin", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!user.CompanyIsActive)
                        {
                            model.ErrorMessage = "This company account is currently suspended. Please contact Sharvaya support.";
                            return View(model);
                        }
                        if (user.CompanyExpiryDate.HasValue && user.CompanyExpiryDate.Value.Date < DateTime.Today)
                        {
                            model.ErrorMessage = $"Your subscription expired on {user.CompanyExpiryDate.Value:dd MMM yyyy}. Please renew to continue.";
                            return View(model);
                        }
                    }

                    var claims = new List<Claim>
                    {
                        new(ClaimTypes.NameIdentifier, user.UserId),
                        new(ClaimTypes.Name, user.FullName),
                        new(ClaimTypes.Email, user.Email),
                        new(ClaimTypes.Role, user.RoleName),
                        new("OutletId", user.OutletId),
                        new("CompanyId", user.CompanyId),
                        new("CompanyName", user.CompanyName)
                    };

                    var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
                    await HttpContext.SignInAsync(
                        CookieAuthenticationDefaults.AuthenticationScheme,
                        new ClaimsPrincipal(identity),
                        new AuthenticationProperties
                        {
                            IsPersistent = model.RememberMe,
                            ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8)
                        });

                    _logger.LogInformation("User {Email} logged in successfully", user.Email);

                    var returnUrl = model.ReturnUrl;
                    if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                        return Redirect(returnUrl);

                    // Redirect based on role (SuperAdmin lands on Multi-Company Dashboard; clients land directly in their own company)
                    var role = user.RoleName;
                    if (role == "SuperAdmin") return RedirectToAction("CompanyDashboard", "Admin");
                    if (role == "Chef") return RedirectToAction("Index", "Kitchen");
                    if (role == "Cashier") return RedirectToAction("Index", "Billing");

                    return RedirectToAction("Index", "Dashboard");
                }

                model.ErrorMessage = "Invalid credentials. Please verify your Email/Username and Password.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Login failure for {Email}", model.Email);
                model.ErrorMessage = "Login error: " + ex.Message;
            }

            return View(model);
        }

        [HttpGet, HttpPost]
        public async Task<IActionResult> Logout()
        {
            var user = User.Identity?.Name ?? "User";
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            HttpContext.Session.Clear();
            _logger.LogInformation("User {User} logged out", user);

            TempData["Success"] = "You have been successfully logged out.";
            return RedirectToAction("Login", "Account");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SendResetOtp([FromBody] SendOtpRequest req)
        {
            var email = (req?.Email ?? "").Trim();
            if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
                return Json(new { success = false, message = "Please enter a valid registered email address." });

            string cacheKey = $"pwd_otp_{email.ToLowerInvariant()}";
            if (_cache.TryGetValue<PasswordOtpRecord>(cacheKey, out var existing) && existing != null)
            {
                var elapsed = (DateTime.UtcNow - existing.SentUtc).TotalSeconds;
                if (elapsed < 30)
                {
                    int wait = (int)Math.Ceiling(30 - elapsed);
                    return Json(new { success = false, message = $"Please wait {wait} seconds before requesting another OTP." });
                }
            }

            try
            {
                int userId = 0, outletId = 1;
                string fullName = "User", dbEmail = email;

                using (var conn = _db.GetConnection())
                {
                    await conn.OpenAsync();
                    using var cmd = new SqlCommand(
                        @"SELECT TOP 1 UserId, OutletId, FullName, Email
                          FROM dbo.MST_User
                          WHERE LOWER(Email) = LOWER(@Email) AND IsActive = 1", conn);
                    cmd.Parameters.AddWithValue("@Email", email);
                    using var r = await cmd.ExecuteReaderAsync();
                    if (await r.ReadAsync())
                    {
                        userId = Convert.ToInt32(r["UserId"]);
                        outletId = r["OutletId"] != DBNull.Value ? Convert.ToInt32(r["OutletId"]) : 1;
                        fullName = r["FullName"]?.ToString() ?? "User";
                        dbEmail = r["Email"]?.ToString() ?? email;
                    }
                }

                if (userId == 0)
                    return Json(new { success = false, message = "No active account found with that email address." });

                string otp = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
                var record = new PasswordOtpRecord
                {
                    UserId = userId,
                    OutletId = outletId,
                    Email = dbEmail,
                    OtpHash = PasswordHelper.Hash(otp),
                    ExpiresUtc = DateTime.UtcNow.AddMinutes(10),
                    SentUtc = DateTime.UtcNow,
                    FailedAttempts = 0
                };

                string htmlBody = $@"
<div style=""font-family:'Segoe UI',Arial,sans-serif;max-width:520px;margin:0 auto;background:#ffffff;border:1px solid #e2e8f0;border-radius:14px;overflow:hidden;"">
  <div style=""background:#0369A1;color:#ffffff;padding:22px 24px;text-align:center;"">
    <h2 style=""margin:0;font-size:22px;font-weight:700;"">Sharvaya Khana Pina</h2>
    <div style=""font-size:13px;opacity:0.9;margin-top:4px;"">Password Reset Verification</div>
  </div>
  <div style=""padding:26px 24px;color:#1e293b;"">
    <p style=""margin:0 0 12px;font-size:15px;"">Hello <strong>{System.Net.WebUtility.HtmlEncode(fullName)}</strong>,</p>
    <p style=""margin:0 0 18px;font-size:14px;color:#475569;line-height:1.5;"">Use the 6-digit One-Time Password (OTP) below to reset your Sharvaya Khana Pina POS account password. This code expires in <strong>10 minutes</strong>.</p>
    <div style=""background:#f1f5f9;border:1px dashed #0369A1;border-radius:12px;padding:18px;text-align:center;margin:18px 0;"">
      <div style=""font-size:32px;font-weight:800;letter-spacing:8px;color:#0369A1;"">{otp}</div>
    </div>
    <p style=""margin:16px 0 0;font-size:12px;color:#64748b;"">If you did not request a password reset, you can safely ignore this email.</p>
  </div>
</div>";

                // Try user's outlet SMTP first; fall back to Outlet #1 SMTP if user's branch has no real SMTP configured (e.g. Simulated/Failed)
                var sendRes = await _notificationService.SendEmailAsync(dbEmail, "Password Reset OTP — Sharvaya Khana Pina", htmlBody, outletId, "PasswordReset", userId);
                bool wasRealSent = sendRes.Success && string.Equals(sendRes.Data?.Status, "Sent", StringComparison.OrdinalIgnoreCase);

                if (!wasRealSent && outletId != 1)
                {
                    sendRes = await _notificationService.SendEmailAsync(dbEmail, "Password Reset OTP — Sharvaya Khana Pina", htmlBody, 1, "PasswordReset", userId);
                    wasRealSent = sendRes.Success && string.Equals(sendRes.Data?.Status, "Sent", StringComparison.OrdinalIgnoreCase);
                }

                if (!wasRealSent)
                {
                    _logger.LogWarning("Password reset OTP email not delivered for {Email}: Status={Status}, Msg={Msg}", dbEmail, sendRes.Data?.Status, sendRes.Message);
                    return Json(new { success = false, message = "Could not deliver OTP email. Please verify SMTP Email settings in Outlet Settings." });
                }

                _cache.Set(cacheKey, record, TimeSpan.FromMinutes(10));
                return Json(new { success = true, message = $"A 6-digit OTP has been sent to {dbEmail}. Please check your inbox (and spam folder)." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SendResetOtp error for {Email}", email);
                return Json(new { success = false, message = "Unable to process OTP request right now." });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPasswordWithOtp([FromBody] ResetPasswordOtpRequest req)
        {
            var email = (req?.Email ?? "").Trim();
            var otp = (req?.Otp ?? "").Trim();
            var newPwd = req?.NewPassword ?? "";
            var confirmPwd = req?.ConfirmPassword ?? "";

            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(otp))
                return Json(new { success = false, message = "Email and 6-digit OTP are required." });

            if (newPwd.Length < 6)
                return Json(new { success = false, message = "New password must be at least 6 characters." });

            if (!string.Equals(newPwd, confirmPwd, StringComparison.Ordinal))
                return Json(new { success = false, message = "New password and confirm password do not match." });

            string cacheKey = $"pwd_otp_{email.ToLowerInvariant()}";
            if (!_cache.TryGetValue<PasswordOtpRecord>(cacheKey, out var record) || record == null || DateTime.UtcNow > record.ExpiresUtc)
            {
                _cache.Remove(cacheKey);
                return Json(new { success = false, message = "OTP has expired or was not requested. Please request a new OTP." });
            }

            if (!PasswordHelper.Verify(otp, record.OtpHash))
            {
                record.FailedAttempts++;
                if (record.FailedAttempts >= 5)
                {
                    _cache.Remove(cacheKey);
                    return Json(new { success = false, message = "Too many invalid OTP attempts. Please request a new OTP." });
                }
                _cache.Set(cacheKey, record, record.ExpiresUtc - DateTime.UtcNow);
                return Json(new { success = false, message = $"Invalid OTP. {5 - record.FailedAttempts} attempt(s) remaining." });
            }

            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();
                using var cmd = new SqlCommand(
                    "UPDATE dbo.MST_User SET PasswordHash = @Hash WHERE UserId = @Id AND IsActive = 1", conn);
                cmd.Parameters.AddWithValue("@Hash", PasswordHelper.Hash(newPwd));
                cmd.Parameters.AddWithValue("@Id", record.UserId);
                int affected = await cmd.ExecuteNonQueryAsync();

                if (affected == 0)
                    return Json(new { success = false, message = "Account not found or inactive." });

                _cache.Remove(cacheKey);
                _logger.LogInformation("Password reset via Email OTP succeeded for {Email}", record.Email);
                return Json(new { success = true, email = record.Email, message = "Password reset successfully! Please sign in with your new password." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "ResetPasswordWithOtp error for {Email}", email);
                return Json(new { success = false, message = "Failed to update password: " + ex.Message });
            }
        }
    }
}
