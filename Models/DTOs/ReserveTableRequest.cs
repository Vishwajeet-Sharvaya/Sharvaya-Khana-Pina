using System.ComponentModel.DataAnnotations;

namespace SharvayaPetPooja.Models.DTOs
{
    public class ReserveTableRequest
    {
        [Required(ErrorMessage = "Table selection is required.")]
        public int TableId { get; set; }

        [Required(ErrorMessage = "Customer Name is required.")]
        [StringLength(100, MinimumLength = 2, ErrorMessage = "Customer Name must be between 2 and 100 characters.")]
        public string CustomerName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Mobile Phone number is required for booking confirmation.")]
        [RegularExpression(@"^[6-9]\d{9}$", ErrorMessage = "Please enter a valid 10-digit Indian mobile number (e.g. 9876543210).")]
        public string Phone { get; set; } = string.Empty;

        [Range(1, 100, ErrorMessage = "Guest count must be between 1 and 100.")]
        public int GuestCount { get; set; } = 2;

        [Range(0, 100000, ErrorMessage = "Advance booking deposit must be between ₹0 and ₹1,00,000.")]
        public decimal AdvanceAmount { get; set; } = 500;

        [Required(ErrorMessage = "Payment Mode is required.")]
        public string PaymentMode { get; set; } = "Cash";

        [StringLength(500, ErrorMessage = "Notes cannot exceed 500 characters.")]
        public string? Notes { get; set; }
    }
}
