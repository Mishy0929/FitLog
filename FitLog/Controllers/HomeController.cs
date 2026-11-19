using System.Diagnostics;
using FitLog.Data;
using FitLog.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitLog.Controllers
{
    [Authorize]
    public class HomeController : AppController
    {
        private readonly FirebaseService _fb;
        public HomeController(FirebaseService fb) { _fb = fb; }

        public async Task<IActionResult> Index()
        {
            var user = await _fb.GetUserAsync(Uid);
            if (user == null)
            {
                await HttpContext.SignOutAsync();
                return RedirectToAction("Login", "Auth");
            }

            var vm = new DashboardViewModel { Role = user.Role, Name = user.FullName };

            if (user.Role == "Admin")
            {
                // Admin screen: ClientCount = members, PlanCount = trainers (labelled in the view)
                var members = (await _fb.GetUsersByRoleAsync("Member")).Count + (await _fb.GetUsersByRoleAsync("User")).Count;
                vm.ClientCount = members;
                vm.PlanCount = (await _fb.GetUsersByRoleAsync("Trainer")).Count;
                vm.PendingTrainers = (await _fb.GetApplicantsAsync()).Count;
                return View(vm);
            }

            var workouts = await _fb.GetWorkoutsAsync(user.Id);
            vm.TotalWorkouts = workouts.Count;
            vm.LastWorkout = workouts.FirstOrDefault()?.WorkoutDate;
            vm.RecordCount = (await _fb.GetPRsAsync(user.Id)).Count(p => p.RecordType == "MaxWeight");

            if (user.Role == "Trainer")
            {
                vm.ClientCount = (await _fb.GetClientsOfTrainerAsync(user.Id)).Count;
                vm.PlanCount = (await _fb.GetPlansByTrainerAsync(user.Id)).Count;
            }
            else
            {
                vm.AssignedPlans = (await _fb.GetAssignmentsForClientAsync(user.Id)).Count;
                vm.TrainerApplicationPending = user.RequestedTrainer;
            }
            return View(vm);
        }

        [AllowAnonymous]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error() =>
            View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}