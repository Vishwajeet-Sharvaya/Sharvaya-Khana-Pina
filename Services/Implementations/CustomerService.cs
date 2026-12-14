using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using SharvayaPetPooja.Helpers;
using SharvayaPetPooja.Models;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Services.Implementations
{
    /// <summary>
    /// Customer & loyalty service backed by Stored Procedures.
    /// </summary>
    public class CustomerService : ICustomerService
    {
        private readonly DatabaseHelper _db;
        public CustomerService(DatabaseHelper db) => _db = db;

        public Task<List<Customer>> GetCustomersAsync(int outletId, string? search, string? sort)
        {
            return _db.QuerySpAsync("dbo.sp_Customer_GetList", r => new Customer
            {
                CustomerId = (int)r["CustomerId"],
                Name = r["Name"].ToString()!,
                Phone = r["Phone"] == DBNull.Value ? null : r["Phone"].ToString(),
                Email = r["Email"] == DBNull.Value ? null : r["Email"].ToString(),
                DOB = r["DOB"] == DBNull.Value ? null : (DateTime)r["DOB"],
                Anniversary = r["Anniversary"] == DBNull.Value ? null : (DateTime)r["Anniversary"],
                TotalVisits = (int)r["TotalVisits"],
                TotalSpend = (decimal)r["TotalSpend"],
                LoyaltyPoints = (decimal)r["LoyaltyPoints"],
                CreatedAt = (DateTime)r["CreatedAt"]
            }, new { OutletId = outletId, Search = search, Sort = sort });
        }

        public Task<int> CreateCustomerAsync(int outletId, Customer model)
        {
            return _db.ExecuteSpScalarAsync<int>("dbo.sp_Customer_Create", new
            {
                OutletId = outletId,
                model.Name,
                model.Phone,
                model.Email,
                model.DOB,
                model.Anniversary
            });
        }

        public Task<List<object>> SearchQuickAsync(int outletId, string? query)
        {
            return _db.QuerySpAsync<object>("dbo.sp_Customer_SearchQuick", r => new
            {
                customerId = (int)r["CustomerId"],
                name = r["Name"]?.ToString() ?? "",
                phone = r["Phone"]?.ToString() ?? "",
                email = r["Email"]?.ToString() ?? "",
                totalVisits = Convert.ToInt32(r["TotalVisits"]),
                loyaltyPoints = Convert.ToDecimal(r["LoyaltyPoints"])
            }, new { OutletId = outletId, Query = query });
        }
    }
}
