using System.Collections.Generic;
using System.Threading.Tasks;

namespace SharvayaPetPooja.Services.Interfaces
{
    public class BranchesDataResult
    {
        public List<(int OutletId, string OutletName, string? Address, string? Phone, string? GSTNumber, bool IsActive)> Outlets { get; set; } = new();
        public List<(int UserId, string FullName, string Email, int OutletId, string OutletName, string RoleName, bool IsActive)> Users { get; set; } = new();
        public List<(int RoleId, string RoleName)> Roles { get; set; } = new();
    }

    public interface IAdminService
    {
        Task<BranchesDataResult> GetBranchesDataAsync(bool isSuperAdmin, int currentOutletId, int companyId = 1);
        Task<int> CreateOutletAsync(string outletName, string? address, string? phone, string? email, string? gstNumber, int companyId = 1);
        Task UpdateOutletAsync(int outletId, string outletName, string? address, string? phone, string? email, string? gstNumber, bool? isActive = null);
        Task<(bool Success, string Message)> CreateBranchUserAsync(int targetOutletId, int roleId, string fullName, string email, string passwordHash, bool isSuperAdmin);
        Task<(bool Success, string Message)> UpdateBranchUserAsync(int userId, string fullName, string email, int roleId, int? targetOutletId, int currentOutletId, string? newPasswordHash, bool isSuperAdmin);
        Task ToggleUserStatusAsync(int userId, int currentOutletId, bool isSuperAdmin);
        Task<List<(int OutletId, string OutletName)>> GetActiveOutletsAsync();
    }
}
