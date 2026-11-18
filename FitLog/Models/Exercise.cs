using System.ComponentModel.DataAnnotations;
using Google.Cloud.Firestore;
using System.ComponentModel.DataAnnotations;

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
        [FirestoreProperty][StringLength(200)] public string Description { get; set; } = string.Empty;
        [FirestoreProperty][StringLength(50)] public string Category { get; set; } = string.Empty;
        [FirestoreProperty][StringLength(30)] public string Unit { get; set; } = "kg";

        [FirestoreProperty]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
