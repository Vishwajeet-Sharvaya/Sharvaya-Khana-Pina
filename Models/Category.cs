namespace SharvayaPetPooja.Models
{
    public class Category
    {
        public int CategoryId { get; set; }
        public int OutletId { get; set; }
        public string Name { get; set; } = "";
        public int DisplayOrder { get; set; }
        public bool IsActive { get; set; } = true;
    }
}
