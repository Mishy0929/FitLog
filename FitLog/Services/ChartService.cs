using FitLog.Models;

namespace FitLog.Services
{
    public static class ChartService
    {
        public static DateTime? Cutoff(int days, DateTime now) => days <= 0 ? null : now.Date.AddDays(-days);

        public static DateTime WeekStart(DateTime date)
        {
            int diff = (7 + (int)date.DayOfWeek - (int)DayOfWeek.Monday) % 7; // weeks start on Monday
            return date.Date.AddDays(-diff);
        }

        // Best lift per date for one exercise (best weight, or best estimated 1RM).
        public static (List<string> Labels, List<double> Values) BestLiftSeries(
            IEnumerable<Workout> workouts, string exerciseId, string metric, int days, DateTime now)
        {
            var cutoff = Cutoff(days, now);
            var points = new SortedDictionary<DateTime, double>();

            foreach (var w in workouts)
            {
                if (cutoff.HasValue && w.WorkoutDate.Date < cutoff.Value) continue;
                foreach (var ex in w.Exercises.Where(e => e.ExerciseId == exerciseId))
                    foreach (var s in ex.Sets)
                    {
                        var v = metric == "est1rm" ? PersonalRecordService.EstimateOneRepMax(s.Weight, s.Reps) : s.Weight;
                        if (v <= 0) continue;
                        var day = w.WorkoutDate.Date;
                        points[day] = points.TryGetValue(day, out var cur) ? Math.Max(cur, v) : v;
                    }
            }

            return (points.Keys.Select(d => d.ToString("yyyy-MM-dd")).ToList(),
                    points.Values.Select(v => Math.Round(v, 1)).ToList());
        }

        // Total volume (sets x reps x weight) per week.
        public static (List<string> Labels, List<double> Values) WeeklyVolume(
            IEnumerable<Workout> workouts, int days, DateTime now)
        {
            var cutoff = Cutoff(days, now);
            var weeks = new SortedDictionary<DateTime, double>();

            foreach (var w in workouts)
            {
                if (cutoff.HasValue && w.WorkoutDate.Date < cutoff.Value) continue;
                var start = WeekStart(w.WorkoutDate);
                double volume = w.Exercises.SelectMany(e => e.Sets).Sum(s => s.Reps * s.Weight);
                weeks[start] = weeks.TryGetValue(start, out var cur) ? cur + volume : volume;
            }

            return (weeks.Keys.Select(d => d.ToString("yyyy-MM-dd")).ToList(),
                    weeks.Values.Select(v => Math.Round(v, 1)).ToList());
        }
    }
}