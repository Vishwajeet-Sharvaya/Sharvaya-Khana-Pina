using System.Collections.Generic;
using System.Threading.Tasks;
using SharvayaPetPooja.Common;
using SharvayaPetPooja.Models;
using SharvayaPetPooja.Models.DTOs;

namespace SharvayaPetPooja.Services.Interfaces
{
    public interface ITableService
    {
        Task<ServiceResponse<List<(string AreaName, List<RestaurantTable> Tables)>>> GetTablesGroupedAsync(int outletId);
        Task<List<(int AreaId, string AreaName)>> GetFloorAreasAsync(int outletId);
        Task<ServiceResponse<bool>> SaveTableAsync(int outletId, int tableId, string tableNumber, int capacity, int? areaId, string? newAreaName);
        Task<ServiceResponse<bool>> DeleteTableAsync(int outletId, int tableId);
        Task<ServiceResponse<bool>> UpdateStatusAsync(int outletId, int tableId, string status);
        Task<ServiceResponse<int>> ReserveWithBillAsync(int outletId, int userId, ReserveTableRequest request);
    }
}
