using System.ComponentModel.DataAnnotations;

namespace FitLog.Models
{
    public class LoginForm
    {
        [Required(ErrorMessage = "Email is required.")]
        [EmailAddress(ErrorMessage = "Enter a valid email address.")]
        public string? Email { get; set; }

        [Required(ErrorMessage = "Password is required.")]
        public string? Password { get; set; }
    }

    public class RegisterForm
    {
        [Required(ErrorMessage = "Full name is required.")]
        [StringLength(100, MinimumLength = 2, ErrorMessage = "Full name must be 2 to 100 characters.")]
        public string? FullName { get; set; }

        [Required(ErrorMessage = "Email is required.")]
        [EmailAddress(ErrorMessage = "Enter a valid email address.")]
        public string? Email { get; set; }

        [Required(ErrorMessage = "Password is required.")]
        public string? Password { get; set; }

        [Required(ErrorMessage = "Please confirm your password.")]
        [Compare("Password", ErrorMessage = "Passwords do not match.")]
        public string? ConfirmPassword { get; set; }

        public bool ApplyAsTrainer { get; set; }
    }

    public class ChangePasswordForm
    {
        [Required(ErrorMessage = "Enter your current password.")]
        public string? CurrentPassword { get; set; }

        [Required(ErrorMessage = "Enter a new password.")]
        public string? NewPassword { get; set; }

        [Required(ErrorMessage = "Please confirm the new password.")]
        [Compare("NewPassword", ErrorMessage = "Passwords do not match.")]
        public string? ConfirmPassword { get; set; }
    }

    public class ProfileForm
    {
        public string? FullName { get; set; }
        public string? Email { get; set; }
        public string? Phone { get; set; }
        public string? Bio { get; set; }
        public string? Goal { get; set; }
        public string? Level { get; set; }
        public double? HeightCm { get; set; }
        public double? WeightKg { get; set; }
        public string? Specialization { get; set; }
        public int? YearsExperience { get; set; }
        public string? Certifications { get; set; }
    }

    public class TrainerPageModel
    {
        public User? Trainer { get; set; }
        public List<User> Trainers { get; set; } = new();
        public List<TrainerRequest> Requests { get; set; } = new();
        public bool Applied { get; set; }
    }
}