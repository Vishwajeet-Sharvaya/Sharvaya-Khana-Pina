using System.ComponentModel.DataAnnotations;

namespace SharvayaPetPooja.Models
{
    public class Customer
    {
        public int CustomerId { get; set; }
        public int OutletId { get; set; }

        [Required(ErrorMessage = "Customer name is required")]
        [StringLength(100, MinimumLength = 2, ErrorMessage = "Name must be between 2 and 100 characters")]
        [Display(Name = "Full Name")]
        public string Name { get; set; } = "";

        [RegularExpression(@"^(\+91[\-\s]?)?[6-9]\d{9}$", ErrorMessage = "Please enter a valid 10-digit Indian mobile number")]
        [Display(Name = "Phone Number")]
        public string? Phone { get; set; }

        [EmailAddress(ErrorMessage = "Please enter a valid email address")]
        [StringLength(100, ErrorMessage = "Email cannot exceed 100 characters")]
        public string? Email { get; set; }

        [DataType(DataType.Date)]
        [Display(Name = "Date of Birth")]
        public DateTime? DOB { get; set; }

        [DataType(DataType.Date)]
        [Display(Name = "Anniversary")]
        public DateTime? Anniversary { get; set; }

        [Display(Name = "Total Visits")]
        public int TotalVisits { get; set; }

        [Display(Name = "Total Spend")]
        [DataType(DataType.Currency)]
        public decimal TotalSpend { get; set; }

        [Display(Name = "Loyalty Points")]
        public decimal LoyaltyPoints { get; set; }

        public DateTime CreatedAt { get; set; }
    }
}
