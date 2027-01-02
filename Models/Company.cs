using System;
using System.Collections.Generic;

namespace SharvayaPetPooja.Models
{
    public static class ModuleCodes
    {
        public const string CorePos = "CORE_POS";
        public const string QrMenu = "QR_MENU";
        public const string Kds = "KDS";
        public const string OnlineOrders = "ONLINE_ORDERS";
        public const string Inventory = "INVENTORY";
        public const string CrmLoyalty = "CRM_LOYALTY";
        public const string Staff = "STAFF";
        public const string Reports = "REPORTS";
        public const string AiSuite = "AI_SUITE";
        public const string MultiBranch = "MULTI_BRANCH";

        public static readonly List<ModuleDefinition> Catalog = new()
        {
            new(CorePos,      "Core POS & Billing",      "Dashboard, POS Billing, Running KOT, Orders, Tables & Menu Master", "bi-calculator-fill", true),
            new(QrMenu,       "QR Table Menu",           "Table-wise encrypted QR codes & guest self-ordering",               "bi-qr-code-scan",    false),
            new(Kds,          "Kitchen Display (KDS)",   "Live kitchen ticket queue & dish preparation tracking",             "bi-display",         false),
            new(OnlineOrders, "Online Delivery Orders",  "Incoming Swiggy / Zomato / direct online order board",              "bi-bag-check-fill",  false),
            new(Inventory,    "Inventory & Purchases",   "Product Master, Vendor Master, Stock Posting & Purchase Bills",     "bi-boxes",           false),
            new(CrmLoyalty,   "CRM, Loyalty & Reviews",  "Customer Master, loyalty points wallet & live guest reviews",       "bi-people-fill",     false),
            new(Staff,        "Staff Directory",         "Employee profiles, roles, salaries & active status",                "bi-person-badge",    false),
            new(Reports,      "Sales Reports",           "Daily/monthly revenue, tax, payment & dish analytics",              "bi-graph-up-arrow",  false),
            new(AiSuite,      "AI Analytics & Chatbot",  "AI demand insights & 4-language POS assistant chatbot",             "bi-lightbulb-fill",  false),
            new(MultiBranch,  "Branches & Users",        "Multi-outlet branch switcher & branch user management",             "bi-diagram-3-fill",  false)
        };

        public static HashSet<string> GetPlanDefaultModules(string? planName)
        {
            return (planName ?? "Enterprise").Trim().ToLowerInvariant() switch
            {
                "basic" => new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    CorePos, Reports
                },
                "pro" => new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    CorePos, QrMenu, Kds, Inventory, CrmLoyalty, Staff, Reports, MultiBranch
                },
                _ => new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    CorePos, QrMenu, Kds, OnlineOrders, Inventory, CrmLoyalty, Staff, Reports, AiSuite, MultiBranch
                }
            };
        }

        /// <summary>
        /// Maximum branches allowed per subscription plan. Returns null for Unlimited (Enterprise).
        /// </summary>
        public static int? GetPlanMaxBranches(string? planName)
        {
            return (planName ?? "Enterprise").Trim().ToLowerInvariant() switch
            {
                "basic" => 1,
                "pro" => 5,
                _ => null // Enterprise = Unlimited
            };
        }
    }

    public sealed record ModuleDefinition(
        string Code,
        string Name,
        string Description,
        string Icon,
        bool IsCore);

    public class CompanyInfo
    {
        public int CompanyId { get; set; }
        public string CompanyName { get; set; } = "Sharvaya Khana Pina";
        public string? Tagline { get; set; } = "Enjoy Every Bite";
        public string? GSTNumber { get; set; }
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public string PlanName { get; set; } = "Enterprise";
        public int? MaxBranches => ModuleCodes.GetPlanMaxBranches(PlanName);
        public DateTime? ExpiryDate { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public int OutletCount { get; set; }
        public int UserCount { get; set; }
        public HashSet<string> EnabledModules { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    public class CreateCompanyRequest
    {
        public string CompanyName { get; set; } = "";
        public string? Tagline { get; set; }
        public string? GSTNumber { get; set; }
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public string PlanName { get; set; } = "Pro";
        public DateTime? ExpiryDate { get; set; }
        public string FirstOutletName { get; set; } = "";
        public string? OutletAddress { get; set; }
        public string AdminFullName { get; set; } = "";
        public string AdminEmail { get; set; } = "";
        public string AdminPassword { get; set; } = "";
    }

    public class UpdateCompanyRequest
    {
        public int CompanyId { get; set; }
        public string CompanyName { get; set; } = "";
        public string? Tagline { get; set; }
        public string? GSTNumber { get; set; }
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public string PlanName { get; set; } = "Enterprise";
        public int? MaxBranches => ModuleCodes.GetPlanMaxBranches(PlanName);
        public DateTime? ExpiryDate { get; set; }
        public bool IsActive { get; set; } = true;
        public bool ApplyPlanModules { get; set; } = false;
    }

    public class ToggleModuleRequest
    {
        public int CompanyId { get; set; }
        public string ModuleCode { get; set; } = "";
        public bool IsEnabled { get; set; }
    }

    public class CompanyDashboardViewModel
    {
        public int? SelectedCompanyId { get; set; }
        public string? SelectedCompanyName { get; set; }
        public int? SelectedOutletId { get; set; }
        public string? SelectedOutletName { get; set; }
        public string SelectedRange { get; set; } = "all";
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
        public List<(string Code, string Label, DateTime Start, DateTime End)> FinYearOptions { get; set; } = new();
        public string SelectedRangeLabel
        {
            get
            {
                if (SelectedRange == "custom" && (FromDate.HasValue || ToDate.HasValue))
                {
                    var f = FromDate?.ToString("dd MMM yyyy") ?? "Start";
                    var t = ToDate?.ToString("dd MMM yyyy") ?? "Today";
                    return $"{f} – {t}";
                }
                if (SelectedRange.StartsWith("fy_") && SelectedRange.Length == 7 && int.TryParse(SelectedRange.Substring(3), out int fyYr))
                {
                    return $"FY {fyYr}-{(fyYr + 1) % 100:D2}";
                }
                return SelectedRange switch
                {
                    "today" => "Today",
                    "7d" => "Last 7 Days",
                    "month" => "This Month",
                    "30d" => "Last 30 Days",
                    _ => "All Time"
                };
            }
        }
        public List<(int CompanyId, string CompanyName)> CompanyOptions { get; set; } = new();
        public List<(int OutletId, string OutletName, int CompanyId, string CompanyName)> OutletOptions { get; set; } = new();
        public int TotalCompanies { get; set; }
        public int ActiveCompanies { get; set; }
        public int SuspendedCompanies { get; set; }
        public int ExpiringSoonCount { get; set; }
        public int ExpiredCount { get; set; }
        public int TotalOutlets { get; set; }
        public int TotalUsers { get; set; }
        public int TotalOrders { get; set; }
        public int TodayOrders { get; set; }
        public int OpenKots { get; set; }
        public decimal TotalRevenue { get; set; }
        public decimal TodayRevenue { get; set; }
        public int TotalCustomers { get; set; }
        public List<CompanyDashboardRow> Companies { get; set; } = new();
        public List<(string PlanName, int Count)> PlanDistribution { get; set; } = new();
    }

    public class CompanyDashboardRow
    {
        public int CompanyId { get; set; }
        public string CompanyName { get; set; } = "";
        public string? Tagline { get; set; }
        public string PlanName { get; set; } = "Enterprise";
        public int? MaxBranches => ModuleCodes.GetPlanMaxBranches(PlanName);
        public DateTime? ExpiryDate { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? GSTNumber { get; set; }
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public int OutletCount { get; set; }
        public int ActiveOutletCount { get; set; }
        public int UserCount { get; set; }
        public int EnabledModuleCount { get; set; }
        public int TotalOrders { get; set; }
        public int TodayOrders { get; set; }
        public int OpenOrders { get; set; }
        public decimal TotalRevenue { get; set; }
        public decimal TodayRevenue { get; set; }
        public int CustomerCount { get; set; }
    }
}
