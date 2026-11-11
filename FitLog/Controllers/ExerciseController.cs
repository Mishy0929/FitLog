using System.Security.Claims;
using FitLog.Data;
using FitLog.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitLog.Controllers
{
    [Authorize]
    public class ExerciseController : Controller
    {
        private readonly FirebaseService _fb;
        public ExerciseController(FirebaseService fb) => _fb = fb;

        private string GetUserId() => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";

        private static readonly string[] Levels = { "Beginner", "Intermediate", "Advanced" };

        public async Task<IActionResult> Index(string? category, string? level, string? search)
        {
            var all = await _fb.GetExercisesAsync();
            var q = all.AsEnumerable();
            if (!string.IsNullOrWhiteSpace(category)) q = q.Where(e => e.Category == category);
            if (!string.IsNullOrWhiteSpace(level)) q = q.Where(e => e.Level == level);
            if (!string.IsNullOrWhiteSpace(search))
                q = q.Where(e => e.Name.Contains(search, StringComparison.OrdinalIgnoreCase));

            ViewData["CurrentCategory"] = category;
            ViewData["CurrentLevel"] = level;
            ViewData["CurrentSearch"] = search;
            ViewData["Levels"] = Levels;
            ViewData["Categories"] = all.Select(e => e.Category).Distinct().OrderBy(c => c).ToList();

            return View(q.OrderBy(e => Array.IndexOf(Levels, e.Level))
                         .ThenBy(e => e.Category).ThenBy(e => e.Name).ToList());
        }

        public async Task<IActionResult> Details(string? id)
        {
            if (id == null) return NotFound();
            var exercise = await _fb.GetExerciseAsync(id);
            if (exercise == null) return NotFound();

            var logs = (await _fb.GetLogsAsync(GetUserId(), id))
                .OrderByDescending(l => l.WorkoutDate).Take(10).ToList();
            ViewBag.RecentLogs = logs;
            return View(exercise);
        }

        [HttpGet]
        public async Task<IActionResult> Log(string? id)
        {
            if (id == null) return NotFound();
            var exercise = await _fb.GetExerciseAsync(id);
            if (exercise == null) return NotFound();
            ViewBag.Exercise = exercise;
            return View();
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Log(string exerciseId, WorkoutLog log)
        {
            if (!ModelState.IsValid)
            {
                ViewBag.Exercise = await _fb.GetExerciseAsync(exerciseId);
                return View(log);
            }

            log.Id = string.Empty;
            log.UserId = GetUserId();
            log.ExerciseId = exerciseId;
            log.LoggedAt = DateTime.UtcNow;
            log.WorkoutDate = DateTime.SpecifyKind(log.WorkoutDate.Date, DateTimeKind.Utc);
            log.Notes ??= string.Empty;

            await _fb.AddLogAsync(log);
            await _fb.UpdatePRAsync(log);

            TempData["SuccessMessage"] = "Workout logged successfully!";
            return RedirectToAction("Details", new { id = exerciseId });
        }

        public async Task<IActionResult> Progress(string? id)
        {
            if (id == null) return NotFound();
            var exercise = await _fb.GetExerciseAsync(id);
            if (exercise == null) return NotFound();

            ViewBag.Exercise = exercise;
            ViewBag.Logs = (await _fb.GetLogsAsync(GetUserId(), id)).OrderBy(l => l.WorkoutDate).ToList();
            return View();
        }

        [HttpGet]
        public async Task<IActionResult> Edit(string? id)
        {
            if (id == null) return NotFound();
            var log = await _fb.GetLogAsync(id);
            if (log == null) return NotFound();
            if (log.UserId != GetUserId()) return Forbid();
            return View(log);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, WorkoutLog log)
        {
            var existing = await _fb.GetLogAsync(id);
            if (existing == null) return NotFound();
            if (existing.UserId != GetUserId()) return Forbid();
            if (!ModelState.IsValid) return View(log);

            existing.Reps = log.Reps;
            existing.Weight = log.Weight;
            existing.Notes = log.Notes ?? string.Empty;
            existing.WorkoutDate = DateTime.SpecifyKind(log.WorkoutDate.Date, DateTimeKind.Utc);

            await _fb.SaveLogAsync(existing);
            await _fb.UpdatePRAsync(existing);
            return RedirectToAction("Details", new { id = existing.ExerciseId });
        }
    }
}