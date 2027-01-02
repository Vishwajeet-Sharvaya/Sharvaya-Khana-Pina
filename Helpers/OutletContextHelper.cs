using System;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;

namespace SharvayaPetPooja.Helpers
{
    /// <summary>
    /// Resolves the active Location (OutletId), Company (CompanyId), and Financial Year (FinYear)
    /// from the authenticated user's claims and session state.
    /// </summary>
    public static class OutletContextHelper
    {
        public const string SessionKey = "ActiveOutletId";
        public const string CompanySessionKey = "ActiveCompanyId";
        public const string FinYearSessionKey = "ActiveFinYear";

        public static bool IsSuperAdmin(ClaimsPrincipal? user)
            => user?.IsInRole("SuperAdmin") == true;

        public static bool IsBranchAdminOrAbove(ClaimsPrincipal? user)
            => user != null && (user.IsInRole("SuperAdmin") || user.IsInRole("Admin") || user.IsInRole("Manager"));

        public static int GetActiveOutletId(HttpContext? httpContext)
        {
            if (httpContext == null) return 1;
            var user = httpContext.User;
            int claimOutletId = int.TryParse(user.FindFirst("OutletId")?.Value, out var cid) ? cid : 1;

            if (IsSuperAdmin(user) || user.IsInRole("Admin"))
            {
                var sessionVal = httpContext.Session.GetInt32(SessionKey);
                if (sessionVal.HasValue && sessionVal.Value > 0)
                    return sessionVal.Value;
            }

            return claimOutletId;
        }

        public static int GetActiveCompanyId(HttpContext? httpContext)
        {
            if (httpContext == null) return 1;
            var sessionVal = httpContext.Session.GetInt32(CompanySessionKey);
            if (sessionVal.HasValue && sessionVal.Value > 0)
                return sessionVal.Value;

            return int.TryParse(httpContext.User.FindFirst("CompanyId")?.Value, out var cid) && cid > 0
                ? cid
                : 1;
        }

        public static string GetActiveFinYear(HttpContext? httpContext)
        {
            var sessionFy = httpContext?.Session.GetString(FinYearSessionKey);
            if (!string.IsNullOrWhiteSpace(sessionFy))
                return sessionFy.Trim();

            var claimFy = httpContext?.User.FindFirst("FinYear")?.Value;
            if (!string.IsNullOrWhiteSpace(claimFy))
                return claimFy.Trim();

            return FinYearHelper.GetFinYear(DateTime.Today);
        }

        public static TenantContext GetTenantContext(HttpContext? httpContext)
            => new(GetActiveCompanyId(httpContext), GetActiveOutletId(httpContext), GetActiveFinYear(httpContext));
    }
}
