using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace SharvayaPetPooja.Models.DTOs
{
    public class PlaceOrderRequest
    {
        public int? TableId { get; set; }

        [Required(ErrorMessage = "Order Type is required.")]
        public string OrderType { get; set; } = "DineIn";

        [Required(ErrorMessage = "Payment Mode is required.")]
        public string PaymentMode { get; set; } = "Cash";

        public bool SendKotOnly { get; set; } = true;

        [StringLength(100, ErrorMessage = "Customer name cannot exceed 100 characters.")]
        public string? CustomerName { get; set; }

        [RegularExpression(@"^([6-9]\d{9})?$", ErrorMessage = "Phone must be a valid 10-digit mobile number.")]
        public string? CustomerPhone { get; set; }

        [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
        [StringLength(100, ErrorMessage = "Email cannot exceed 100 characters.")]
        public string? CustomerEmail { get; set; }

        [StringLength(500, ErrorMessage = "Order notes cannot exceed 500 characters.")]
        public string? Notes { get; set; }

        [Required(ErrorMessage = "Order must contain at least one item.")]
        [MinLength(1, ErrorMessage = "At least one menu item must be added.")]
        public List<OrderItemRequest> Items { get; set; } = new();
    }

    public class AddOrderItemsRequest
    {
        [Required]
        public int OrderId { get; set; }

        [StringLength(500)]
        public string? Notes { get; set; }

        [Required(ErrorMessage = "Select at least one extra item to send to kitchen.")]
        [MinLength(1, ErrorMessage = "Select at least one extra item to send to kitchen.")]
        public List<OrderItemRequest> Items { get; set; } = new();
    }

    public class SettleOrderRequest
    {
        [Required]
        public int OrderId { get; set; }

        [Required(ErrorMessage = "Payment mode is required.")]
        public string PaymentMode { get; set; } = "Cash";

        [Range(0, 100000.00, ErrorMessage = "Discount cannot be negative.")]
        public decimal DiscountAmount { get; set; } = 0;

        [StringLength(100)]
        public string? CustomerName { get; set; }

        [RegularExpression(@"^([6-9]\d{9})?$", ErrorMessage = "Phone must be a valid 10-digit mobile number.")]
        public string? CustomerPhone { get; set; }

        [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
        [StringLength(100)]
        public string? CustomerEmail { get; set; }
    }

    public class OrderItemRequest
    {
        [Required]
        public int ItemId { get; set; }

        public string? ItemName { get; set; }

        [Range(1, 100, ErrorMessage = "Quantity must be between 1 and 100.")]
        public int Quantity { get; set; }

        [Range(0.00, 100000.00, ErrorMessage = "Unit price must be non-negative.")]
        public decimal UnitPrice { get; set; }

        [StringLength(250, ErrorMessage = "Item note cannot exceed 250 characters.")]
        public string? Notes { get; set; }
    }
}
