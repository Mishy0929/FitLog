
using System;
using System.ComponentModel.DataAnnotations;
using Google.Cloud.Firestore;

namespace FitLog.Models
{
    [FirestoreData]
    public class Exercise
    {
        [FirestoreDocumentId]
        public string Id { get; set; } = string.Empty;

        [FirestoreProperty]
        [Required]
        [StringLength(50, MinimumLength = 3)]
        [Display(Name = "Exercise Name")]
        public string Name { get; set; } = string.Empty;

        [FirestoreProperty]
        [StringLength(500)]
        public string Description { get; set; } = string.Empty;

        [FirestoreProperty]
        [StringLength(50)]
        public string Category { get; set; } = string.Empty;

        [FirestoreProperty]
        [StringLength(30)]
        public string Unit { get; set; } = "kg";

        [FirestoreProperty]
        public string MuscleGroups { get; set; } = string.Empty;

        [FirestoreProperty]
        [Range(1, 10)]
        public int RecommendedSets { get; set; } = 3;

        [FirestoreProperty]
        public string RecommendedReps { get; set; } = "10-12";

        [FirestoreProperty]
        [Range(0, 600)]
        public int RestSeconds { get; set; } = 60;

        [FirestoreProperty]
        public string DifficultyLevel { get; set; } = "Beginner";

        [FirestoreProperty]
        public string Equipment { get; set; } = "None";

        [FirestoreProperty]
        public string Instructions { get; set; } = string.Empty;

        [FirestoreProperty]
        public string RecommendedWorkout { get; set; } = string.Empty;

        [FirestoreProperty]
        public string Tips { get; set; } = string.Empty;

        [FirestoreProperty]
        [StringLength(20)]
        public string Level { get; set; } = "Beginner";

        [FirestoreProperty]
        public bool IsActive { get; set; } = true;

        [FirestoreProperty]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
