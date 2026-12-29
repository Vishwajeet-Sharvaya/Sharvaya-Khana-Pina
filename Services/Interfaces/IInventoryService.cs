using System.Threading.Tasks;
using SharvayaPetPooja.Common;
using SharvayaPetPooja.Models;
using SharvayaPetPooja.Models.DTOs;

namespace SharvayaPetPooja.Services.Interfaces
{
    public interface IInventoryService
    {
        Task EnsureSchemaAsync();
        Task<List<RawMaterial>> GetInventoryListAsync(int outletId, string? search, string? filter);
        Task<ServiceResponse<ProductMasterViewModel>> GetProductMasterAsync(int outletId, string? search, string? category, bool showInactive = false);
        Task<ServiceResponse<int>> SaveProductAsync(int outletId, ProductMasterSaveDto dto, string userName);
        Task<ServiceResponse<bool>> ToggleProductStatusAsync(int outletId, int materialId);
        Task<ServiceResponse<bool>> DeleteProductAsync(int outletId, int materialId);
        Task<ServiceResponse<StockPostingPageViewModel>> GetStockPostingPageAsync(int outletId, DateTime? fromDate = null, DateTime? toDate = null, string? search = null);
        Task<ServiceResponse<(int postingId, string voucherNumber)>> PostStockVoucherAsync(int outletId, string userName, StockPostingCreateDto dto);
        Task<ServiceResponse<bool>> AdjustSingleStockAsync(int outletId, int materialId, decimal adjustment, string reason, string userName);
    }
}
