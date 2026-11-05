namespace FitLog.Models
{
    public class DashboardViewModel
    {
        public int TotalWorkouts { get; set; }
        public int TotalExercisesLogged { get; set; }
        public double AverageWeight { get; set; }
        public List<WorkoutLog> RecentWorkouts { get; set; } = new();
        public List<PersonalRecord> PersonalRecords { get; set; } = new();
        public string MostFrequentExercise { get; set; } = string.Empty;
    }
}