using System.Collections.Generic;
using System.Threading.Tasks;
using SharvayaPetPooja.Common;
using SharvayaPetPooja.Models.DTOs;

namespace SharvayaPetPooja.Services.Interfaces
{
    public interface IQrMenuService
    {
        Task EnsureQrSchemaAsync();
        Task<ServiceResponse<List<QrTableAdminDto>>> GetAdminQrTablesAsync(int outletId, string baseUrl);
        Task<ServiceResponse<QrTableAdminDto>> GenerateTableQrAsync(int outletId, int tableId, string baseUrl);
        Task<ServiceResponse<bool>> RevokeTableQrAsync(int outletId, int tableId);
        byte[] GenerateQrPng(string url, string? fgHex = null, string? bgHex = null);
        Task<ServiceResponse<QrDesignSettingsDto>> GetQrDesignAsync(int outletId);
        Task<ServiceResponse<bool>> SaveQrDesignAsync(int outletId, QrDesignSettingsDto design);
        Task<ServiceResponse<Dictionary<int, QrDesignSettingsDto>>> GetTableQrDesignsAsync(int outletId);
        Task<ServiceResponse<bool>> SaveTableQrDesignAsync(int outletId, int tableId, QrDesignSettingsDto design);
        Task<ServiceResponse<bool>> ResetTableQrDesignAsync(int outletId, int tableId);

        Task<ServiceResponse<QrGuestMenuViewModel>> ValidateTokenAndLoadMenuAsync(string token);
        Task<ServiceResponse<QrOrderRequestDto>> SubmitGuestOrderRequestAsync(QrPlaceOrderRequest request);
        Task<ServiceResponse<QrOrderRequestDto>> GetGuestOrderStatusAsync(string token, long qrRequestId);

        Task<ServiceResponse<List<QrOrderRequestDto>>> GetPendingQrRequestsAsync(int outletId);
        Task<ServiceResponse<int>> ConfirmQrOrderAsync(int outletId, long qrRequestId, int staffUserId);
        Task<ServiceResponse<bool>> RejectQrOrderAsync(int outletId, long qrRequestId, string? reason);
    }
}
