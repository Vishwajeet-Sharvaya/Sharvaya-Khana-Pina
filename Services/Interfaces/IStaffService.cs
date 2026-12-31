using SharvayaPetPooja.Common;
using SharvayaPetPooja.Models;

namespace SharvayaPetPooja.Services.Interfaces
{
    public interface IStaffService
    {
        Task<ServiceResponse<List<Employee>>> GetStaffListAsync(int outletId, string? search = null, int? roleId = null, bool? activeOnly = null);
        Task<ServiceResponse<List<(int Id, string Name)>>> GetRolesAsync();
        Task<ServiceResponse> CreateStaffAsync(Employee model, int outletId);
        Task<ServiceResponse> UpdateStaffAsync(Employee model, int outletId);
        Task<ServiceResponse> ToggleStatusAsync(int empId, int outletId);
    }
}
