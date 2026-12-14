namespace SharvayaPetPooja.Models.ViewModels
{
    public class ReceiptViewModel
    {
        public Order Order { get; set; } = new();
        public string OutletName { get; set; } = "SharvayaPetPooja";
        public string? Address { get; set; }
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public string? GSTNumber { get; set; }
        public string CashierName { get; set; } = "Staff";
    }
}
