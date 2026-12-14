using System.Collections.Generic;
using System.Threading.Tasks;
using SharvayaPetPooja.Common;
using SharvayaPetPooja.Models;

namespace SharvayaPetPooja.Services.Interfaces
{
    public interface IMenuService
    {
        Task<ServiceResponse<List<MenuItem>>> GetMenuItemsAsync(int outletId, int? categoryId, string? search, string? type);
        Task<ServiceResponse<List<(int Id, string Name)>>> GetCategoriesAsync(int outletId);
        Task<ServiceResponse<int>> CreateMenuItemAsync(int outletId, MenuItem item);
        Task<ServiceResponse<bool>> UpdateMenuItemAsync(int outletId, MenuItem item);
        Task<ServiceResponse<MenuItem>> GetMenuItemByIdAsync(int outletId, int itemId);
        Task<ServiceResponse<bool>> ToggleAvailabilityAsync(int itemId);
    }
}
