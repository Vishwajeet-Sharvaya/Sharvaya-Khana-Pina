using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using SharvayaPetPooja.Common;
using SharvayaPetPooja.Models;
using SharvayaPetPooja.Models.DTOs;
using SharvayaPetPooja.Models.ViewModels;

namespace SharvayaPetPooja.Services.Interfaces
{
    public interface IBillingService
    {
        Task<ServiceResponse<BillingViewModel>> GetBillingViewModelAsync(int outletId);
        Task<ServiceResponse<int>> PlaceOrderAsync(int outletId, int userId, PlaceOrderRequest request);
        Task<ServiceResponse<Order>> GetOpenOrderDetailsAsync(int outletId, int? orderId, int? tableId);
        Task<ServiceResponse<Order>> AddItemsToOrderAsync(int outletId, AddOrderItemsRequest request);
        Task<ServiceResponse<int>> SettleOrderAsync(int outletId, SettleOrderRequest request);
        Task<ServiceResponse<bool>> CancelOpenOrderAsync(int outletId, int orderId, string reason);
        Task<ServiceResponse<ReceiptViewModel>> GetReceiptAsync(int outletId, int orderId);
        Task<ServiceResponse<List<RecentOrderDto>>> GetRecentOrdersAsync(int outletId, int limit);
        Task<ServiceResponse<List<Order>>> GetOrdersListAsync(int outletId, string? search, string? type, string? status, DateTime? fromDate, DateTime? toDate);
    }
}
