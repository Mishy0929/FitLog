using Google.Cloud.Firestore;

namespace FitLog.Models
{
    [FirestoreData]
    public class TrainerRequest
    {
        [FirestoreDocumentId] public string Id { get; set; } = string.Empty;
        [FirestoreProperty] public string ClientId { get; set; } = string.Empty;
        [FirestoreProperty] public string TrainerId { get; set; } = string.Empty;
        [FirestoreProperty] public string InitiatedBy { get; set; } = "Client";   // "Client" or "Trainer"
        [FirestoreProperty] public string Status { get; set; } = "Pending";       // Pending, Accepted or Declined
        [FirestoreProperty] public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // filled in by FirebaseService.GetRequestsForAsync, not stored in Firestore
        public User? Client { get; set; }
        public User? Trainer { get; set; }
    }
}