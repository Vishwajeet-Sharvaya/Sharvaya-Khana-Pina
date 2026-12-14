using System.ComponentModel.DataAnnotations;

namespace SharvayaPetPooja.Models
{
    public class RawMaterial
    {
        public int MaterialId { get; set; }
        public int OutletId { get; set; }

        [Required(ErrorMessage = "Material name is required")]
        [StringLength(150, MinimumLength = 2, ErrorMessage = "Name must be between 2 and 150 characters")]
        [Display(Name = "Material Name")]
        public string Name { get; set; } = "";

        [Required(ErrorMessage = "Measurement unit is required")]
        [StringLength(20, ErrorMessage = "Unit cannot exceed 20 characters")]
        [Display(Name = "Unit")]
        public string Unit { get; set; } = "kg";

        [Required(ErrorMessage = "Current stock quantity is required")]
        [Range(0, 1000000.00, ErrorMessage = "Stock must be a positive number")]
        [Display(Name = "Current Stock")]
        public decimal CurrentStock { get; set; }

        [Required(ErrorMessage = "Reorder warning level is required")]
        [Range(0, 1000000.00, ErrorMessage = "Reorder level must be a positive number")]
        [Display(Name = "Reorder Level")]
        public decimal ReorderLevel { get; set; }

        [Required(ErrorMessage = "Cost per unit is required")]
        [Range(0, 500000.00, ErrorMessage = "Cost per unit must be between ₹0 and ₹5,00,000")]
        [DataType(DataType.Currency)]
        [Display(Name = "Cost Per Unit (₹)")]
        public decimal CostPerUnit { get; set; }

        [StringLength(40, ErrorMessage = "Product code cannot exceed 40 characters")]
        [Display(Name = "Product Code / SKU")]
        public string? ProductCode { get; set; }

        [StringLength(60, ErrorMessage = "Category cannot exceed 60 characters")]
        [Display(Name = "Product Category")]
        public string Category { get; set; } = "Kitchen Pantry";

        [StringLength(30, ErrorMessage = "HSN code cannot exceed 30 characters")]
        [Display(Name = "HSN / Barcode")]
        public string? HsnCode { get; set; }

        [Display(Name = "Active")]
        public bool IsActive { get; set; } = true;

        public bool IsLowStock => CurrentStock <= ReorderLevel;
        public decimal StockValue => CurrentStock * CostPerUnit;
    }
}
