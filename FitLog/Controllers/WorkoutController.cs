using FitLog.Data;
using FitLog.Models;
using FitLog.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitLog.Controllers
{
    [Authorize]
    public class WorkoutController : AppController
    {
        private readonly FirebaseService _fb;
        public WorkoutController(FirebaseService fb) { _fb = fb; }

        // ---------- shared helpers ----------
        private void Prepare(string heading, string action, List<Exercise> all, ISet<string>? keep = null)
        {
            ViewBag.Heading = heading;
            ViewBag.FormAction = action;
            ViewBag.Exercises = all.Where(e => e.IsActive || (keep != null && keep.Contains(e.Id))).ToList();
        }

        private void Validate(WorkoutForm m, List<Exercise> all, ISet<string> keep)
        {
            // drop completely empty rows
            m.Exercises = (m.Exercises ?? new())
                .Where(e => !string.IsNullOrEmpty(e.ExerciseId) || (e.Sets ?? new()).Any(s => s.Reps.HasValue || s.Weight.HasValue))
                .ToList();

            if (m.WorkoutDate.Date > DateTime.Today)
                ModelState.AddModelError("", "The workout date cannot be in the future.");
            if (m.WorkoutDate.Year < 2000)
                ModelState.AddModelError("", "Enter a valid workout date.");
            if ((m.Notes?.Length ?? 0) > 500)
                ModelState.AddModelError("", "Notes can be at most 500 characters.");

            if (m.Exercises.Count == 0)
            {
                ModelState.AddModelError("", "Add at least one exercise with at least one set.");
                return;
            }

            var seen = new HashSet<string>();
            int n = 0;
            foreach (var e in m.Exercises)
            {
                n++;
                e.Sets = (e.Sets ?? new()).Where(s => s.Reps.HasValue || s.Weight.HasValue).ToList();

                var lib = all.FirstOrDefault(x => x.Id == e.ExerciseId);
                if (string.IsNullOrEmpty(e.ExerciseId) || lib == null || (!lib.IsActive && !keep.Contains(lib.Id)))
                {
                    ModelState.AddModelError("", $"Exercise {n}: choose an exercise from the library.");
                    continue;
                }
                if (!seen.Add(e.ExerciseId))
                    ModelState.AddModelError("", $"{lib.Name} appears more than once. Add more sets instead.");
                if (e.Sets.Count == 0)
                    ModelState.AddModelError("", $"{lib.Name}: add at least one set.");

                int k = 0;
                foreach (var s in e.Sets)
                {
                    k++;
                    if (!s.Reps.HasValue || s.Reps < 1 || s.Reps > 100)
                        ModelState.AddModelError("", $"{lib.Name}, set {k}: reps must be a whole number from 1 to 100.");
                    if (s.Weight.HasValue && (s.Weight < 0 || s.Weight > 1000))
                        ModelState.AddModelError("", $"{lib.Name}, set {k}: weight must be between 0 and 1000 kg.");
                }
            }
        }

        private static Workout Build(WorkoutForm m, List<Exercise> all)
        {
            var w = new Workout
            {
                WorkoutDate = AsUtcDate(m.WorkoutDate),
                Notes = (m.Notes ?? "").Trim()
            };
            int order = 1;
            foreach (var e in m.Exercises)
            {
                var lib = all.First(x => x.Id == e.ExerciseId);
                var we = new WorkoutExercise { ExerciseId = lib.Id, ExerciseName = lib.Name, OrderNo = order++ };
                int setNo = 1;
                foreach (var s in e.Sets)
                    we.Sets.Add(new SetEntry { SetNo = setNo++, Reps = s.Reps!.Value, Weight = s.Weight ?? 0 });
                w.Exercises.Add(we);
            }
            return w;
        }

        private static WorkoutForm ToForm(Workout w) => new()
        {
            Id = w.Id,
            WorkoutDate = w.WorkoutDate.Date,
            Notes = w.Notes,
            AssignmentId = w.AssignmentId,
            PlanName = w.PlanName,
            Exercises = w.Exercises.OrderBy(e => e.OrderNo).Select(e => new ExerciseForm
            {
                ExerciseId = e.ExerciseId,
                Sets = e.Sets.OrderBy(s => s.SetNo).Select(s => new SetForm { Reps = s.Reps, Weight = s.Weight }).ToList()
            }).ToList()
        };

        // Recalculates the stored PRs of the given exercises from the remaining workouts.
        private async Task<List<string>> RefreshRecords(IEnumerable<string> exerciseIds, List<Exercise> all)
        {
            var workouts = await _fb.GetWorkoutsAsync(Uid);
            var messages = new List<string>();
            foreach (var id in exerciseIds.Distinct())
            {
                var name = all.FirstOrDefault(e => e.Id == id)?.Name
                           ?? workouts.SelectMany(w => w.Exercises).FirstOrDefault(e => e.ExerciseId == id)?.ExerciseName
                           ?? "";
                var (before, after) = await _fb.RecalculateRecordsAsync(Uid, id, name, workouts);
                messages.AddRange(PersonalRecordService.NewRecords(before, after));
            }
            return messages;
        }

        private async Task<Workout?> OwnWorkout(string id)
        {
            var w = await _fb.GetWorkoutAsync(id);
            return w != null && w.UserId == Uid ? w : null;
        }

        // ---------- log a new workout ----------
        [HttpGet]
        public async Task<IActionResult> Log(string? assignmentId)
        {
            var form = new WorkoutForm { WorkoutDate = DateTime.Today };

            if (!string.IsNullOrEmpty(assignmentId))
            {
                var a = await _fb.GetAssignmentAsync(assignmentId);
                if (a == null || a.ClientId != Uid) return NotFound();
                var plan = await _fb.GetPlanAsync(a.PlanId);
                if (plan == null) return NotFound();

                form.AssignmentId = a.Id;
                form.PlanName = plan.Name;
                foreach (var p in plan.Exercises)
                {
                    var ef = new ExerciseForm { ExerciseId = p.ExerciseId };
                    for (int i = 0; i < Math.Max(1, p.TargetSets); i++)
                        ef.Sets.Add(new SetForm { Reps = p.TargetReps > 0 ? p.TargetReps : null });
                    form.Exercises.Add(ef);
                }
            }
            else
            {
                form.Exercises.Add(new ExerciseForm { Sets = new List<SetForm> { new() } });
            }

            var all = await _fb.GetExercisesAsync(true);
            Prepare("Log a workout", Url.Action("Log", "Workout")!, all,
                form.Exercises.Where(e => e.ExerciseId != null).Select(e => e.ExerciseId!).ToHashSet());
            return View("Form", form);
        }

        [HttpPost]
        public async Task<IActionResult> Log(WorkoutForm m)
        {
            var all = await _fb.GetExercisesAsync(true);
            var keep = new HashSet<string>();
            Validate(m, all, keep);

            if (!ModelState.IsValid)
            {
                Prepare("Log a workout", Url.Action("Log", "Workout")!, all);
                return View("Form", m);
            }

            var w = Build(m, all);
            w.UserId = Uid;

            if (!string.IsNullOrEmpty(m.AssignmentId))
            {
                var a = await _fb.GetAssignmentAsync(m.AssignmentId);
                if (a != null && a.ClientId == Uid)
                {
                    w.AssignmentId = a.Id;
                    w.PlanId = a.PlanId;
                    w.PlanName = a.PlanName;
                }
            }

            await _fb.SaveWorkoutAsync(w);
            var records = await RefreshRecords(w.Exercises.Select(e => e.ExerciseId), all);

            TempData["Success"] = "Workout saved.";
            if (records.Count > 0) TempData["Records"] = string.Join("|", records);
            return RedirectToAction("History");
        }

        // ---------- edit ----------
        [HttpGet]
        public async Task<IActionResult> Edit(string id)
        {
            var w = await OwnWorkout(id);
            if (w == null) return NotFound();

            var all = await _fb.GetExercisesAsync(true);
            Prepare("Edit workout", Url.Action("Edit", "Workout")!, all, w.Exercises.Select(e => e.ExerciseId).ToHashSet());
            return View("Form", ToForm(w));
        }

        [HttpPost]
        public async Task<IActionResult> Edit(WorkoutForm m)
        {
            var existing = await OwnWorkout(m.Id ?? "");
            if (existing == null) return NotFound();

            var all = await _fb.GetExercisesAsync(true);
            var keep = existing.Exercises.Select(e => e.ExerciseId).ToHashSet();
            Validate(m, all, keep);

            if (!ModelState.IsValid)
            {
                m.AssignmentId = existing.AssignmentId;
                m.PlanName = existing.PlanName;
                Prepare("Edit workout", Url.Action("Edit", "Workout")!, all, keep);
                return View("Form", m);
            }

            var w = Build(m, all);
            w.Id = existing.Id;
            w.UserId = existing.UserId;
            w.CreatedAt = existing.CreatedAt;
            w.AssignmentId = existing.AssignmentId;
            w.PlanId = existing.PlanId;
            w.PlanName = existing.PlanName;

            await _fb.SaveWorkoutAsync(w);

            var affected = existing.Exercises.Select(e => e.ExerciseId).Concat(w.Exercises.Select(e => e.ExerciseId));
            var records = await RefreshRecords(affected, all);

            TempData["Success"] = "Workout updated.";
            if (records.Count > 0) TempData["Records"] = string.Join("|", records);
            return RedirectToAction("History");
        }

        // ---------- delete ----------
        [HttpPost]
        public async Task<IActionResult> Delete(string id)
        {
            var w = await OwnWorkout(id);
            if (w == null) return NotFound();

            await _fb.DeleteWorkoutAsync(w.Id);
            var all = await _fb.GetExercisesAsync(true);
            await RefreshRecords(w.Exercises.Select(e => e.ExerciseId), all);   // PRs always match the remaining sets

            TempData["Success"] = "Workout deleted.";
            return RedirectToAction("History");
        }

        // ---------- history ----------
        public async Task<IActionResult> History(DateTime? from, DateTime? to, string? exerciseId)
        {
            var workouts = await _fb.GetWorkoutsAsync(Uid);
            return View(new HistoryViewModel
            {
                Workouts = WorkoutQuery.Apply(workouts, from, to, exerciseId),
                Exercises = await _fb.GetExercisesAsync(true),
                From = from,
                To = to,
                ExerciseId = exerciseId,
                ReadOnly = false,
                FormAction = Url.Action("History", "Workout")!
            });
        }

        // ---------- plans assigned to me ----------
        public async Task<IActionResult> Plans()
        {
            var assignments = await _fb.GetAssignmentsForClientAsync(Uid);
            var workouts = await _fb.GetWorkoutsAsync(Uid);

            var rows = new List<PlanAssignmentRow>();
            foreach (var a in assignments)
                rows.Add(new PlanAssignmentRow
                {
                    Assignment = a,
                    Plan = await _fb.GetPlanAsync(a.PlanId),
                    Followed = workouts.Where(w => w.AssignmentId == a.Id).ToList()
                });
            return View(rows);
        }
    }
}
