using System.ComponentModel.DataAnnotations;

namespace SharvayaPetPooja.Models
{
    public class MenuItem
    {
        public int ItemId { get; set; }

        [Required(ErrorMessage = "Please select a category")]
        [Range(1, int.MaxValue, ErrorMessage = "Please select a valid category")]
        [Display(Name = "Category")]
        public int CategoryId { get; set; }

        public string CategoryName { get; set; } = "";

        [Required(ErrorMessage = "Dish/Item name is required")]
        [StringLength(100, MinimumLength = 2, ErrorMessage = "Item name must be between 2 and 100 characters")]
        [Display(Name = "Item Name")]
        public string Name { get; set; } = "";

        [StringLength(500, ErrorMessage = "Description cannot exceed 500 characters")]
        public string? Description { get; set; }

        [Required(ErrorMessage = "Price is required")]
        [Range(0.01, 100000.00, ErrorMessage = "Price must be between ₹0.01 and ₹1,00,000")]
        [DataType(DataType.Currency)]
        public decimal Price { get; set; }

        [Required(ErrorMessage = "Tax rate is required")]
        [Range(0, 28.00, ErrorMessage = "Tax rate must be between 0% and 28%")]
        [Display(Name = "Tax Rate (%)")]
        public decimal TaxRate { get; set; } = 5;

        public string? ImageUrl { get; set; }

        [Display(Name = "Vegetarian")]
        public bool IsVeg { get; set; } = true;

        [Display(Name = "Available for ordering")]
        public bool IsAvailable { get; set; } = true;

        [StringLength(20, ErrorMessage = "Short code cannot exceed 20 characters")]
        [RegularExpression(@"^[a-zA-Z0-9\-_]*$", ErrorMessage = "Short code must be alphanumeric")]
        [Display(Name = "Short Code")]
        public string? ShortCode { get; set; }
    }
}
