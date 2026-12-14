namespace SharvayaPetPooja.Models.ViewModels
{
    public class DashboardViewModel
    {
        public decimal TodayRevenue { get; set; }
        public int TodayOrders { get; set; }
        public int ActiveTables { get; set; }
        public int TotalTables { get; set; }
        public int PendingKOTs { get; set; }
        public int TotalCustomers { get; set; }
        public int TodayReservations { get; set; }
        public List<TopMenuItem> TopItems { get; set; } = new();
        public List<Order> RecentOrders { get; set; } = new();
        public List<RawMaterial> LowStockItems { get; set; } = new();
    }

    public class TopMenuItem
    {
        public string ItemName { get; set; } = "";
        public int TotalQuantity { get; set; }
        public decimal TotalRevenue { get; set; }
    }
}
