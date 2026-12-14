using System.Collections.Generic;
using System.Threading.Tasks;
using SharvayaPetPooja.Common;
using SharvayaPetPooja.Models;

namespace SharvayaPetPooja.Services.Interfaces
{
    public interface IKitchenService
    {
        Task<ServiceResponse<List<Order>>> GetKdsOrdersAsync(int outletId);
        Task<ServiceResponse<bool>> UpdateItemStatusAsync(int orderItemId, string status);
        Task<ServiceResponse<bool>> UpdateOrderStatusAsync(int orderId, string status);
    }
}
