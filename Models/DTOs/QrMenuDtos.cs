using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace SharvayaPetPooja.Models.DTOs
{
    public class QrTableAdminDto
    {
        public int TableId { get; set; }
        public string TableNumber { get; set; } = string.Empty;
        public string TableStatus { get; set; } = "Free";
        public bool IsDineInBlocked =>
            string.Equals(TableStatus, "Reserved", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(TableStatus, "Cleaning", StringComparison.OrdinalIgnoreCase);
        public string AreaName { get; set; } = string.Empty;
        public int Capacity { get; set; }
        public long? QrId { get; set; }
        public int TokenVersion { get; set; }
        public bool IsQrActive { get; set; }
        public string? QrToken { get; set; }
        public string? QrUrl { get; set; }
        public DateTime? CreatedAt { get; set; }
        public int TotalQrOrdersCount { get; set; }
    }

    public class QrGuestMenuViewModel
    {
        public int OutletId { get; set; }
        public string OutletName { get; set; } = string.Empty;
        public string? OutletAddress { get; set; }
        public string? OutletPhone { get; set; }
        public int TableId { get; set; }
        public string TableNumber { get; set; } = string.Empty;
        public string TableStatus { get; set; } = "Free";
        public bool IsDineInBlocked =>
            string.Equals(TableStatus, "Reserved", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(TableStatus, "Cleaning", StringComparison.OrdinalIgnoreCase);
        public string AreaName { get; set; } = string.Empty;
        public string QrToken { get; set; } = string.Empty;
        public List<Category> Categories { get; set; } = new();
        public List<MenuItem> MenuItems { get; set; } = new();
        public List<QrOrderRequestDto> RecentTableRequests { get; set; } = new();
    }

    public class QrPlaceOrderRequest
    {
        [Required]
        public string Token { get; set; } = string.Empty;

        public Guid IdempotencyKey { get; set; } = Guid.NewGuid();
        public string? CustomerName { get; set; }
        public string? CustomerPhone { get; set; }
        public string OrderType { get; set; } = "DineIn"; // 'DineIn' or 'Takeaway'
        public string PaymentMethod { get; set; } = "Counter"; // 'Counter' or 'Online'
        public string? Notes { get; set; }

        [Required, MinLength(1)]
        public List<QrCartItemDto> Items { get; set; } = new();
    }

    public class QrCartItemDto
    {
        [Required]
        public int ItemId { get; set; }

        [Range(1, 100)]
        public int Quantity { get; set; }
    }

    public class QrOrderLineSnapshot
    {
        public int ItemId { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal TaxRate { get; set; }
    }

    public class QrOrderRequestDto
    {
        public long QrRequestId { get; set; }
        public int OutletId { get; set; }
        public int TableId { get; set; }
        public string TableNumber { get; set; } = string.Empty;
        public string? CustomerName { get; set; }
        public string? CustomerPhone { get; set; }
        public string OrderType { get; set; } = "DineIn";
        public string PaymentMethod { get; set; } = "Counter";
        public string PaymentStatus { get; set; } = "Pending";
        public string RequestStatus { get; set; } = "PendingConfirmation"; // PendingConfirmation, Confirmed, Rejected
        public decimal SubTotal { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal TotalAmount { get; set; }
        public string? Notes { get; set; }
        public int? OrderId { get; set; }
        public string? OrderNumber { get; set; }
        public string? KitchenStatus { get; set; }
        public DateTime CreatedAt { get; set; }
        public List<QrOrderLineSnapshot> Items { get; set; } = new();
    }

    public class QrDesignSettingsDto
    {
        public string FgColor { get; set; } = "#0F766E";
        public string BgColor { get; set; } = "#FFFFFF";
        public string CardBgColor { get; set; } = "#FFFFFF";
        public string CardTextColor { get; set; } = "#0F172A";
        public string DotStyle { get; set; } = "rounded"; // square, rounded, dots, diamond, bars
        public string EyeStyle { get; set; } = "rounded"; // square, rounded, circle
        public string QrLayoutStyle { get; set; } = "default"; // default, company_banner, circular, scan_ribbon, minimal_tent
        public int QrSize { get; set; } = 160; // 120 to 220
        public string CardRadius { get; set; } = "16px"; // 4px, 16px, 28px
        public string FrameStyle { get; set; } = "solid"; // solid, dashed, double, minimal
        public string HeaderTitle { get; set; } = "Sharvaya Khana Pina";
        public string Slogan { get; set; } = "Enjoy Every Bite";
        public string CallToAction { get; set; } = "Scan to View Menu & Order";
        public bool ShowCenterBadge { get; set; } = true;
        public string CenterBadgeText { get; set; } = "SKP";
        public string? LogoImageUrl { get; set; }
    }
}
