using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SharvayaPetPooja.Controllers.Api
{
    [ApiController]
    [Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme + "," + JwtBearerDefaults.AuthenticationScheme)]
    public abstract class ApiBaseController : ControllerBase
    {
        protected int GetOutletId() => int.TryParse(User.FindFirst("OutletId")?.Value, out var id) ? id : 1;
        protected int GetUserId() => int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var u) ? u : 1;
        protected string GetUserName() => User.Identity?.Name ?? "API User";
    }
}
