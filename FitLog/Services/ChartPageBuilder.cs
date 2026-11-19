using FitLog.Models;

namespace FitLog.Services
{
    // Builds the chart screen model; shared by the member and trainer screens.
    public static class ChartPageBuilder
    {
        public static ChartViewModel Build(List<Workout> workouts, List<Exercise> exercises, string? exerciseId,
            int days, string? metric, string formAction, string ownerName)
        {
            if (days != 0 && days != 30 && days != 90 && days != 365) days = 90;
            metric = metric == "est1rm" ? "est1rm" : "weight";

            if (string.IsNullOrEmpty(exerciseId))
                exerciseId = workouts.SelectMany(w => w.Exercises).Select(e => e.ExerciseId).FirstOrDefault()
                             ?? exercises.FirstOrDefault()?.Id;

            var now = DateTime.Today;
            var vm = new ChartViewModel
            {
                Exercises = exercises,
                ExerciseId = exerciseId,
                Days = days,
                Metric = metric,
                FormAction = formAction,
                OwnerName = ownerName
            };

            if (!string.IsNullOrEmpty(exerciseId))
            {
                var (labels, values) = ChartService.BestLiftSeries(workouts, exerciseId, metric, days, now);
                vm.LineLabels = labels;
                vm.LineValues = values;
            }

            var (barLabels, barValues) = ChartService.WeeklyVolume(workouts, days, now);
            vm.BarLabels = barLabels;
            vm.BarValues = barValues;
            return vm;
        }
    }
}