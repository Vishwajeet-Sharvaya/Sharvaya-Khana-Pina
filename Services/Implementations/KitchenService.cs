using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using SharvayaPetPooja.Common;
using SharvayaPetPooja.Helpers;
using SharvayaPetPooja.Models;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Services.Implementations
{
    /// <summary>
    /// Kitchen Display System (KDS) service backed by Stored Procedures.
    /// </summary>
    public class KitchenService : IKitchenService
    {
        private readonly DatabaseHelper _db;
        public KitchenService(DatabaseHelper db) => _db = db;

        public async Task<ServiceResponse<List<Order>>> GetKdsOrdersAsync(int outletId)
        {
            try
            {
                var orderMap = new Dictionary<int, Order>();
                var orders = new List<Order>();

                using var conn = _db.GetConnection();
                await conn.OpenAsync();
                using var cmd = DatabaseHelper.CreateSpCommand(conn, "dbo.sp_Kitchen_GetKdsOrders", new { OutletId = outletId });
                using var r = await cmd.ExecuteReaderAsync();

                while (await r.ReadAsync())
                {
                    var ord = new Order
                    {
                        OrderId = (int)r["OrderId"],
                        OrderType = r["OrderType"].ToString()!,
                        Status = r["Status"].ToString()!,
                        CustomerName = r["CustomerName"] == DBNull.Value ? null : r["CustomerName"].ToString(),
                        Notes = r["Notes"] == DBNull.Value ? null : r["Notes"].ToString(),
                        TableNumber = r["TableNumber"] == DBNull.Value ? null : r["TableNumber"].ToString(),
                        CreatedAt = (DateTime)r["CreatedAt"]
                    };
                    orders.Add(ord);
                    orderMap[ord.OrderId] = ord;
                }

                if (await r.NextResultAsync())
                {
                    bool hasAddonsCol = false;
                    for (int ci = 0; ci < r.FieldCount; ci++)
                    {
                        if (string.Equals(r.GetName(ci), "Addons", StringComparison.OrdinalIgnoreCase))
                        {
                            hasAddonsCol = true;
                            break;
                        }
                    }

                    while (await r.ReadAsync())
                    {
                        int orderId = (int)r["OrderId"];
                        if (orderMap.TryGetValue(orderId, out var ord))
                        {
                            ord.Items.Add(new OrderItem
                            {
                                OrderItemId = (int)r["OrderItemId"],
                                OrderId = orderId,
                                ItemId = (int)r["ItemId"],
                                ItemName = r["ItemName"].ToString()!,
                                Quantity = (int)r["Quantity"],
                                UnitPrice = (decimal)r["UnitPrice"],
                                Addons = hasAddonsCol && r["Addons"] != DBNull.Value ? r["Addons"].ToString() : null,
                                KOTStatus = r["KOTStatus"].ToString()!
                            });
                        }
                    }
                }

                return ServiceResponse<List<Order>>.Ok(orders);
            }
            catch (Exception ex)
            {
                return ServiceResponse<List<Order>>.Fail($"Error loading KDS orders: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<bool>> UpdateItemStatusAsync(int orderItemId, string status)
        {
            try
            {
                await _db.ExecuteSpNonQueryAsync("dbo.sp_Kitchen_UpdateItemStatus", new { OrderItemId = orderItemId, Status = status });
                return ServiceResponse<bool>.Ok(true, $"Item status updated to {status}");
            }
            catch (Exception ex)
            {
                return ServiceResponse<bool>.Fail($"Error updating item status: {ex.Message}");
            }
        }

        public async Task<ServiceResponse<bool>> UpdateOrderStatusAsync(int orderId, string status)
        {
            try
            {
                await _db.ExecuteSpNonQueryAsync("dbo.sp_Kitchen_UpdateOrderStatus", new { OrderId = orderId, Status = status });
                return ServiceResponse<bool>.Ok(true, $"All items in order #{orderId} updated to {status}");
            }
            catch (Exception ex)
            {
                return ServiceResponse<bool>.Fail($"Error updating order status: {ex.Message}");
            }
        }
    }
}
