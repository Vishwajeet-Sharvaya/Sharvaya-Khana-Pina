using SharvayaPetPooja.Common;
using SharvayaPetPooja.Models.DTOs;

namespace SharvayaPetPooja.Services.Interfaces
{
    public interface INotificationService
    {
        Task<ServiceResponse<IntegrationSettingsViewModel>> GetSettingsAsync(int outletId);
        Task<ServiceResponse> SaveSmsSettingsAsync(SmsSettingsDto dto, int outletId);
        Task<ServiceResponse> SaveMetaSettingsAsync(MetaSettingsDto dto, int outletId);
        Task<ServiceResponse> SaveEmailSettingsAsync(EmailSettingsDto dto, int outletId);

        Task<ServiceResponse<NotificationSendResult>> SendSmsAsync(string phone, string message, string? templateId, int outletId, string? refType = null, int? refId = null);
        Task<ServiceResponse<NotificationSendResult>> SendWhatsAppAsync(string phone, string message, string? templateName, Dictionary<string, string>? parameters, int outletId, string? refType = null, int? refId = null);
        Task<ServiceResponse<NotificationSendResult>> SendEmailAsync(string toEmail, string subject, string htmlBody, int outletId, string? refType = null, int? refId = null);

        Task<ServiceResponse<NotificationSendResult>> SendOrderEBillAsync(int orderId, int outletId, bool sendSms = true, bool sendWhatsApp = true, bool sendEmail = true, string? overrideEmail = null);
        Task<ServiceResponse<NotificationSendResult>> SendReservationNotificationAsync(int resvId, int outletId);
        Task<ServiceResponse<List<NotificationLogDto>>> GetLogsAsync(int outletId, int limit = 50);
    }
}
