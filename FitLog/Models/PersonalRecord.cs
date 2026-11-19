using Google.Cloud.Firestore;

namespace FitLog.Models
{
    [FirestoreData]
    public class PersonalRecord
    {
        [FirestoreDocumentId] public string Id { get; set; } = string.Empty;
        [FirestoreProperty] public string UserId { get; set; } = string.Empty;
        [FirestoreProperty] public string ExerciseId { get; set; } = string.Empty;
        [FirestoreProperty] public string ExerciseName { get; set; } = string.Empty;
        [FirestoreProperty] public string RecordType { get; set; } = "MaxWeight";  // MaxWeight or Est1RM
        [FirestoreProperty] public double Value { get; set; }
        [FirestoreProperty] public double Weight { get; set; }
        [FirestoreProperty] public int Reps { get; set; }
        [FirestoreProperty] public string WorkoutId { get; set; } = string.Empty;
        [FirestoreProperty] public int SetNo { get; set; }
        [FirestoreProperty] public DateTime AchievedOn { get; set; } = DateTime.UtcNow;
    }
}