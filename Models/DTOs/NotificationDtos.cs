namespace SharvayaPetPooja.Models.DTOs
{
    public class SmsSettingsDto
    {
        public bool IsEnabled { get; set; } = true;
        public string Provider { get; set; } = "Fast2SMS"; // Fast2SMS, Twilio, MSG91
        public string? ApiKey { get; set; }
        public string? SenderId { get; set; } = "SHARVY";
        public string? TemplateEBill { get; set; }
        public string? TemplateReservation { get; set; }
        public bool SendEBill { get; set; } = true;
        public bool SendReservation { get; set; } = true;
    }

    public class MetaSettingsDto
    {
        public bool IsEnabled { get; set; } = true;
        public string Provider { get; set; } = "MetaCloudAPI"; // Meta WhatsApp Cloud API
        public string? ApiKey { get; set; } // Permanent Access Token
        public string? PhoneNumberId { get; set; }
        public string? WabaId { get; set; } // WhatsApp Business Account ID
        public string? TemplateEBill { get; set; } = "restaurant_ebill";
        public string? TemplateReservation { get; set; } = "table_booking_confirmation";
        public bool SendEBill { get; set; } = true;
        public bool SendReservation { get; set; } = true;
    }

    public class EmailSettingsDto
    {
        public bool IsEnabled { get; set; } = true;
        public string Host { get; set; } = "smtp.gmail.com";
        public int Port { get; set; } = 587;
        public bool EnableSsl { get; set; } = true;
        public string? Username { get; set; }
        public string? Password { get; set; }
        public string? FromAddress { get; set; }
        public string? FromDisplayName { get; set; } = "SharvayaPetPooja Restaurant";
        public bool SendEBill { get; set; } = true;
        public bool SendReservation { get; set; } = true;
        public bool SendDailyReport { get; set; } = false;
        public string? DailyReportRecipient { get; set; }
    }

    public class NotificationLogDto
    {
        public long LogId { get; set; }
        public int OutletId { get; set; }
        public string Channel { get; set; } = string.Empty; // SMS, WHATSAPP, EMAIL
        public string Recipient { get; set; } = string.Empty;
        public string? Subject { get; set; }
        public string MessageBody { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty; // Sent, Failed, Simulated
        public string? ErrorMessage { get; set; }
        public string? ExternalMessageId { get; set; }
        public string? ReferenceType { get; set; }
        public int? ReferenceId { get; set; }
        public DateTime SentAt { get; set; }
    }

    public class NotificationSendResult
    {
        public bool Success { get; set; }
        public string Status { get; set; } = "Sent"; // Sent, Failed, Simulated
        public string? MessageId { get; set; }
        public string? ErrorMessage { get; set; }
        public string? WhatsAppDirectUrl { get; set; }
    }

    public class IntegrationSettingsViewModel
    {
        public int OutletId { get; set; }
        public string OutletName { get; set; } = string.Empty;
        public string? Address { get; set; }
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public string? GSTNumber { get; set; }

        public SmsSettingsDto Sms { get; set; } = new();
        public MetaSettingsDto Meta { get; set; } = new();
        public EmailSettingsDto EmailSettings { get; set; } = new();
        public List<NotificationLogDto> RecentLogs { get; set; } = new();
    }
}
