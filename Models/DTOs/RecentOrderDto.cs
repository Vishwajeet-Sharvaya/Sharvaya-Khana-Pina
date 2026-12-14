namespace SharvayaPetPooja.Models.DTOs
{
    public class RecentOrderDto
    {
        public int OrderId { get; set; }
        public int CompanyId { get; set; } = 1;
        public string FinYear { get; set; } = string.Empty;
        public string OrderNumber { get; set; } = string.Empty;
        public string OrderType { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string TotalAmount { get; set; } = string.Empty;
        public string PaymentMode { get; set; } = string.Empty;
        public string CustomerName { get; set; } = string.Empty;
        public string TimeAgo { get; set; } = string.Empty;
        public string CreatedAt { get; set; } = string.Empty;
        public string TableNumber { get; set; } = string.Empty;
        public int ItemCount { get; set; }
        public string ItemsSummary { get; set; } = string.Empty;
    }
}
