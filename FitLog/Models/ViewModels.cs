namespace FitLog.Models
{
    // ----- workout form (posted from the Log / Edit screens) -----
    public class SetForm { public int? Reps { get; set; } public double? Weight { get; set; } }
    public class ExerciseForm { public string? ExerciseId { get; set; } public List<SetForm> Sets { get; set; } = new(); }
    public class WorkoutForm
    {
        public string? Id { get; set; }
        public DateTime WorkoutDate { get; set; } = DateTime.Today;
        public string? Notes { get; set; }
        public string? AssignmentId { get; set; }
        public string? PlanName { get; set; }
        public List<ExerciseForm> Exercises { get; set; } = new();
    }

    // ----- plan form -----
    public class PlanItemForm { public string? ExerciseId { get; set; } public int? TargetSets { get; set; } public int? TargetReps { get; set; } }
    public class PlanForm
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? Notes { get; set; }
        public List<PlanItemForm> Items { get; set; } = new();
    }

    // ----- exercise library form -----
    public class ExerciseFormModel
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? Category { get; set; }
        public string? Description { get; set; }
        public string? Level { get; set; }
        public string? Equipment { get; set; }
        public int? RecommendedSets { get; set; }
        public int? RepsMin { get; set; }
        public int? RepsMax { get; set; }
        public int? RestSeconds { get; set; }
        public string? Tips { get; set; }

        public string? StepsText { get; set; }   
    }
    // ----- screens -----
    public class HistoryViewModel
    {
        public List<Workout> Workouts { get; set; } = new();
        public List<Exercise> Exercises { get; set; } = new();
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }
        public string? ExerciseId { get; set; }
        public bool ReadOnly { get; set; }
        public string? ClientId { get; set; }       // set when a trainer views a client
        public string OwnerName { get; set; } = "";
        public string FormAction { get; set; } = "";
    }

    public class RecordsViewModel
    {
        public List<PersonalRecord> Records { get; set; } = new();
        public string OwnerName { get; set; } = "";
    }

    public class ChartViewModel
    {
        public List<Exercise> Exercises { get; set; } = new();
        public string? ExerciseId { get; set; }
        public int Days { get; set; } = 90;          // 30, 90, 365 or 0 (all time)
        public string Metric { get; set; } = "weight"; // weight or est1rm
        public List<string> LineLabels { get; set; } = new();
        public List<double> LineValues { get; set; } = new();
        public List<string> BarLabels { get; set; } = new();
        public List<double> BarValues { get; set; } = new();
        public string FormAction { get; set; } = "";
        public string OwnerName { get; set; } = "";
    }

    public class ClientRow { public User Client { get; set; } = new(); public DateTime? LastWorkout { get; set; } }

    public class ClientDetailViewModel
    {
        public User Client { get; set; } = new();
        public List<PlanAssignmentRow> Assignments { get; set; } = new();
        public int TotalWorkouts { get; set; }
        public DateTime? LastWorkout { get; set; }
    }

    public class PlanAssignmentRow
    {
        public PlanAssignment Assignment { get; set; } = new();
        public WorkoutPlan? Plan { get; set; }
        public List<Workout> Followed { get; set; } = new();   // workouts logged from this assignment
    }

    public class PlanListRow { public WorkoutPlan Plan { get; set; } = new(); public int AssignedCount { get; set; } }


}