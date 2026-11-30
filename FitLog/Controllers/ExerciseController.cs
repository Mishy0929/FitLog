using FitLog.Data;
using FitLog.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitLog.Controllers
{
    [Authorize]
    public class ExerciseController : AppController
    {
        public static readonly string[] Levels = { "Beginner", "Intermediate", "Advanced" };

        private readonly FirebaseService _fb;
        public ExerciseController(FirebaseService fb) { _fb = fb; }

        public async Task<IActionResult> Index(string? q, string? category, string? level)
        {
            bool manage = User.IsInRole("Trainer") || User.IsInRole("Admin");
            var all = await _fb.GetExercisesAsync(includeInactive: manage);

            ViewBag.Categories = all.Select(e => e.Category).Distinct().OrderBy(c => c).ToList();
            ViewBag.Manage = manage;
            ViewBag.Q = q;
            ViewBag.Category = category;
            ViewBag.Level = level;
            ViewBag.Levels = Levels;

            var list = all.AsEnumerable();
            if (!string.IsNullOrWhiteSpace(q))
                list = list.Where(e => e.Name.Contains(q.Trim(), StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrEmpty(category)) list = list.Where(e => e.Category == category);
            var filtered = list.ToList();

            ViewBag.LevelCounts = Levels.ToDictionary(l => l, l => filtered.Count(e => e.Level == l));
            ViewBag.TotalCount = filtered.Count;

            if (!string.IsNullOrEmpty(level)) filtered = filtered.Where(e => e.Level == level).ToList();

            return View(filtered
                .OrderBy(e => Array.IndexOf(Levels, e.Level))
                .ThenBy(e => e.Category)
                .ThenBy(e => e.Name)
                .ToList());
        }

        // ---------- create / edit (Trainer and Admin) ----------
        [HttpGet, Authorize(Roles = "Trainer,Admin")]
        public IActionResult Create() => View("Form", new ExerciseFormModel
        {
            Level = "Beginner",
            Equipment = "Bodyweight",
            RecommendedSets = 3,
            RepsMin = 8,
            RepsMax = 12,
            RestSeconds = 60
        });

        [HttpPost, Authorize(Roles = "Trainer,Admin")]
        public Task<IActionResult> Create(ExerciseFormModel m) => SaveAsync(m, false);

        [HttpGet, Authorize(Roles = "Trainer,Admin")]
        public async Task<IActionResult> Edit(string id)
        {
            var e = await _fb.GetExerciseAsync(id);
            if (e == null) return NotFound();
            return View("Form", new ExerciseFormModel
            {
                Id = e.Id,
                Name = e.Name,
                Category = e.Category,
                Description = e.Description,
                Level = e.Level,
                Equipment = e.Equipment,
                RecommendedSets = e.RecommendedSets,
                RepsMin = e.RepsMin,
                RepsMax = e.RepsMax,
                RestSeconds = e.RestSeconds,
                Tips = e.Tips,
                StepsText = string.Join("\n", e.Steps ?? new List<string>())
            });
        }

        [HttpPost, Authorize(Roles = "Trainer,Admin")]
        public Task<IActionResult> Edit(ExerciseFormModel m) => SaveAsync(m, true);

        [HttpPost, Authorize(Roles = "Trainer,Admin")]
        public async Task<IActionResult> Toggle(string id)
        {
            var e = await _fb.GetExerciseAsync(id);
            if (e == null) return NotFound();
            e.IsActive = !e.IsActive;
            await _fb.SaveExerciseAsync(e);
            TempData["Success"] = e.IsActive ? $"{e.Name} is active again." : $"{e.Name} has been deactivated.";
            return RedirectToAction("Index");
        }

        private async Task<IActionResult> SaveAsync(ExerciseFormModel m, bool isEdit)
        {
            m.Name = m.Name?.Trim();
            m.Category = m.Category?.Trim();
            m.Description = m.Description?.Trim();
            m.Equipment = m.Equipment?.Trim();
            m.Tips = m.Tips?.Trim();

            if (string.IsNullOrEmpty(m.Name) || m.Name.Length < 3 || m.Name.Length > 50)
                ModelState.AddModelError("Name", "Name must be 3 to 50 characters.");
            if (string.IsNullOrEmpty(m.Category) || m.Category.Length > 50)
                ModelState.AddModelError("Category", "Category is required (maximum 50 characters).");
            if ((m.Description?.Length ?? 0) > 200)
                ModelState.AddModelError("Description", "Description can be at most 200 characters.");
            if ((m.Equipment?.Length ?? 0) > 50)
                ModelState.AddModelError("Equipment", "Equipment can be at most 50 characters.");
            if (!Levels.Contains(m.Level))
                ModelState.AddModelError("Level", "Choose a level.");

            int sets = m.RecommendedSets ?? 0;
            if (sets < 0 || sets > 10)
                ModelState.AddModelError("RecommendedSets", "Recommended sets must be 0 to 10.");
            else if (sets > 0)
            {
                if (!m.RepsMin.HasValue || !m.RepsMax.HasValue || m.RepsMin < 1 || m.RepsMax > 100 || m.RepsMin > m.RepsMax)
                    ModelState.AddModelError("RepsMin", "Enter a reps range from 1 to 100 (the minimum cannot be above the maximum).");
            }
            if (m.RestSeconds.HasValue && (m.RestSeconds < 0 || m.RestSeconds > 600))
                ModelState.AddModelError("RestSeconds", "Rest time must be 0 to 600 seconds.");
            if ((m.Tips?.Length ?? 0) > 200)
                ModelState.AddModelError("Tips", "The tip can be at most 200 characters.");

            // Steps: one per line, blank lines ignored
            var steps = (m.StepsText ?? "")
                .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToList();
            if (steps.Count > 10)
                ModelState.AddModelError("StepsText", "Add at most 10 steps.");
            else if (steps.Any(s => s.Length > 200))
                ModelState.AddModelError("StepsText", "Each step can be at most 200 characters.");

            if (ModelState.IsValid && await _fb.ExerciseNameExistsAsync(m.Name!, isEdit ? m.Id : null))
                ModelState.AddModelError("Name", "An exercise with this name already exists.");

            if (!ModelState.IsValid) return View("Form", m);

            Exercise e;
            if (isEdit)
            {
                var existing = await _fb.GetExerciseAsync(m.Id ?? "");
                if (existing == null) return NotFound();
                e = existing;
            }
            else e = new Exercise { Unit = "kg" };

            e.Name = m.Name!;
            e.Category = m.Category!;
            e.Description = m.Description ?? "";
            e.Level = m.Level!;
            e.Equipment = string.IsNullOrEmpty(m.Equipment) ? "Bodyweight" : m.Equipment;
            e.RecommendedSets = sets;
            e.RepsMin = sets > 0 ? m.RepsMin!.Value : 0;
            e.RepsMax = sets > 0 ? m.RepsMax!.Value : 0;
            e.RestSeconds = m.RestSeconds ?? 0;
            e.Tips = m.Tips ?? "";
            e.Steps = steps;

            await _fb.SaveExerciseAsync(e);
            TempData["Success"] = isEdit ? "Exercise updated." : "Exercise added to the library.";
            return RedirectToAction("Index");
        }
    }
}