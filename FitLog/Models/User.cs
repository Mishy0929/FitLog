using System.ComponentModel.DataAnnotations;
using Google.Cloud.Firestore;

namespace FitLog.Models
{
    [FirestoreData]
    public class User
    {
        [FirestoreDocumentId] public string Id { get; set; } = string.Empty;
        [FirestoreProperty][Required][StringLength(100)] public string FullName { get; set; } = string.Empty;
        [FirestoreProperty][Required][EmailAddress] public string Email { get; set; } = string.Empty;
        [FirestoreProperty] public string Role { get; set; } = "User";
        [FirestoreProperty] public string? TrainerId { get; set; }
        [FirestoreProperty] public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // ----- Added for Profile -----
        [FirestoreProperty] public string? Phone { get; set; }
        [FirestoreProperty] public string? Bio { get; set; }
        [FirestoreProperty] public bool ProfileCompleted { get; set; }

        // client
        [FirestoreProperty] public string? Goal { get; set; }
        [FirestoreProperty] public string? FitnessLevel { get; set; }
        [FirestoreProperty] public double? HeightCm { get; set; }
        [FirestoreProperty] public double? WeightKg { get; set; }

        // trainer
        [FirestoreProperty] public string? Specialty { get; set; }
        [FirestoreProperty] public int? YearsExperience { get; set; }
        [FirestoreProperty] public string? Certifications { get; set; }
        [FirestoreProperty] public double? Rate { get; set; }
    }
}