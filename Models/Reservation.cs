using System.ComponentModel.DataAnnotations;

namespace SharvayaPetPooja.Models
{
    public class Reservation
    {
        public int ResvId { get; set; }
        public int OutletId { get; set; }

        [Required(ErrorMessage = "Guest / Customer name is required")]
        [StringLength(100, MinimumLength = 2, ErrorMessage = "Name must be between 2 and 100 characters")]
        [Display(Name = "Guest Name")]
        public string CustomerName { get; set; } = "";

        [RegularExpression(@"^(\+91[\-\s]?)?[6-9]\d{9}$", ErrorMessage = "Please enter a valid 10-digit Indian mobile number")]
        [Display(Name = "Phone Number")]
        public string? Phone { get; set; }

        [Required(ErrorMessage = "Guest count is required")]
        [Range(1, 100, ErrorMessage = "Guest count must be between 1 and 100")]
        [Display(Name = "Number of Guests")]
        public int GuestCount { get; set; } = 2;

        [Display(Name = "Assigned Table")]
        public int? TableId { get; set; }

        public string? TableNumber { get; set; }

        [Required(ErrorMessage = "Reservation date is required")]
        [DataType(DataType.Date)]
        [Display(Name = "Reservation Date")]
        public DateTime ResvDate { get; set; } = DateTime.Today;

        [Required(ErrorMessage = "Reservation time is required")]
        [Display(Name = "Reservation Time")]
        public TimeSpan ResvTime { get; set; } = DateTime.Now.TimeOfDay;

        [Required(ErrorMessage = "Status is required")]
        public string Status { get; set; } = "Confirmed";

        [StringLength(500, ErrorMessage = "Special notes cannot exceed 500 characters")]
        [Display(Name = "Notes / Special Requests")]
        public string? Notes { get; set; }

        public DateTime CreatedAt { get; set; }
    }
}
