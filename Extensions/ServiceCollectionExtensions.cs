using Microsoft.Extensions.DependencyInjection;
using SharvayaPetPooja.Helpers;
using SharvayaPetPooja.Services.Implementations;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Extensions
{
    /// <summary>
    /// Centralizes application service and infrastructure Dependency Injection registrations.
    /// </summary>
    public static class ServiceCollectionExtensions
    {
        public static IServiceCollection AddApplicationServices(this IServiceCollection services)
        {
            services.AddScoped<DatabaseHelper>();

            services.AddScoped<ITableService, TableService>();
            services.AddScoped<IBillingService, BillingService>();
            services.AddScoped<IKitchenService, KitchenService>();
            services.AddScoped<IReservationService, ReservationService>();
            services.AddScoped<IMenuService, MenuService>();
            services.AddScoped<IStaffService, StaffService>();
            services.AddScoped<INotificationService, NotificationService>();
            services.AddScoped<IPurchaseService, PurchaseService>();
            services.AddScoped<IInventoryService, InventoryService>();
            services.AddScoped<IAIService, AIService>();
            services.AddScoped<IQrMenuService, QrMenuService>();
            services.AddScoped<IDashboardService, DashboardService>();
            services.AddScoped<ICustomerService, CustomerService>();
            services.AddScoped<IReportsService, ReportsService>();
            services.AddScoped<IOnlineOrdersService, OnlineOrdersService>();
            services.AddScoped<IAdminService, AdminService>();
            services.AddScoped<IModuleService, ModuleService>();

            return services;
        }
    }
}
