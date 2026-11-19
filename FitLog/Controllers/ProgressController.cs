using FitLog.Data;
using FitLog.Models;
using FitLog.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitLog.Controllers
{
    [Authorize]
    public class ProgressController : AppController
    {
        private readonly FirebaseService _fb;
        public ProgressController(FirebaseService fb) { _fb = fb; }

        public async Task<IActionResult> Charts(string? exerciseId, int days = 90, string? metric = "weight")
        {
            var workouts = await _fb.GetWorkoutsAsync(Uid);
            var exercises = await _fb.GetExercisesAsync(true);
            var vm = ChartPageBuilder.Build(workouts, exercises, exerciseId, days, metric,
                Url.Action("Charts", "Progress")!, User.Identity?.Name ?? "");
            return View(vm);
        }

        public async Task<IActionResult> Records()
        {
            return View(new RecordsViewModel
            {
                Records = await _fb.GetPRsAsync(Uid),
                OwnerName = User.Identity?.Name ?? ""
            });
        }
    }
}