using System.Collections.Generic;
using System.Threading.Tasks;
using SharvayaPetPooja.Common;
using SharvayaPetPooja.Models;

namespace SharvayaPetPooja.Services.Interfaces
{
    public interface IModuleService
    {
        Task<HashSet<string>> GetEnabledModulesAsync(int companyId);
        Task<bool> IsModuleEnabledAsync(int companyId, string moduleCode);
        Task<CompanyInfo> GetCompanyInfoAsync(int companyId);
        Task<int> GetCompanyIdForOutletAsync(int outletId);
        Task<List<CompanyInfo>> GetAllCompaniesAsync();
        Task<ServiceResponse<int>> CreateCompanyAsync(CreateCompanyRequest request);
        Task<ServiceResponse<bool>> UpdateCompanyAsync(UpdateCompanyRequest request);
        Task<ServiceResponse<bool>> SetCompanyModuleAsync(int companyId, string moduleCode, bool isEnabled);
        Task<ServiceResponse<bool>> ApplyPlanPresetAsync(int companyId, string planName);
        Task<CompanyDashboardViewModel> GetCompanyDashboardAsync(int? companyId = null, int? outletId = null, string? range = null, DateTime? fromDate = null, DateTime? toDate = null);
        Task<object> GetCompanyDashboardDrilldownAsync(string metric, int? companyId = null, int? outletId = null, string? range = null, DateTime? fromDate = null, DateTime? toDate = null);
        Task<List<object>> SearchCompanyOutletsAsync(int companyId, string? query = null);
    }
}
