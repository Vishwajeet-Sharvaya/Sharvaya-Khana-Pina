using System.ComponentModel.DataAnnotations;

namespace SharvayaPetPooja.Models.ViewModels
{
    public class LoginViewModel
    {
        [Required(ErrorMessage = "Please enter your Email or Username")]
        [Display(Name = "Email or Username")]
        public string Email { get; set; } = "";

        [Required(ErrorMessage = "Please enter your password")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = "";

        public bool RememberMe { get; set; } = false;
        public int? SelectedCompanyId { get; set; }
        public List<(int CompanyId, string CompanyName)> Companies { get; set; } = new();
        public string? ReturnUrl { get; set; }
        public string? ErrorMessage { get; set; }
    }
}
