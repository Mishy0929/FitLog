namespace FitLog.Models
{
    public class AdminCreateForm
    {
        public string? FullName { get; set; }
        public string? Email { get; set; }
        public string? Role { get; set; } = "Member";
        public string? TrainerId { get; set; }
    }

    public class AdminIndexModel
    {
        public List<User> Users { get; set; } = new();
        public List<User> Trainers { get; set; } = new();
        public Dictionary<string, string> TrainerNames { get; set; } = new();
        public string? Role { get; set; }
        public string? Q { get; set; }
        public string SelfId { get; set; } = "";
    }
}