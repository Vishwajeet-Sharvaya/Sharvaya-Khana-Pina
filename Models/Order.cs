namespace SharvayaPetPooja.Models
{
    public class Order
    {
        public int OrderId { get; set; }
        public int CompanyId { get; set; } = 1;
        public int OutletId { get; set; }
        public string FinYear { get; set; } = string.Empty;
        public string OrderNumber { get; set; } = string.Empty;
        public int? TableId { get; set; }
        public string? TableNumber { get; set; }
        public int UserId { get; set; }
        public string? WaiterName { get; set; }
        public string OrderType { get; set; } = "DineIn";
        public string Status { get; set; } = "Open";
        public decimal SubTotal { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal TotalAmount { get; set; }
        public string? PaymentMode { get; set; }
        public string? CustomerName { get; set; }
        public string? CustomerPhone { get; set; }
        public string? Notes { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? ClosedAt { get; set; }
        public List<OrderItem> Items { get; set; } = new();
    }
}
