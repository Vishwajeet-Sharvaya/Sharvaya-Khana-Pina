using System.Threading.Tasks;
using SharvayaPetPooja.Models.ViewModels;

namespace SharvayaPetPooja.Services.Interfaces
{
    public interface IDashboardService
    {
        Task<DashboardViewModel> GetSummaryAsync(int outletId);
    }
}
