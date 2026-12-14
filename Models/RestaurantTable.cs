namespace SharvayaPetPooja.Models
{
    public class RestaurantTable
    {
        public int TableId { get; set; }
        public int AreaId { get; set; }
        public string AreaName { get; set; } = "";
        public string TableNumber { get; set; } = "";
        public int Capacity { get; set; } = 4;
        public string Status { get; set; } = "Free"; // Free / Occupied / Reserved / Cleaning
        public string? QRCode { get; set; }
        public int? ActiveOrderId { get; set; }
        public decimal? ActiveOrderTotal { get; set; }
        public string? ActiveCustomerName { get; set; }
    }
}
