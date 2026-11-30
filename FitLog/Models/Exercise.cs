using System.ComponentModel.DataAnnotations;
using Google.Cloud.Firestore;

namespace FitLog.Models
{
    [FirestoreData]
    public class Exercise
    {
        [FirestoreDocumentId] public string Id { get; set; } = string.Empty;
        [FirestoreProperty][Required][StringLength(50, MinimumLength = 3)] public string Name { get; set; } = string.Empty;
        [FirestoreProperty][Required][StringLength(50)] public string Category { get; set; } = string.Empty;
        [FirestoreProperty][StringLength(200)] public string Description { get; set; } = string.Empty;
        [FirestoreProperty] public string Level { get; set; } = "Beginner";        // Beginner, Intermediate, Advanced
        [FirestoreProperty] public string Equipment { get; set; } = "Bodyweight";
        [FirestoreProperty] public string Unit { get; set; } = "kg";
        [FirestoreProperty] public bool IsActive { get; set; } = true;             // deactivated, never deleted (data rules)
        [FirestoreProperty] public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Recommended training (0 sets means "no recommendation")
        [FirestoreProperty] public int RecommendedSets { get; set; }
        [FirestoreProperty] public int RepsMin { get; set; }
        [FirestoreProperty] public int RepsMax { get; set; }
        [FirestoreProperty] public int RestSeconds { get; set; }

        [FirestoreProperty] public List<string> Steps { get; set; } = new();
        [FirestoreProperty] public string Tips { get; set; } = string.Empty;
    }
}