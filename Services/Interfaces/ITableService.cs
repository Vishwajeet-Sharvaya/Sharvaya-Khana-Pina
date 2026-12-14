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
        Task<ServiceResponse<bool>> UpdateStatusAsync(int outletId, int tableId, string status);
        Task<ServiceResponse<int>> ReserveWithBillAsync(int outletId, int userId, ReserveTableRequest request);
    }
}
