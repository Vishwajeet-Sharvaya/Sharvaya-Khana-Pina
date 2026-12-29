using System.Collections.Generic;
using System.Threading.Tasks;
using SharvayaPetPooja.Common;
using SharvayaPetPooja.Models.AI;

namespace SharvayaPetPooja.Services.Interfaces
{
    public interface IAIService
    {
        Task<ServiceResponse<AIDashboardViewModel>> GetDashboardAnalyticsAsync(int outletId);
        Task<ServiceResponse<List<DailyDemandForecast>>> Get7DayForecastAsync(int outletId);
        Task<ServiceResponse<List<HourlyRushPrediction>>> GetTodayRushPredictionsAsync(int outletId);
        Task<ServiceResponse<List<InventoryDepletionPrediction>>> GetStockDepletionPredictionsAsync(int outletId);
        Task<ServiceResponse<MenuMatrixViewModel>> GetMenuMatrixAnalyticsAsync(int outletId);
        Task<ServiceResponse<List<SmartUpsellItemDto>>> GetSmartUpsellAsync(int outletId, List<int> currentCartItemIds);
        Task<ServiceResponse<SmartOrderResponse>> ParseSmartOrderPromptAsync(int outletId, string prompt);
        Task<ServiceResponse<CopilotQueryResponse>> ProcessCopilotQueryAsync(int outletId, string query, string language = "en", string? userName = null, string? userRole = null, List<CopilotChatTurn>? history = null);
    }
}
