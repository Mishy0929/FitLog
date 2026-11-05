using System.ComponentModel.DataAnnotations;
using Google.Cloud.Firestore;

namespace FitLog.Models
{
    [FirestoreData]
    public class PersonalRecord
    {
        [FirestoreDocumentId] public string Id { get; set; } = string.Empty;
        [FirestoreProperty] public string UserId { get; set; } = string.Empty;
        [FirestoreProperty] public string ExerciseId { get; set; } = string.Empty;
        [FirestoreProperty][Display(Name = "Max Weight")] public double MaxWeight { get; set; }
        [FirestoreProperty][Display(Name = "Max Reps")] public int MaxReps { get; set; }
        [FirestoreProperty][Display(Name = "Date Achieved")] public DateTime DateAchieved { get; set; } = DateTime.UtcNow;

        public Exercise? Exercise { get; set; } // filled in by code, not stored
    }
}