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
        [FirestoreProperty] public string Role { get; set; } = "User"; // User, Trainer
        [FirestoreProperty] public string? TrainerId { get; set; }
        [FirestoreProperty] public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}