using Google.Cloud.Firestore;

namespace FitLog.Models
{
    [FirestoreData]
    public class PlanExercise
    {
        [FirestoreProperty] public string ExerciseId { get; set; } = string.Empty;
        [FirestoreProperty] public string ExerciseName { get; set; } = string.Empty;
        [FirestoreProperty] public int TargetSets { get; set; }
        [FirestoreProperty] public int TargetReps { get; set; }
    }

    [FirestoreData]
    public class WorkoutPlan
    {
        [FirestoreDocumentId] public string Id { get; set; } = string.Empty;
        [FirestoreProperty] public string TrainerId { get; set; } = string.Empty;
        [FirestoreProperty] public string Name { get; set; } = string.Empty;
        [FirestoreProperty] public string Notes { get; set; } = string.Empty;
        [FirestoreProperty] public List<PlanExercise> Exercises { get; set; } = new();
        [FirestoreProperty] public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    [FirestoreData]
    public class PlanAssignment
    {
        [FirestoreDocumentId] public string Id { get; set; } = string.Empty;
        [FirestoreProperty] public string PlanId { get; set; } = string.Empty;
        [FirestoreProperty] public string PlanName { get; set; } = string.Empty;
        [FirestoreProperty] public string TrainerId { get; set; } = string.Empty;
        [FirestoreProperty] public string ClientId { get; set; } = string.Empty;
        [FirestoreProperty] public DateTime AssignedOn { get; set; } = DateTime.UtcNow;
    }
}