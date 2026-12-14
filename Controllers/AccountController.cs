using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using SharvayaPetPooja.Helpers;
using SharvayaPetPooja.Models.ViewModels;
using System.Security.Claims;

namespace SharvayaPetPooja.Controllers
{
    public class AccountController : Controller
    {
        private readonly DatabaseHelper _db;
        private readonly ILogger<AccountController> _logger;

        public AccountController(DatabaseHelper db, ILogger<AccountController> logger)
        {
            _db = db;
            _logger = logger;
        }

        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
                return RedirectToAction("Index", "Dashboard");

            return View(new LoginViewModel { ReturnUrl = returnUrl, RememberMe = true });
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
                    OutletId = r["OutletId"].ToString()!
                }, new { Identifier = identifier, PasswordHash = hash });

                if (user != null)
                {
                    var claims = new List<Claim>
                    {
                        new(ClaimTypes.NameIdentifier, user.UserId),
                        new(ClaimTypes.Name, user.FullName),
                        new(ClaimTypes.Email, user.Email),
                        new(ClaimTypes.Role, user.RoleName),
                        new("OutletId", user.OutletId)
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

                    // Redirect based on role
                    var role = user.RoleName;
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
    }
}
