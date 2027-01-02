using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Helpers
{
    /// <summary>
    /// Plug-In / Plug-Out module guard. Blocks controller or action access if the active
    /// company has plugged out the specified module.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
    public sealed class RequireModuleAttribute : Attribute, IAsyncActionFilter
    {
        public string ModuleCode { get; }

        public RequireModuleAttribute(string moduleCode)
        {
            ModuleCode = moduleCode;
        }

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var http = context.HttpContext;
            if (http.User?.Identity?.IsAuthenticated != true)
            {
                await next();
                return;
            }

            var moduleService = http.RequestServices.GetService<IModuleService>();
            if (moduleService == null)
            {
                await next();
                return;
            }

            int companyId = OutletContextHelper.GetActiveCompanyId(http);
            bool enabled = await moduleService.IsModuleEnabledAsync(companyId, ModuleCode);
            if (enabled)
            {
                await next();
                return;
            }

            bool isAjax = string.Equals(http.Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase)
                || http.Request.Headers["Accept"].ToString().Contains("application/json", StringComparison.OrdinalIgnoreCase);

            if (isAjax)
            {
                context.Result = new JsonResult(new
                {
                    success = false,
                    message = "This module is currently plugged out for your company plan."
                })
                { StatusCode = 403 };
                return;
            }

            if (context.Controller is Controller mvc)
            {
                mvc.TempData["Error"] = "This module is not enabled for your current plan. Contact your administrator to plug it in.";
            }
            context.Result = new RedirectToActionResult("Index", "Dashboard", null);
        }
    }
}
