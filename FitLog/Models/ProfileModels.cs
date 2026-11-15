using System.ComponentModel.DataAnnotations;

namespace FitLog.Models
{
    public class ClientHomeViewModel
    {
        public User Me { get; set; } = new();
        public User? Trainer { get; set; }
        public DashboardViewModel Stats { get; set; } = new();
        public List<TrainerRequest> PendingRequests { get; set; } = new();
    }

    public class TrainerHomeViewModel
    {
        public User Me { get; set; } = new();
        public List<User> Clients { get; set; } = new();
        public List<TrainerRequest> PendingRequests { get; set; } = new();
    }

    public class ProfileFormViewModel
    {
        public string Role { get; set; } = "User";
        public string Email { get; set; } = "";
        public bool IsNew { get; set; }

        [Required, StringLength(80, MinimumLength = 2)]
        [Display(Name = "Full name")]
        public string FullName { get; set; } = "";

        [Phone, StringLength(25)]
        public string? Phone { get; set; }

        [StringLength(300)]
        public string? Bio { get; set; }

        // Client
        [Display(Name = "Fitness goal")]
        public string? Goal { get; set; }

        [Display(Name = "Fitness level")]
        public string? FitnessLevel { get; set; }

        [Range(100, 250), Display(Name = "Height (cm)")]
        public double? HeightCm { get; set; }

        [Range(20, 400), Display(Name = "Weight (kg)")]
        public double? WeightKg { get; set; }

        // Trainer
        public string? Specialty { get; set; }

        [Range(0, 60), Display(Name = "Years of experience")]
        public int? YearsExperience { get; set; }

        [StringLength(200)]
        public string? Certifications { get; set; }

        [Range(0, 100000), Display(Name = "Rate per session")]
        public double? Rate { get; set; }
    }

    public class DeleteAccountViewModel
    {
        [Required(ErrorMessage = "Type DELETE to confirm.")]
        public string Confirm { get; set; } = "";
    }
}