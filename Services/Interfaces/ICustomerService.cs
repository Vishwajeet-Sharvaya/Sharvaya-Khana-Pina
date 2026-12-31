using System.Collections.Generic;
using System.Threading.Tasks;
using SharvayaPetPooja.Models;

namespace SharvayaPetPooja.Services.Interfaces
{
    public interface ICustomerService
    {
        Task<List<Customer>> GetCustomersAsync(int outletId, string? search, string? sort);
        Task<int> CreateCustomerAsync(int outletId, Customer model);
        Task<(bool Success, string Message, int CustomerId)> SaveCustomerAsync(int outletId, Customer model);
        Task<List<object>> SearchQuickAsync(int outletId, string? query);
        Task<CustomerReviewsViewModel> GetOutletReviewsAsync(int outletId, string? source = null, int? rating = null, string? search = null);
        Task<(bool Success, string Message)> AddReviewAsync(int companyId, int outletId, string customerName, int rating, string comment, string source, int? orderId = null, string? loginUserId = null);
        Task<(bool Success, string Message)> ReplyToReviewAsync(int outletId, int feedbackId, string reply, string? loginUserId = null);
    }
}
