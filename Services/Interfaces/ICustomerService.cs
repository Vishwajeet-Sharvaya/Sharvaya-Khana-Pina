using System.Collections.Generic;
using System.Threading.Tasks;
using SharvayaPetPooja.Models;

namespace SharvayaPetPooja.Services.Interfaces
{
    public interface ICustomerService
    {
        Task<List<Customer>> GetCustomersAsync(int outletId, string? search, string? sort);
        Task<int> CreateCustomerAsync(int outletId, Customer model);
        Task<List<object>> SearchQuickAsync(int outletId, string? query);
    }
}
