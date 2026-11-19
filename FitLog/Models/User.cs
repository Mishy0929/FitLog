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

        // Member, Trainer or Admin (older accounts stored as "User" are read as Member)
        [FirestoreProperty] public string Role { get; set; } = "Member";
        [FirestoreProperty] public string? TrainerId { get; set; }          // for clients: the assigned trainer
        [FirestoreProperty] public bool IsActive { get; set; } = true;       // deactivated users cannot sign in (BRU-8)
        [FirestoreProperty] public bool MustChangePassword { get; set; }     // true for accounts created with a temporary password
        [FirestoreProperty] public bool RequestedTrainer { get; set; }       // trainer sign-up waiting for Admin approval

        [FirestoreProperty] public string Phone { get; set; } = string.Empty;
        [FirestoreProperty] public string Bio { get; set; } = string.Empty;
        [FirestoreProperty] public string Goal { get; set; } = string.Empty;
        [FirestoreProperty] public string Level { get; set; } = string.Empty;
        [FirestoreProperty] public double? HeightCm { get; set; }
        [FirestoreProperty] public double? WeightKg { get; set; }
        [FirestoreProperty] public string Specialization { get; set; } = string.Empty;
        [FirestoreProperty] public int? YearsExperience { get; set; }
        [FirestoreProperty] public string Certifications { get; set; } = string.Empty;

        [FirestoreProperty] public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        [FirestoreProperty] public DateTime? UpdatedAt { get; set; }
    }
}