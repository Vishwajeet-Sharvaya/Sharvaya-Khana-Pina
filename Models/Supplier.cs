namespace SharvayaPetPooja.Models
{
    public class Supplier
    {
        public int SupplierId { get; set; }
        public int OutletId { get; set; }
        public string Name { get; set; } = "";
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public string? GSTNumber { get; set; }
        public string? Address { get; set; }
    }
}
