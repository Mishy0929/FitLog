using FitLog.Models;

namespace FitLog.Services
{
    // PR calculation lives here (separate from controllers) so it can be unit tested (NFR: maintainability).
    public static class PersonalRecordService
    {
        public const string MaxWeight = "MaxWeight";
        public const string Est1RM = "Est1RM";

        // Estimated one-rep max = weight x (1 + reps / 30)
        public static double EstimateOneRepMax(double weight, int reps) => Math.Round(weight * (1 + reps / 30.0), 2);

        // Builds the PR rows (highest weight and highest estimated 1RM) for one exercise from ALL logged sets.
        // Used on save, edit and delete so stored PRs always equal the recalculation from remaining sets.
        public static List<PersonalRecord> Compute(string userId, string exerciseId, string exerciseName, IEnumerable<Workout> workouts)
        {
            PersonalRecord? bestWeight = null;
            PersonalRecord? bestOneRm = null;

            foreach (var w in workouts.Where(x => x.UserId == userId).OrderBy(x => x.WorkoutDate))
            {
                foreach (var ex in w.Exercises.Where(e => e.ExerciseId == exerciseId))
                {
                    foreach (var s in ex.Sets)
                    {
                        if (s.Weight <= 0 || s.Reps <= 0) continue; // bodyweight (0 kg) sets do not create weight PRs

                        var oneRm = EstimateOneRepMax(s.Weight, s.Reps);

                        if (bestWeight == null || s.Weight > bestWeight.Value ||
                            (s.Weight == bestWeight.Value && s.Reps > bestWeight.Reps))
                            bestWeight = Make(userId, exerciseId, exerciseName, MaxWeight, s.Weight, s, w);

                        if (bestOneRm == null || oneRm > bestOneRm.Value)
                            bestOneRm = Make(userId, exerciseId, exerciseName, Est1RM, oneRm, s, w);
                    }
                }
            }

            var list = new List<PersonalRecord>();
            if (bestWeight != null) list.Add(bestWeight);
            if (bestOneRm != null) list.Add(bestOneRm);
            return list;
        }

        // Messages for every record that is new or better after a save.
        public static List<string> NewRecords(IEnumerable<PersonalRecord> before, IEnumerable<PersonalRecord> after)
        {
            var messages = new List<string>();
            foreach (var a in after)
            {
                var old = before.FirstOrDefault(b => b.ExerciseId == a.ExerciseId && b.RecordType == a.RecordType);
                if (old != null && a.Value <= old.Value + 0.001) continue;

                var what = a.RecordType == Est1RM ? "estimated 1RM" : "max weight";
                messages.Add($"New PR! {a.ExerciseName}: {a.Value:0.#} kg ({what}).");
            }
            return messages;
        }

        private static PersonalRecord Make(string userId, string exerciseId, string name, string type, double value, SetEntry s, Workout w) =>
            new()
            {
                UserId = userId,
                ExerciseId = exerciseId,
                ExerciseName = name,
                RecordType = type,
                Value = value,
                Weight = s.Weight,
                Reps = s.Reps,
                WorkoutId = w.Id,
                SetNo = s.SetNo,
                AchievedOn = w.WorkoutDate
            };
    }
}