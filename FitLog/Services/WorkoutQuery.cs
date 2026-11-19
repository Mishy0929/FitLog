using FitLog.Models;

namespace FitLog.Services
{
    public static class WorkoutQuery
    {
        // History: newest first, optional date range and exercise filters.
        public static List<Workout> Apply(IEnumerable<Workout> workouts, DateTime? from, DateTime? to, string? exerciseId)
        {
            var q = workouts.AsEnumerable();
            if (from.HasValue) q = q.Where(w => w.WorkoutDate.Date >= from.Value.Date);
            if (to.HasValue) q = q.Where(w => w.WorkoutDate.Date <= to.Value.Date);
            if (!string.IsNullOrEmpty(exerciseId)) q = q.Where(w => w.Exercises.Any(e => e.ExerciseId == exerciseId));
            return q.OrderByDescending(w => w.WorkoutDate).ThenByDescending(w => w.CreatedAt).ToList();
        }
    }
}