using System.ComponentModel.DataAnnotations;

namespace SharvayaPetPooja.Models
{
    public class Employee
    {
        public int EmpId { get; set; }
        public int OutletId { get; set; }

        [Required(ErrorMessage = "Employee name is required")]
        [StringLength(100, MinimumLength = 2, ErrorMessage = "Name must be between 2 and 100 characters")]
        [Display(Name = "Full Name")]
        public string Name { get; set; } = "";

        [RegularExpression(@"^(\+91[\-\s]?)?[6-9]\d{9}$", ErrorMessage = "Please enter a valid 10-digit Indian mobile number")]
        [Display(Name = "Phone Number")]
        public string? Phone { get; set; }

        [EmailAddress(ErrorMessage = "Please enter a valid email address")]
        [StringLength(100, ErrorMessage = "Email cannot exceed 100 characters")]
        public string? Email { get; set; }

        [Display(Name = "Role")]
        public int? RoleId { get; set; }

        public string RoleName { get; set; } = "";

        [Required(ErrorMessage = "Monthly salary is required")]
        [Range(0, 1000000.00, ErrorMessage = "Salary must be between ₹0 and ₹10,00,000")]
        [DataType(DataType.Currency)]
        [Display(Name = "Monthly Salary (₹)")]
        public decimal Salary { get; set; }

        [DataType(DataType.Date)]
        [Display(Name = "Joining Date")]
        public DateTime? JoinDate { get; set; }

        [Display(Name = "Active Status")]
        public bool IsActive { get; set; } = true;
    }
}
