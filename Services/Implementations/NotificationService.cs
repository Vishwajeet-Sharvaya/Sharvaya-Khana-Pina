using System.Net;
using System.Net.Mail;
using System.Text;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using SharvayaPetPooja.Common;
using SharvayaPetPooja.Helpers;
using SharvayaPetPooja.Models.DTOs;
using SharvayaPetPooja.Services.Interfaces;

namespace SharvayaPetPooja.Services.Implementations
{
    public class NotificationService : INotificationService
    {
        private readonly DatabaseHelper _db;
        private readonly ILogger<NotificationService> _logger;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IHttpContextAccessor _httpContextAccessor;

        public NotificationService(DatabaseHelper db, ILogger<NotificationService> logger, IHttpClientFactory httpClientFactory, IHttpContextAccessor httpContextAccessor)
        {
            _db = db;
            _logger = logger;
            _httpClientFactory = httpClientFactory;
            _httpContextAccessor = httpContextAccessor;
        }

        private string GetPublicBaseUrl()
        {
            var req = _httpContextAccessor.HttpContext?.Request;
            if (req != null)
            {
                var host = req.Host.Host;
                if (!host.Equals("localhost", StringComparison.OrdinalIgnoreCase) && !host.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase))
                    return $"{req.Scheme}://{req.Host}";
            }
            var envPublic = Environment.GetEnvironmentVariable("QR_PUBLIC_URL");
            if (!string.IsNullOrWhiteSpace(envPublic) && Uri.TryCreate(envPublic.Trim(), UriKind.Absolute, out _))
                return envPublic.Trim().TrimEnd('/');
            return req != null ? $"{req.Scheme}://{req.Host}" : "https://khanapina.sharvayainfotech.in";
        }

        public async Task<ServiceResponse<IntegrationSettingsViewModel>> GetSettingsAsync(int outletId)
        {
            var vm = new IntegrationSettingsViewModel { OutletId = outletId };
            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();

                // 1. Get Outlet info
                using (var cmd = new SqlCommand("SELECT OutletName, Address, Phone, Email, GSTNumber FROM MST_Outlet WHERE OutletId = @OId", conn))
                {
                    cmd.Parameters.AddWithValue("@OId", outletId);
                    using var r = await cmd.ExecuteReaderAsync();
                    if (await r.ReadAsync())
                    {
                        vm.OutletName = r["OutletName"]?.ToString() ?? "";
                        vm.Address = r["Address"]?.ToString();
                        vm.Phone = r["Phone"]?.ToString();
                        vm.Email = r["Email"]?.ToString();
                        vm.GSTNumber = r["GSTNumber"]?.ToString();
                    }
                }

                // 2. Get Integration Settings
                using (var cmd = new SqlCommand("SELECT * FROM MST_IntegrationSetting WHERE OutletId = @OId", conn))
                {
                    cmd.Parameters.AddWithValue("@OId", outletId);
                    using var r = await cmd.ExecuteReaderAsync();
                    while (await r.ReadAsync())
                    {
                        var cat = r["Category"]?.ToString();
                        if (cat == "SMS")
                        {
                            vm.Sms = new SmsSettingsDto
                            {
                                IsEnabled = (bool)r["IsEnabled"],
                                Provider = r["Provider"]?.ToString() ?? "Fast2SMS",
                                ApiKey = r["ApiKey"]?.ToString(),
                                SenderId = r["SenderId"]?.ToString(),
                                TemplateEBill = r["TemplateEBill"]?.ToString(),
                                TemplateReservation = r["TemplateReservation"]?.ToString(),
                                SendEBill = (bool)r["SendEBill"],
                                SendReservation = (bool)r["SendReservation"]
                            };
                        }
                        else if (cat == "META_WHATSAPP")
                        {
                            vm.Meta = new MetaSettingsDto
                            {
                                IsEnabled = (bool)r["IsEnabled"],
                                Provider = r["Provider"]?.ToString() ?? "MetaCloudAPI",
                                ApiKey = r["ApiKey"]?.ToString(),
                                PhoneNumberId = r["PhoneNumberId"]?.ToString(),
                                WabaId = r["WabaId"]?.ToString(),
                                TemplateEBill = r["TemplateEBill"]?.ToString(),
                                TemplateReservation = r["TemplateReservation"]?.ToString(),
                                SendEBill = (bool)r["SendEBill"],
                                SendReservation = (bool)r["SendReservation"]
                            };
                        }
                        else if (cat == "EMAIL")
                        {
                            vm.EmailSettings = new EmailSettingsDto
                            {
                                IsEnabled = (bool)r["IsEnabled"],
                                Host = r["Host"]?.ToString() ?? "smtp.gmail.com",
                                Port = r["Port"] != DBNull.Value ? (int)r["Port"] : 587,
                                EnableSsl = (bool)r["EnableSsl"],
                                Username = r["Username"]?.ToString(),
                                Password = r["Password"]?.ToString(),
                                FromAddress = r["FromAddress"]?.ToString(),
                                FromDisplayName = r["FromDisplayName"]?.ToString() ?? "Sharvaya Khana Pina Restaurant",
                                SendEBill = (bool)r["SendEBill"],
                                SendReservation = (bool)r["SendReservation"],
                                SendDailyReport = (bool)r["SendDailyReport"],
                                DailyReportRecipient = r["DailyReportRecipient"]?.ToString()
                            };
                        }
                    }
                }

                // 3. Get Recent Logs
                vm.RecentLogs = (await GetLogsAsync(outletId, 25)).Data ?? new List<NotificationLogDto>();

                return ServiceResponse<IntegrationSettingsViewModel>.Ok(vm);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error loading integration settings for outlet {OutletId}", outletId);
                return ServiceResponse<IntegrationSettingsViewModel>.Fail("Failed to load settings: " + ex.Message);
            }
        }

        public async Task<ServiceResponse> SaveSmsSettingsAsync(SmsSettingsDto dto, int outletId)
        {
            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();

                var query = @"
                    IF EXISTS (SELECT 1 FROM MST_IntegrationSetting WHERE OutletId = @OId AND Category = 'SMS')
                    BEGIN
                        UPDATE MST_IntegrationSetting
                        SET Provider = @P, IsEnabled = @En, ApiKey = @Key, SenderId = @Sender,
                            TemplateEBill = @TEBill, TemplateReservation = @TResv,
                            SendEBill = @SEBill, SendReservation = @SResv, UpdatedAt = GETDATE()
                        WHERE OutletId = @OId AND Category = 'SMS';
                    END
                    ELSE
                    BEGIN
                        INSERT INTO MST_IntegrationSetting (OutletId, Category, Provider, IsEnabled, ApiKey, SenderId, TemplateEBill, TemplateReservation, SendEBill, SendReservation)
                        VALUES (@OId, 'SMS', @P, @En, @Key, @Sender, @TEBill, @TResv, @SEBill, @SResv);
                    END";

                using var cmd = new SqlCommand(query, conn);
                cmd.Parameters.AddWithValue("@OId", outletId);
                cmd.Parameters.AddWithValue("@P", dto.Provider ?? "Fast2SMS");
                cmd.Parameters.AddWithValue("@En", dto.IsEnabled);
                cmd.Parameters.AddWithValue("@Key", (object?)dto.ApiKey ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@Sender", (object?)dto.SenderId ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@TEBill", (object?)dto.TemplateEBill ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@TResv", (object?)dto.TemplateReservation ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@SEBill", dto.SendEBill);
                cmd.Parameters.AddWithValue("@SResv", dto.SendReservation);

                await cmd.ExecuteNonQueryAsync();
                return ServiceResponse.SuccessResult("SMS Gateway settings saved successfully.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error saving SMS settings");
                return ServiceResponse.FailureResult("Failed to save SMS settings: " + ex.Message);
            }
        }

        public async Task<ServiceResponse> SaveMetaSettingsAsync(MetaSettingsDto dto, int outletId)
        {
            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();

                var query = @"
                    IF EXISTS (SELECT 1 FROM MST_IntegrationSetting WHERE OutletId = @OId AND Category = 'META_WHATSAPP')
                    BEGIN
                        UPDATE MST_IntegrationSetting
                        SET Provider = @P, IsEnabled = @En, ApiKey = @Key, PhoneNumberId = @PnId, WabaId = @Waba,
                            TemplateEBill = @TEBill, TemplateReservation = @TResv,
                            SendEBill = @SEBill, SendReservation = @SResv, UpdatedAt = GETDATE()
                        WHERE OutletId = @OId AND Category = 'META_WHATSAPP';
                    END
                    ELSE
                    BEGIN
                        INSERT INTO MST_IntegrationSetting (OutletId, Category, Provider, IsEnabled, ApiKey, PhoneNumberId, WabaId, TemplateEBill, TemplateReservation, SendEBill, SendReservation)
                        VALUES (@OId, 'META_WHATSAPP', @P, @En, @Key, @PnId, @Waba, @TEBill, @TResv, @SEBill, @SResv);
                    END";

                using var cmd = new SqlCommand(query, conn);
                cmd.Parameters.AddWithValue("@OId", outletId);
                cmd.Parameters.AddWithValue("@P", dto.Provider ?? "MetaCloudAPI");
                cmd.Parameters.AddWithValue("@En", dto.IsEnabled);
                cmd.Parameters.AddWithValue("@Key", (object?)dto.ApiKey ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@PnId", (object?)dto.PhoneNumberId ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@Waba", (object?)dto.WabaId ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@TEBill", (object?)dto.TemplateEBill ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@TResv", (object?)dto.TemplateReservation ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@SEBill", dto.SendEBill);
                cmd.Parameters.AddWithValue("@SResv", dto.SendReservation);

                await cmd.ExecuteNonQueryAsync();
                return ServiceResponse.SuccessResult("Meta (WhatsApp Cloud API) settings saved successfully.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error saving Meta settings");
                return ServiceResponse.FailureResult("Failed to save Meta settings: " + ex.Message);
            }
        }

        public async Task<ServiceResponse> SaveEmailSettingsAsync(EmailSettingsDto dto, int outletId)
        {
            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();

                var query = @"
                    IF EXISTS (SELECT 1 FROM MST_IntegrationSetting WHERE OutletId = @OId AND Category = 'EMAIL')
                    BEGIN
                        UPDATE MST_IntegrationSetting
                        SET Host = @H, Port = @Port, EnableSsl = @Ssl, Username = @User,
                            Password = ISNULL(@Pass, Password), FromAddress = @From, FromDisplayName = @Disp,
                            IsEnabled = @En, SendEBill = @SEBill, SendReservation = @SResv,
                            SendDailyReport = @SDaily, DailyReportRecipient = @DailyRec, UpdatedAt = GETDATE()
                        WHERE OutletId = @OId AND Category = 'EMAIL';
                    END
                    ELSE
                    BEGIN
                        INSERT INTO MST_IntegrationSetting (OutletId, Category, Provider, IsEnabled, Host, Port, EnableSsl, Username, Password, FromAddress, FromDisplayName, SendEBill, SendReservation, SendDailyReport, DailyReportRecipient)
                        VALUES (@OId, 'EMAIL', 'SMTP', @En, @H, @Port, @Ssl, @User, @Pass, @From, @Disp, @SEBill, @SResv, @SDaily, @DailyRec);
                    END";

                var normalizedPassword = dto.Password;
                if (!string.IsNullOrEmpty(normalizedPassword) && (dto.Host?.Contains("gmail", StringComparison.OrdinalIgnoreCase) ?? false))
                {
                    normalizedPassword = normalizedPassword.Replace(" ", "").Trim();
                }

                using var cmd = new SqlCommand(query, conn);
                cmd.Parameters.AddWithValue("@OId", outletId);
                cmd.Parameters.AddWithValue("@H", dto.Host ?? "smtp.gmail.com");
                cmd.Parameters.AddWithValue("@Port", dto.Port);
                cmd.Parameters.AddWithValue("@Ssl", dto.EnableSsl);
                cmd.Parameters.AddWithValue("@User", (object?)dto.Username?.Trim() ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@Pass", string.IsNullOrEmpty(normalizedPassword) ? DBNull.Value : (object)normalizedPassword);
                cmd.Parameters.AddWithValue("@From", (object?)(!string.IsNullOrWhiteSpace(dto.FromAddress) ? dto.FromAddress.Trim() : dto.Username?.Trim()) ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@Disp", (object?)dto.FromDisplayName ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@En", dto.IsEnabled);
                cmd.Parameters.AddWithValue("@SEBill", dto.SendEBill);
                cmd.Parameters.AddWithValue("@SResv", dto.SendReservation);
                cmd.Parameters.AddWithValue("@SDaily", dto.SendDailyReport);
                cmd.Parameters.AddWithValue("@DailyRec", (object?)dto.DailyReportRecipient ?? DBNull.Value);

                await cmd.ExecuteNonQueryAsync();
                return ServiceResponse.SuccessResult("Email (SMTP) settings saved successfully.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error saving Email settings");
                return ServiceResponse.FailureResult("Failed to save Email settings: " + ex.Message);
            }
        }

        public async Task<ServiceResponse<NotificationSendResult>> SendSmsAsync(string phone, string message, string? templateId, int outletId, string? refType = null, int? refId = null)
        {
            var res = new NotificationSendResult();
            var cleanPhone = CleanPhone(phone);
            try
            {
                var settings = await GetSettingsAsync(outletId);
                var smsCfg = settings.Data?.Sms;

                if (smsCfg == null || !smsCfg.IsEnabled)
                {
                    res.Success = false;
                    res.Status = "Disabled";
                    res.ErrorMessage = "SMS Gateway is disabled in Settings.";
                    return ServiceResponse<NotificationSendResult>.Fail("SMS Gateway is disabled.");
                }

                // If real Fast2SMS or Twilio API key is provided and not a placeholder
                if (!string.IsNullOrEmpty(smsCfg.ApiKey) && !smsCfg.ApiKey.StartsWith("DEMO_"))
                {
                    using var client = _httpClientFactory.CreateClient();
                    if (smsCfg.Provider == "Fast2SMS")
                    {
                        var request = new HttpRequestMessage(HttpMethod.Post, "https://www.fast2sms.com/dev/bulkV2");
                        request.Headers.Add("authorization", smsCfg.ApiKey);
                        var payload = new
                        {
                            route = "v3",
                            sender_id = smsCfg.SenderId ?? "TXTIND",
                            message = message,
                            language = "english",
                            flash = 0,
                            numbers = cleanPhone
                        };
                        request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
                        var response = await client.SendAsync(request);
                        var body = await response.Content.ReadAsStringAsync();
                        res.Success = response.IsSuccessStatusCode;
                        res.Status = res.Success ? "Sent" : "Failed";
                        res.MessageId = $"F2S_{DateTime.UtcNow.Ticks}";
                        if (!res.Success) res.ErrorMessage = body;
                    }
                }
                else
                {
                    // Simulation mode for sandbox / demo
                    res.Success = true;
                    res.Status = "Simulated";
                    res.MessageId = $"SIM_SMS_{DateTime.UtcNow.Ticks}";
                }

                await LogNotificationAsync(outletId, "SMS", cleanPhone, null, message, res.Status, res.ErrorMessage, res.MessageId, refType, refId);
                return ServiceResponse<NotificationSendResult>.Ok(res, $"SMS {res.Status.ToLower()} to {cleanPhone}.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send SMS to {Phone}", phone);
                res.Success = false;
                res.Status = "Failed";
                res.ErrorMessage = ex.Message;
                await LogNotificationAsync(outletId, "SMS", cleanPhone, null, message, "Failed", ex.Message, null, refType, refId);
                return ServiceResponse<NotificationSendResult>.Fail("SMS transmission failed: " + ex.Message);
            }
        }

        public async Task<ServiceResponse<NotificationSendResult>> SendWhatsAppAsync(string phone, string message, string? templateName, Dictionary<string, string>? parameters, int outletId, string? refType = null, int? refId = null)
        {
            var res = new NotificationSendResult();
            var cleanPhone = CleanPhone(phone);
            // Construct direct wa.me URL for instant operator fallback
            res.WhatsAppDirectUrl = $"https://wa.me/{cleanPhone}?text={Uri.EscapeDataString(message)}";

            try
            {
                var settings = await GetSettingsAsync(outletId);
                var metaCfg = settings.Data?.Meta;

                if (metaCfg == null || !metaCfg.IsEnabled)
                {
                    res.Success = false;
                    res.Status = "Disabled";
                    res.ErrorMessage = "Meta WhatsApp is disabled in Settings.";
                    return ServiceResponse<NotificationSendResult>.Ok(res, "Meta API disabled. Direct wa.me link generated.");
                }

                // If real Meta Cloud API credentials are provided
                if (!string.IsNullOrEmpty(metaCfg.ApiKey) && !metaCfg.ApiKey.StartsWith("EAABwz_DEMO_") && !string.IsNullOrEmpty(metaCfg.PhoneNumberId))
                {
                    using var client = _httpClientFactory.CreateClient();
                    var url = $"https://graph.facebook.com/v21.0/{metaCfg.PhoneNumberId}/messages";
                    var request = new HttpRequestMessage(HttpMethod.Post, url);
                    request.Headers.Add("Authorization", $"Bearer {metaCfg.ApiKey}");

                    object payload;
                    if (!string.IsNullOrEmpty(templateName))
                    {
                        payload = new
                        {
                            messaging_product = "whatsapp",
                            to = cleanPhone,
                            type = "template",
                            template = new
                            {
                                name = templateName,
                                language = new { code = "en" }
                            }
                        };
                    }
                    else
                    {
                        payload = new
                        {
                            messaging_product = "whatsapp",
                            recipient_type = "individual",
                            to = cleanPhone,
                            type = "text",
                            text = new { preview_url = true, body = message }
                        };
                    }

                    request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
                    var response = await client.SendAsync(request);
                    var body = await response.Content.ReadAsStringAsync();

                    res.Success = response.IsSuccessStatusCode;
                    res.Status = res.Success ? "Sent" : "Failed";
                    res.MessageId = $"META_{DateTime.UtcNow.Ticks}";
                    if (!res.Success) res.ErrorMessage = body;
                }
                else
                {
                    // Simulation mode for sandbox / demo
                    res.Success = true;
                    res.Status = "Simulated";
                    res.MessageId = $"SIM_WA_{DateTime.UtcNow.Ticks}";
                }

                await LogNotificationAsync(outletId, "WHATSAPP", cleanPhone, "Meta WhatsApp Message", message, res.Status, res.ErrorMessage, res.MessageId, refType, refId);
                return ServiceResponse<NotificationSendResult>.Ok(res, $"WhatsApp {res.Status.ToLower()} to {cleanPhone}.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send WhatsApp message to {Phone}", phone);
                res.Success = false;
                res.Status = "Failed";
                res.ErrorMessage = ex.Message;
                await LogNotificationAsync(outletId, "WHATSAPP", cleanPhone, "Meta WhatsApp Message", message, "Failed", ex.Message, null, refType, refId);
                return ServiceResponse<NotificationSendResult>.Ok(res, "Direct wa.me link ready.");
            }
        }

        public async Task<ServiceResponse<NotificationSendResult>> SendEmailAsync(string toEmail, string subject, string htmlBody, int outletId, string? refType = null, int? refId = null)
        {
            var res = new NotificationSendResult();
            try
            {
                var settings = await GetSettingsAsync(outletId);
                var emailCfg = settings.Data?.EmailSettings;

                if (emailCfg == null || !emailCfg.IsEnabled)
                {
                    res.Success = false;
                    res.Status = "Disabled";
                    res.ErrorMessage = "Email (SMTP) is disabled in Settings.";
                    return ServiceResponse<NotificationSendResult>.Fail("Email service disabled.");
                }

                // If real SMTP credentials are provided and not demo
                if (!string.IsNullOrWhiteSpace(emailCfg.Username) && !string.IsNullOrWhiteSpace(emailCfg.Password) && !emailCfg.Password.Contains("demo_"))
                {
                    var smtpPass = (emailCfg.Host?.Contains("gmail", StringComparison.OrdinalIgnoreCase) ?? false)
                        ? emailCfg.Password.Replace(" ", "").Trim()
                        : emailCfg.Password;

                    using var smtp = new SmtpClient(emailCfg.Host, emailCfg.Port)
                    {
                        EnableSsl = emailCfg.EnableSsl,
                        DeliveryMethod = SmtpDeliveryMethod.Network,
                        UseDefaultCredentials = false,
                        Credentials = new NetworkCredential(emailCfg.Username.Trim(), smtpPass),
                        Timeout = 15000
                    };

                    var fromAddr = !string.IsNullOrWhiteSpace(emailCfg.FromAddress) ? emailCfg.FromAddress.Trim() : emailCfg.Username.Trim();
                    var rawFromName = emailCfg.FromDisplayName?.Trim();
                var fromName = (!string.IsNullOrWhiteSpace(rawFromName) && !rawFromName.Contains("PetPooja", StringComparison.OrdinalIgnoreCase))
                    ? rawFromName
                    : "Sharvaya Khana Pina";

                    using var mail = new MailMessage
                    {
                        From = new MailAddress(fromAddr, fromName),
                        Subject = subject,
                        Body = htmlBody,
                        IsBodyHtml = true
                    };
                    mail.To.Add(toEmail);

                    await smtp.SendMailAsync(mail);
                    res.Success = true;
                    res.Status = "Sent";
                    res.MessageId = $"SMTP_{DateTime.UtcNow.Ticks}";
                }
                else
                {
                    // Simulation mode for sandbox / demo
                    res.Success = true;
                    res.Status = "Simulated";
                    res.MessageId = $"SIM_EMAIL_{DateTime.UtcNow.Ticks}";
                }

                await LogNotificationAsync(outletId, "EMAIL", toEmail, subject, htmlBody, res.Status, res.ErrorMessage, res.MessageId, refType, refId);
                return ServiceResponse<NotificationSendResult>.Ok(res, $"Email {res.Status.ToLower()} to {toEmail}.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send email to {Email}", toEmail);
                res.Success = false;
                res.Status = "Failed";
                res.ErrorMessage = ex.Message;
                await LogNotificationAsync(outletId, "EMAIL", toEmail, subject, htmlBody, "Failed", ex.Message, null, refType, refId);
                return ServiceResponse<NotificationSendResult>.Fail("Email sending failed: " + ex.Message);
            }
        }

        public async Task<ServiceResponse<NotificationSendResult>> SendOrderEBillAsync(int orderId, int outletId, bool sendSms = true, bool sendWhatsApp = true, bool sendEmail = true, string? overrideEmail = null)
        {
            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();

                // 1. Fetch Order info (Customer matched via Phone or Name since Orders stores CustomerName/CustomerPhone)
                string? customerName = null, phone = null, email = null, tableNumber = null, orderType = null;
                decimal total = 0, subtotal = 0, tax = 0;
                DateTime orderTime = DateTime.Now;

                using (var cmd = new SqlCommand(@"
                    SELECT o.OrderId, o.CustomerName, o.CustomerPhone, c.Email, t.TableNumber, o.OrderType,
                           o.TotalAmount, o.SubTotal, o.TaxAmount, o.CreatedAt
                    FROM Orders o
                    LEFT JOIN MST_Table t ON o.TableId = t.TableId
                    OUTER APPLY (
                        SELECT TOP 1 Email FROM MST_Customer c
                        WHERE c.OutletId = o.OutletId
                          AND ((o.CustomerPhone IS NOT NULL AND LTRIM(RTRIM(o.CustomerPhone)) <> '' AND c.Phone = o.CustomerPhone)
                            OR (o.CustomerName IS NOT NULL AND LTRIM(RTRIM(o.CustomerName)) <> '' AND c.Name = o.CustomerName))
                    ) c
                    WHERE o.OrderId = @OrderId AND o.OutletId = @OutletId", conn))
                {
                    cmd.Parameters.AddWithValue("@OrderId", orderId);
                    cmd.Parameters.AddWithValue("@OutletId", outletId);
                    using var r = await cmd.ExecuteReaderAsync();
                    if (await r.ReadAsync())
                    {
                        customerName = r["CustomerName"] != DBNull.Value && !string.IsNullOrWhiteSpace(r["CustomerName"].ToString()) ? r["CustomerName"].ToString() : "Guest";
                        phone = r["CustomerPhone"]?.ToString();
                        email = !string.IsNullOrWhiteSpace(overrideEmail) ? overrideEmail.Trim() : r["Email"]?.ToString();
                        tableNumber = r["TableNumber"]?.ToString();
                        orderType = r["OrderType"]?.ToString() ?? "DineIn";
                        total = (decimal)r["TotalAmount"];
                        subtotal = (decimal)r["SubTotal"];
                        tax = (decimal)r["TaxAmount"];
                        orderTime = (DateTime)r["CreatedAt"];
                    }
                    else
                    {
                        return ServiceResponse<NotificationSendResult>.Fail($"Order #{orderId} not found.");
                    }
                }

                // Fetch Order Line Items for itemized HTML Tax Invoice
                var itemsHtml = new StringBuilder();
                using (var itemCmd = new SqlCommand(@"
                    SELECT m.Name, oi.Quantity, oi.UnitPrice
                    FROM OrderItems oi
                    INNER JOIN MST_MenuItem m ON oi.ItemId = m.ItemId
                    WHERE oi.OrderId = @OrderId", conn))
                {
                    itemCmd.Parameters.AddWithValue("@OrderId", orderId);
                    using var ir = await itemCmd.ExecuteReaderAsync();
                    while (await ir.ReadAsync())
                    {
                        var itemName = System.Net.WebUtility.HtmlEncode(ir["Name"]?.ToString() ?? "Item");
                        var qty = Convert.ToInt32(ir["Quantity"]);
                        var unitPrice = Convert.ToDecimal(ir["UnitPrice"]);
                        var lineTotal = qty * unitPrice;
                        itemsHtml.Append($"<tr><td style='padding:6px 0;color:#1e293b;'>{itemName} &times; {qty}</td><td style='padding:6px 0;text-align:right;color:#1e293b;'>₹{lineTotal:N2}</td></tr>");
                    }
                }

                // Format messages
                var receiptUrl = $"{GetPublicBaseUrl()}/Billing/Receipt/{orderId}";
                var textMsg = $"🧾 *Sharvaya Khana Pina E-Bill*\n" +
                              $"Hello {customerName},\n" +
                              $"Order #{orderId} ({(tableNumber != null ? "Table " + tableNumber : orderType)})\n" +
                              $"Total: ₹{total:N2} (Tax: ₹{tax:N2})\n" +
                              $"Time: {orderTime:dd MMM, hh:mm tt}\n" +
                              $"View & Download Invoice: {receiptUrl}\n" +
                              $"Thank you for dining with us! 🙏";

                var htmlEmail = $@"
                    <div style='font-family:Arial,sans-serif;max-width:600px;margin:auto;padding:24px;border:1px solid #e2e8f0;border-radius:12px;'>
                        <div style='text-align:center;padding-bottom:16px;border-bottom:2px solid #ff6b00;'>
                            <h2 style='margin:0;color:#ff6b00;'>Sharvaya Khana Pina</h2>
                            <p style='margin:4px 0 0;color:#64748b;font-size:14px;'>Authentic Dining &amp; Hospitality</p>
                        </div>
                        <div style='padding:20px 0;'>
                            <h3 style='margin:0 0 10px;color:#0f172a;'>Tax Invoice / Order #{orderId}</h3>
                            <p style='color:#334155;font-size:14px;margin:4px 0;'><strong>Guest:</strong> {System.Net.WebUtility.HtmlEncode(customerName)}</p>
                            <p style='color:#334155;font-size:14px;margin:4px 0;'><strong>Table/Type:</strong> {(tableNumber != null ? "Table " + System.Net.WebUtility.HtmlEncode(tableNumber) : orderType)}</p>
                            <p style='color:#334155;font-size:14px;margin:4px 0;'><strong>Date &amp; Time:</strong> {orderTime:dd MMM yyyy, hh:mm tt}</p>
                            <div style='background:#f8fafc;padding:16px;border-radius:8px;margin:16px 0;'>
                                <table style='width:100%;font-size:14px;border-collapse:collapse;'>
                                    {itemsHtml}
                                    <tr style='border-top:1px solid #e2e8f0;'><td style='padding-top:8px;color:#64748b;'>Subtotal</td><td style='padding-top:8px;text-align:right;color:#64748b;'>₹{subtotal:N2}</td></tr>
                                    <tr><td style='padding:4px 0;color:#64748b;'>GST (5%)</td><td style='padding:4px 0;text-align:right;color:#64748b;'>₹{tax:N2}</td></tr>
                                    <tr style='font-size:16px;font-weight:bold;border-top:1px solid #cbd5e1;'><td style='padding-top:8px;color:#0f172a;'>Total Amount</td><td style='padding-top:8px;text-align:right;color:#ff6b00;'>₹{total:N2}</td></tr>
                                </table>
                            </div>
                            <div style='text-align:center;margin-top:24px;'>
                                <a href='{receiptUrl}' style='background:#ff6b00;color:#fff;padding:12px 24px;border-radius:24px;text-decoration:none;font-weight:bold;display:inline-block;'>View &amp; Print Full Invoice</a>
                            </div>
                        </div>
                        <div style='text-align:center;color:#94a3b8;font-size:12px;border-top:1px solid #e2e8f0;padding-top:16px;'>
                            Sharvaya Khana Pina POS System • Automated Order E-Bill
                        </div>
                    </div>";

                var combinedRes = new NotificationSendResult { Success = true };

                // Dispatch WhatsApp
                if (sendWhatsApp && !string.IsNullOrWhiteSpace(phone))
                {
                    var waRes = await SendWhatsAppAsync(phone, textMsg, null, null, outletId, "Order", orderId);
                    combinedRes.WhatsAppDirectUrl = waRes.Data?.WhatsAppDirectUrl;
                }

                // Dispatch SMS
                if (sendSms && !string.IsNullOrWhiteSpace(phone))
                {
                    await SendSmsAsync(phone, textMsg, null, outletId, "Order", orderId);
                }

                // Dispatch Email
                if (sendEmail && !string.IsNullOrWhiteSpace(email))
                {
                    await SendEmailAsync(email, $"Tax Invoice: Sharvaya Khana Pina Order #{orderId}", htmlEmail, outletId, "Order", orderId);
                }

                return ServiceResponse<NotificationSendResult>.Ok(combinedRes, "E-Bill notifications processed.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing e-bill for Order #{OrderId}", orderId);
                return ServiceResponse<NotificationSendResult>.Fail("Failed to process e-bill: " + ex.Message);
            }
        }

        public async Task<ServiceResponse<NotificationSendResult>> SendReservationNotificationAsync(int resvId, int outletId)
        {
            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();

                string? guestName = null, phone = null, email = null, tableNumber = null, status = null;
                int guests = 0;
                DateTime date = DateTime.Today;
                TimeSpan time = TimeSpan.Zero;

                using (var cmd = new SqlCommand(@"
                    SELECT r.CustomerName, r.Phone, c.Email, r.GuestCount, r.ResvDate, r.ResvTime, r.Status, t.TableNumber
                    FROM Reservations r
                    LEFT JOIN MST_Table t ON r.TableId = t.TableId
                    OUTER APPLY (
                        SELECT TOP 1 Email FROM MST_Customer c
                        WHERE c.OutletId = r.OutletId
                          AND ((r.Phone IS NOT NULL AND LTRIM(RTRIM(r.Phone)) <> '' AND c.Phone = r.Phone)
                            OR (r.CustomerName IS NOT NULL AND LTRIM(RTRIM(r.CustomerName)) <> '' AND c.Name = r.CustomerName))
                    ) c
                    WHERE r.ResvId = @Id AND r.OutletId = @OId", conn))
                {
                    cmd.Parameters.AddWithValue("@Id", resvId);
                    cmd.Parameters.AddWithValue("@OId", outletId);
                    using var r = await cmd.ExecuteReaderAsync();
                    if (await r.ReadAsync())
                    {
                        guestName = r["CustomerName"]?.ToString() ?? "Guest";
                        phone = r["Phone"]?.ToString();
                        email = r["Email"]?.ToString();
                        guests = (int)r["GuestCount"];
                        date = (DateTime)r["ResvDate"];
                        time = (TimeSpan)r["ResvTime"];
                        status = r["Status"]?.ToString() ?? "Confirmed";
                        tableNumber = r["TableNumber"]?.ToString();
                    }
                    else
                    {
                        return ServiceResponse<NotificationSendResult>.Fail($"Reservation #{resvId} not found.");
                    }
                }

                if (string.IsNullOrWhiteSpace(phone) && string.IsNullOrWhiteSpace(email))
                {
                    return ServiceResponse<NotificationSendResult>.Fail("Guest phone number and email are not available.");
                }

                var formattedTime = DateTime.Today.Add(time).ToString("hh:mm tt");
                var assignedTable = tableNumber != null ? "Table " + tableNumber : "Allocated on Arrival";

                var msg = $"🍽️ *Sharvaya Khana Pina Reservation {status}!*\n" +
                          $"Dear {guestName},\n" +
                          $"Your table reservation #{resvId} is {status.ToLower()}:\n" +
                          $"📅 Date: {date:dd MMM yyyy}\n" +
                          $"⏰ Time: {formattedTime}\n" +
                          $"👥 Party: {guests} Guest(s)\n" +
                          $"🪑 Table: {assignedTable}\n" +
                          $"We look forward to serving you! Contact us for any changes.";

                NotificationSendResult? combinedRes = null;
                if (!string.IsNullOrWhiteSpace(phone))
                {
                    var waRes = await SendWhatsAppAsync(phone, msg, null, null, outletId, "Reservation", resvId);
                    combinedRes = waRes.Data;
                    await SendSmsAsync(phone, msg, null, outletId, "Reservation", resvId);
                }

                if (!string.IsNullOrWhiteSpace(email))
                {
                    var htmlEmail = $@"
                        <div style='font-family:Arial,sans-serif;max-width:600px;margin:auto;padding:24px;border:1px solid #e2e8f0;border-radius:12px;'>
                            <div style='text-align:center;padding-bottom:16px;border-bottom:2px solid #ff6b00;'>
                                <h2 style='margin:0;color:#ff6b00;'>Sharvaya Khana Pina</h2>
                                <p style='margin:4px 0 0;color:#64748b;font-size:14px;'>Table Reservation Confirmation</p>
                            </div>
                            <div style='padding:20px 0;'>
                                <h3 style='margin:0 0 10px;color:#0f172a;'>Booking #{resvId} — {System.Net.WebUtility.HtmlEncode(status)}</h3>
                                <p style='color:#334155;font-size:15px;margin:0 0 16px;'>Dear <strong>{System.Net.WebUtility.HtmlEncode(guestName)}</strong>, your table has been reserved with us!</p>
                                <div style='background:#f8fafc;padding:16px;border-radius:8px;border:1px solid #e2e8f0;'>
                                    <table style='width:100%;font-size:14px;border-collapse:collapse;'>
                                        <tr><td style='padding:6px 0;color:#64748b;'>Reservation ID</td><td style='padding:6px 0;text-align:right;font-weight:bold;color:#0f172a;'>#{resvId}</td></tr>
                                        <tr><td style='padding:6px 0;color:#64748b;'>Date</td><td style='padding:6px 0;text-align:right;font-weight:bold;color:#0f172a;'>{date:dd MMM yyyy}</td></tr>
                                        <tr><td style='padding:6px 0;color:#64748b;'>Time</td><td style='padding:6px 0;text-align:right;font-weight:bold;color:#0f172a;'>{formattedTime}</td></tr>
                                        <tr><td style='padding:6px 0;color:#64748b;'>Party Size</td><td style='padding:6px 0;text-align:right;font-weight:bold;color:#0f172a;'>{guests} Guest(s)</td></tr>
                                        <tr><td style='padding:6px 0;color:#64748b;'>Assigned Table</td><td style='padding:6px 0;text-align:right;font-weight:bold;color:#ff6b00;'>{System.Net.WebUtility.HtmlEncode(assignedTable)}</td></tr>
                                    </table>
                                </div>
                                <p style='color:#475569;font-size:13px;margin:16px 0 0;'>We look forward to hosting you! Please arrive 10 minutes prior to your reservation time.</p>
                            </div>
                            <div style='text-align:center;color:#94a3b8;font-size:12px;border-top:1px solid #e2e8f0;padding-top:16px;'>
                                Sharvaya Khana Pina Restaurant &bull; Automated Reservation Desk
                            </div>
                        </div>";

                    var emailRes = await SendEmailAsync(email, $"Table Booking Confirmed: Sharvaya Khana Pina #{resvId} ({date:dd MMM})", htmlEmail, outletId, "Reservation", resvId);
                    combinedRes ??= emailRes.Data;
                }

                return ServiceResponse<NotificationSendResult>.Ok(combinedRes ?? new NotificationSendResult { Success = true }, "Reservation confirmation dispatched.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error sending reservation confirmation for ResvId {ResvId}", resvId);
                return ServiceResponse<NotificationSendResult>.Fail("Reservation notification failed: " + ex.Message);
            }
        }

        public async Task<ServiceResponse<List<NotificationLogDto>>> GetLogsAsync(int outletId, int limit = 50)
        {
            var logs = new List<NotificationLogDto>();
            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();

                var query = $@"
                    SELECT TOP ({limit}) LogId, OutletId, Channel, Recipient, Subject, MessageBody, Status, ErrorMessage, ExternalMessageId, ReferenceType, ReferenceId, SentAt
                    FROM NotificationLogs
                    WHERE OutletId = @OId
                    ORDER BY LogId DESC";

                using var cmd = new SqlCommand(query, conn);
                cmd.Parameters.AddWithValue("@OId", outletId);
                using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                {
                    logs.Add(new NotificationLogDto
                    {
                        LogId = (long)r["LogId"],
                        OutletId = (int)r["OutletId"],
                        Channel = r["Channel"].ToString()!,
                        Recipient = r["Recipient"].ToString()!,
                        Subject = r["Subject"] == DBNull.Value ? null : r["Subject"].ToString(),
                        MessageBody = r["MessageBody"].ToString()!,
                        Status = r["Status"].ToString()!,
                        ErrorMessage = r["ErrorMessage"] == DBNull.Value ? null : r["ErrorMessage"].ToString(),
                        ExternalMessageId = r["ExternalMessageId"] == DBNull.Value ? null : r["ExternalMessageId"].ToString(),
                        ReferenceType = r["ReferenceType"] == DBNull.Value ? null : r["ReferenceType"].ToString(),
                        ReferenceId = r["ReferenceId"] == DBNull.Value ? null : (int)r["ReferenceId"],
                        SentAt = (DateTime)r["SentAt"]
                    });
                }

                return ServiceResponse<List<NotificationLogDto>>.Ok(logs);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching notification logs for outlet {OutletId}", outletId);
                return ServiceResponse<List<NotificationLogDto>>.Fail("Failed to fetch logs: " + ex.Message);
            }
        }

        private async Task LogNotificationAsync(int outletId, string channel, string recipient, string? subject, string message, string status, string? error, string? msgId, string? refType, int? refId)
        {
            try
            {
                using var conn = _db.GetConnection();
                await conn.OpenAsync();

                var query = @"
                    INSERT INTO NotificationLogs (OutletId, Channel, Recipient, Subject, MessageBody, Status, ErrorMessage, ExternalMessageId, ReferenceType, ReferenceId, SentAt)
                    VALUES (@OId, @Ch, @Rec, @Sub, @Msg, @St, @Err, @ExtId, @RType, @RId, GETDATE())";

                using var cmd = new SqlCommand(query, conn);
                cmd.Parameters.AddWithValue("@OId", outletId);
                cmd.Parameters.AddWithValue("@Ch", channel);
                cmd.Parameters.AddWithValue("@Rec", recipient);
                cmd.Parameters.AddWithValue("@Sub", (object?)subject ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@Msg", message);
                cmd.Parameters.AddWithValue("@St", status);
                cmd.Parameters.AddWithValue("@Err", (object?)error ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@ExtId", (object?)msgId ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@RType", (object?)refType ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@RId", (object?)refId ?? DBNull.Value);

                await cmd.ExecuteNonQueryAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to write notification log");
            }
        }

        private static string CleanPhone(string phone)
        {
            if (string.IsNullOrWhiteSpace(phone)) return "";
            var digits = new string(phone.Where(char.IsDigit).ToArray());
            if (digits.Length == 10) return "91" + digits; // Standardize Indian 10-digit to E.164 without '+'
            return digits;
        }
    }
}
