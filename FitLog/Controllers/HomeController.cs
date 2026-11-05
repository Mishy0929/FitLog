using System.Diagnostics;
using System.Security.Claims;
using FitLog.Data;
using FitLog.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitLog.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly FirebaseService _fb;

        public HomeController(ILogger<HomeController> logger, FirebaseService fb)
        {
            _logger = logger;
            _fb = fb;
        }

        public IActionResult Index()
        {
            if (User.Identity?.IsAuthenticated ?? false)
                return View("MemberHome");

            return View();
        }
        public IActionResult Privacy() => View();

        [Authorize]
        public async Task<IActionResult> Dashboard()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            var logs = await _fb.GetLogsAsync(userId);
            var prs = await _fb.GetPRsAsync(userId);
            var exercises = (await _fb.GetExercisesAsync()).ToDictionary(e => e.Id);

            foreach (var l in logs) l.Exercise = exercises.GetValueOrDefault(l.ExerciseId);
            foreach (var p in prs) p.Exercise = exercises.GetValueOrDefault(p.ExerciseId);

            var top = logs.GroupBy(l => l.ExerciseId).OrderByDescending(g => g.Count()).FirstOrDefault();

            return View(new DashboardViewModel
            {
                TotalWorkouts = logs.Count,
                TotalExercisesLogged = logs.Select(l => l.ExerciseId).Distinct().Count(),
                AverageWeight = logs.Any() ? logs.Average(l => l.Weight) : 0,
                RecentWorkouts = logs.OrderByDescending(l => l.WorkoutDate).Take(5).ToList(),
                PersonalRecords = prs,
                MostFrequentExercise = top == null ? "-" : exercises.GetValueOrDefault(top.Key)?.Name ?? "-"
            });
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error() =>
            View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}