using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using SharvayaPetPooja.Controllers;
using SharvayaPetPooja.Helpers;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Services.Implementations
{
    /// <summary>
    /// Online aggregator (Zomato/Swiggy) order service backed by Stored Procedures.
    /// </summary>
    public class OnlineOrdersService : IOnlineOrdersService
    {
        private readonly DatabaseHelper _db;
        public OnlineOrdersService(DatabaseHelper db) => _db = db;

        public Task<List<OnlineOrderDto>> GetOrdersAsync(int outletId)
        {
            return _db.QuerySpAsync("dbo.sp_OnlineOrders_GetList", r => new OnlineOrderDto
            {
                OnlineOrderId = (int)r["OnlineOrderId"],
                Platform = r["Platform"].ToString()!,
                ExternalOrderId = r["ExternalOrderId"].ToString()!,
                CustomerName = r["CustomerName"].ToString()!,
                CustomerPhone = r["CustomerPhone"] == DBNull.Value ? null : r["CustomerPhone"].ToString(),
                Amount = (decimal)r["Amount"],
                PlatformCommission = (decimal)r["PlatformCommission"],
                Status = r["Status"].ToString()!,
                ReceivedAt = (DateTime)r["ReceivedAt"],
                Items = r["Items"] == DBNull.Value ? null : r["Items"].ToString()
            }, new { OutletId = outletId });
        }

        public async Task<string> SimulateIncomingOrderAsync(int outletId, string platform)
        {
            string p = platform == "Swiggy" ? "Swiggy" : "Zomato";
            string extId = (p == "Zomato" ? "ZOM-" : "SWIG-") + Random.Shared.Next(100000, 999999);
            string[] customers = { "Vikram Singh", "Pooja Mehta", "Kunal Shah", "Sneha Roy", "Anil Deshmukh" };
            string custName = customers[Random.Shared.Next(customers.Length)];
            string items = p == "Zomato" ? "1x Butter Chicken, 2x Butter Naan" : "2x Paneer Tikka, 1x Veg Biryani";
            decimal amount = p == "Zomato" ? 440m : 500m;
            decimal comm = Math.Round(amount * 0.20m, 2);

            await _db.ExecuteSpNonQueryAsync("dbo.sp_OnlineOrders_Insert", new
            {
                OutletId = outletId,
                Platform = p,
                ExternalOrderId = extId,
                CustomerName = custName,
                CustomerPhone = "+91-9820011223",
                Amount = amount,
                PlatformCommission = comm,
                Items = items
            });

            return $"New {p} Order #{extId} received!";
        }

        public Task UpdateStatusAsync(int onlineOrderId, string status)
        {
            return _db.ExecuteSpNonQueryAsync("dbo.sp_OnlineOrders_UpdateStatus", new
            {
                OnlineOrderId = onlineOrderId,
                Status = status
            });
        }
    }
}
