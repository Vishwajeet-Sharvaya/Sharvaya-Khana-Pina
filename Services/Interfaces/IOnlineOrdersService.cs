using System.Collections.Generic;
using System.Threading.Tasks;
using SharvayaPetPooja.Controllers;

namespace SharvayaPetPooja.Services.Interfaces
{
    public interface IOnlineOrdersService
    {
        Task<List<OnlineOrderDto>> GetOrdersAsync(int outletId);
        Task<string> SimulateIncomingOrderAsync(int outletId, string platform);
        Task UpdateStatusAsync(int onlineOrderId, string status);
    }
}
