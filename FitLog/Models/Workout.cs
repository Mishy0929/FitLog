using Google.Cloud.Firestore;

namespace FitLog.Models
{
    [FirestoreData]
    public class SetEntry
    {
        [FirestoreProperty] public int SetNo { get; set; }
        [FirestoreProperty] public int Reps { get; set; }      // 1 to 100
        [FirestoreProperty] public double Weight { get; set; } // 0 to 1000 kg
    }

    [FirestoreData]
    public class WorkoutExercise
    {
        [FirestoreProperty] public string ExerciseId { get; set; } = string.Empty;
        [FirestoreProperty] public string ExerciseName { get; set; } = string.Empty;
        [FirestoreProperty] public int OrderNo { get; set; }
        [FirestoreProperty] public List<SetEntry> Sets { get; set; } = new();
    }

    // A workout is stored as ONE Firestore document with its exercises and sets inside it,
    // so saving a workout and its sets is a single atomic write (no partial data).
    [FirestoreData]
    public class Workout
    {
        [FirestoreDocumentId] public string Id { get; set; } = string.Empty;
        [FirestoreProperty] public string UserId { get; set; } = string.Empty;
        [FirestoreProperty] public DateTime WorkoutDate { get; set; } = DateTime.UtcNow;   // stored in UTC
        [FirestoreProperty] public string Notes { get; set; } = string.Empty;
        [FirestoreProperty] public string AssignmentId { get; set; } = string.Empty;       // set when started from an assigned plan
        [FirestoreProperty] public string PlanId { get; set; } = string.Empty;
        [FirestoreProperty] public string PlanName { get; set; } = string.Empty;
        [FirestoreProperty] public List<WorkoutExercise> Exercises { get; set; } = new();
        [FirestoreProperty] public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}