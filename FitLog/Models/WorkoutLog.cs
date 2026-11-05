using System.ComponentModel.DataAnnotations;
using Google.Cloud.Firestore;

namespace FitLog.Models
{
    [FirestoreData]
    public class WorkoutLog
    {
        [FirestoreDocumentId] public string Id { get; set; } = string.Empty;
        [FirestoreProperty] public string UserId { get; set; } = string.Empty;
        [FirestoreProperty] public string ExerciseId { get; set; } = string.Empty;
        [FirestoreProperty][Required][Range(1, 100)] public int Reps { get; set; }
        [FirestoreProperty]
        [Required]
        [Range(0.1, 500)]
        [DisplayFormat(DataFormatString = "{0:F1}")]
        public double Weight { get; set; }
        [FirestoreProperty][StringLength(200)] public string Notes { get; set; } = string.Empty;
        [FirestoreProperty][Display(Name = "Workout Date")] public DateTime WorkoutDate { get; set; } = DateTime.UtcNow;
        [FirestoreProperty] public DateTime LoggedAt { get; set; } = DateTime.UtcNow;

        public Exercise? Exercise { get; set; } // filled in by code, not stored
    }
}