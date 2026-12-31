using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using SharvayaPetPooja.Common;
using SharvayaPetPooja.Helpers;
using SharvayaPetPooja.Models;
using SharvayaPetPooja.Models.DTOs;

namespace SharvayaPetPooja.Services.Interfaces
{
    public interface IPurchaseService
    {
        Task<ServiceResponse<PurchaseIndexViewModel>> GetPurchasesIndexAsync(int outletId, string? search, string? status, DateTime? fromDate, DateTime? toDate, string? finYear = null);
        Task<ServiceResponse<PurchaseOrderDetailsViewModel>> GetPurchaseDetailsAsync(int outletId, int poId);
        Task<ServiceResponse<PurchaseOrderCreatePageViewModel>> GetCreatePageDataAsync(int outletId);
        Task<ServiceResponse<(string InvoiceNumber, string FinYear, int CompanyId)>> GetNextInvoiceNumberAsync(int outletId, DateTime invoiceDate);
        Task<ServiceResponse<int>> CreatePurchaseOrderAsync(int outletId, int userId, string userName, PurchaseOrderCreateDto dto);
        Task<ServiceResponse<bool>> PostStockAsync(int outletId, int poId, string userName);
        Task<ServiceResponse<List<StockTransaction>>> GetStockHistoryAsync(int outletId, int? materialId, int limit = 100);
        Task<ServiceResponse<List<Supplier>>> GetSuppliersAsync(int outletId);
        Task<ServiceResponse<int>> CreateSupplierAsync(int outletId, Supplier supplier);
        Task<ServiceResponse<int>> SaveSupplierAsync(int outletId, Supplier supplier);
        Task<ServiceResponse<bool>> DeleteSupplierAsync(int outletId, int supplierId);
    }
}
