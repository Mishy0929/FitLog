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

        // Visitors still get the existing landing page (Views/Home/Index.cshtml, unchanged).
        // Logged-in users are sent to the Home page for their role.
        public async Task<IActionResult> Index()
        {
            if (!(User.Identity?.IsAuthenticated ?? false))
                return View();

            var me = await _fb.GetUserAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            return me?.Role == "Trainer"
                ? RedirectToAction(nameof(TrainerHome))
                : RedirectToAction(nameof(ClientHome));
        }

        public IActionResult Privacy() => View();

        [Authorize]
        public async Task<IActionResult> ClientHome()
        {
            var uid = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            var me = await _fb.GetUserAsync(uid);
            if (me == null) return RedirectToAction("Logout", "Auth");
            if (me.Role == "Trainer") return RedirectToAction(nameof(TrainerHome));

            var logs = await _fb.GetLogsAsync(uid);
            var prs = await _fb.GetPRsAsync(uid);
            var exercises = (await _fb.GetExercisesAsync()).ToDictionary(e => e.Id);
            foreach (var l in logs) l.Exercise = exercises.GetValueOrDefault(l.ExerciseId);
            foreach (var p in prs) p.Exercise = exercises.GetValueOrDefault(p.ExerciseId);

            var top = logs.GroupBy(l => l.ExerciseId).OrderByDescending(g => g.Count()).FirstOrDefault();
            var requests = await _fb.GetRequestsForAsync(uid);

            return View(new ClientHomeViewModel
            {
                Me = me,
                Trainer = string.IsNullOrEmpty(me.TrainerId) ? null : await _fb.GetUserAsync(me.TrainerId),
                PendingRequests = requests.Where(r => r.Status == "Pending").ToList(),
                Stats = new DashboardViewModel
                {
                    TotalWorkouts = logs.Count,
                    TotalExercisesLogged = logs.Select(l => l.ExerciseId).Distinct().Count(),
                    AverageWeight = logs.Any() ? logs.Average(l => l.Weight) : 0,
                    RecentWorkouts = logs.OrderByDescending(l => l.WorkoutDate).Take(5).ToList(),
                    PersonalRecords = prs,
                    MostFrequentExercise = top == null ? "-" : exercises.GetValueOrDefault(top.Key)?.Name ?? "-"
                }
            });
        }

        [Authorize]
        public async Task<IActionResult> TrainerHome()
        {
            var uid = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            var me = await _fb.GetUserAsync(uid);
            if (me == null) return RedirectToAction("Logout", "Auth");
            if (me.Role != "Trainer") return RedirectToAction(nameof(ClientHome));

            var requests = await _fb.GetRequestsForAsync(uid);
            return View(new TrainerHomeViewModel
            {
                Me = me,
                Clients = await _fb.GetClientsOfTrainerAsync(uid),
                PendingRequests = requests.Where(r => r.Status == "Pending").ToList()
            });
        }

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