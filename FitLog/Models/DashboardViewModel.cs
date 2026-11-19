namespace FitLog.Models
{
    public class DashboardViewModel
    {
        public string Role { get; set; } = "Member";
        public string Name { get; set; } = "";
        public int TotalWorkouts { get; set; }
        public DateTime? LastWorkout { get; set; }
        public int RecordCount { get; set; }
        public int AssignedPlans { get; set; }
        public int ClientCount { get; set; }
        public int PlanCount { get; set; }
        public int PendingTrainers { get; set; }
        public bool TrainerApplicationPending { get; set; }
    }
}