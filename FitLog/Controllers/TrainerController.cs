using FitLog.Data;
using FitLog.Models;
using FitLog.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitLog.Controllers
{
    [Authorize(Roles = "Trainer")]
    public class TrainerController : AppController
    {
        private readonly FirebaseService _fb;
        public TrainerController(FirebaseService fb) { _fb = fb; }

        // A trainer may only see their own clients.
        private async Task<User?> OwnClient(string? id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            var c = await _fb.GetUserAsync(id);
            return c != null && c.Role == "Member" && c.TrainerId == Uid ? c : null;
        }

        // ---------- clients ----------
        public async Task<IActionResult> Clients()
        {
            var rows = new List<ClientRow>();
            foreach (var c in await _fb.GetClientsOfTrainerAsync(Uid))
            {
                var last = (await _fb.GetWorkoutsAsync(c.Id)).FirstOrDefault();
                rows.Add(new ClientRow { Client = c, LastWorkout = last?.WorkoutDate });
            }
            return View(rows);
        }

        public async Task<IActionResult> Client(string id)
        {
            var client = await OwnClient(id);
            if (client == null) return NotFound();

            var workouts = await _fb.GetWorkoutsAsync(client.Id);
            var vm = new ClientDetailViewModel
            {
                Client = client,
                TotalWorkouts = workouts.Count,
                LastWorkout = workouts.FirstOrDefault()?.WorkoutDate
            };

            foreach (var a in (await _fb.GetAssignmentsForClientAsync(client.Id)).Where(a => a.TrainerId == Uid))
                vm.Assignments.Add(new PlanAssignmentRow
                {
                    Assignment = a,
                    Plan = await _fb.GetPlanAsync(a.PlanId),
                    Followed = workouts.Where(w => w.AssignmentId == a.Id).ToList()
                });

            ViewBag.Plans = await _fb.GetPlansByTrainerAsync(Uid);
            return View(vm);
        }

        public async Task<IActionResult> ClientHistory(string id, DateTime? from, DateTime? to, string? exerciseId)
        {
            var client = await OwnClient(id);
            if (client == null) return NotFound();

            var workouts = await _fb.GetWorkoutsAsync(client.Id);
            return View("~/Views/Workout/History.cshtml", new HistoryViewModel
            {
                Workouts = WorkoutQuery.Apply(workouts, from, to, exerciseId),
                Exercises = await _fb.GetExercisesAsync(true),
                From = from,
                To = to,
                ExerciseId = exerciseId,
                ReadOnly = true,
                ClientId = client.Id,
                OwnerName = client.FullName,
                FormAction = Url.Action("ClientHistory", "Trainer", new { id = client.Id })!
            });
        }

        public async Task<IActionResult> ClientRecords(string id)
        {
            var client = await OwnClient(id);
            if (client == null) return NotFound();

            return View("~/Views/Progress/Records.cshtml", new RecordsViewModel
            {
                Records = await _fb.GetPRsAsync(client.Id),
                OwnerName = client.FullName
            });
        }

        public async Task<IActionResult> ClientCharts(string id, string? exerciseId, int days = 90, string? metric = "weight")
        {
            var client = await OwnClient(id);
            if (client == null) return NotFound();

            var vm = ChartPageBuilder.Build(await _fb.GetWorkoutsAsync(client.Id), await _fb.GetExercisesAsync(true),
                exerciseId, days, metric, Url.Action("ClientCharts", "Trainer", new { id = client.Id })!, client.FullName);
            return View("~/Views/Progress/Charts.cshtml", vm);
        }

        [HttpPost]
        public async Task<IActionResult> RemoveClient(string id)
        {
            var client = await OwnClient(id);
            if (client == null) return NotFound();
            client.TrainerId = null;
            client.UpdatedAt = DateTime.UtcNow;
            await _fb.SaveUserAsync(client);
            TempData["Success"] = $"{client.FullName} is no longer your client.";
            return RedirectToAction("Clients");
        }

        // ---------- plans ----------
        public async Task<IActionResult> Plans()
        {
            var rows = new List<PlanListRow>();
            foreach (var p in await _fb.GetPlansByTrainerAsync(Uid))
                rows.Add(new PlanListRow { Plan = p, AssignedCount = (await _fb.GetAssignmentsForPlanAsync(p.Id)).Count });
            return View(rows);
        }

        private async Task PreparePlan(string heading, string action)
        {
            ViewBag.Heading = heading;
            ViewBag.FormAction = action;
            ViewBag.Exercises = await _fb.GetExercisesAsync();
        }

        private void ValidatePlan(PlanForm m, List<Exercise> all)
        {
            m.Name = m.Name?.Trim();
            if (string.IsNullOrEmpty(m.Name) || m.Name.Length < 3 || m.Name.Length > 60)
                ModelState.AddModelError("", "Plan name must be 3 to 60 characters.");
            if ((m.Notes?.Length ?? 0) > 500)
                ModelState.AddModelError("", "Notes can be at most 500 characters.");

            m.Items = (m.Items ?? new()).Where(i => !string.IsNullOrEmpty(i.ExerciseId) || i.TargetSets.HasValue || i.TargetReps.HasValue).ToList();
            if (m.Items.Count == 0)
            {
                ModelState.AddModelError("", "Add at least one exercise to the plan.");
                return;
            }

            var seen = new HashSet<string>();
            int n = 0;
            foreach (var i in m.Items)
            {
                n++;
                var lib = all.FirstOrDefault(e => e.Id == i.ExerciseId && e.IsActive);
                if (lib == null) { ModelState.AddModelError("", $"Exercise {n}: choose an exercise from the library."); continue; }
                if (!seen.Add(lib.Id)) ModelState.AddModelError("", $"{lib.Name} appears more than once in the plan.");
                if (!i.TargetSets.HasValue || i.TargetSets < 1 || i.TargetSets > 20)
                    ModelState.AddModelError("", $"{lib.Name}: target sets must be 1 to 20.");
                if (!i.TargetReps.HasValue || i.TargetReps < 1 || i.TargetReps > 100)
                    ModelState.AddModelError("", $"{lib.Name}: target reps must be 1 to 100.");
            }
        }

        private static void ApplyPlan(WorkoutPlan plan, PlanForm m, List<Exercise> all)
        {
            plan.Name = m.Name!;
            plan.Notes = (m.Notes ?? "").Trim();
            plan.Exercises = m.Items.Select(i => new PlanExercise
            {
                ExerciseId = i.ExerciseId!,
                ExerciseName = all.First(e => e.Id == i.ExerciseId).Name,
                TargetSets = i.TargetSets!.Value,
                TargetReps = i.TargetReps!.Value
            }).ToList();
        }

        [HttpGet]
        public async Task<IActionResult> PlanCreate()
        {
            await PreparePlan("Create a plan", Url.Action("PlanCreate", "Trainer")!);
            return View("PlanForm", new PlanForm { Items = new List<PlanItemForm> { new() } });
        }

        [HttpPost]
        public async Task<IActionResult> PlanCreate(PlanForm m)
        {
            var all = await _fb.GetExercisesAsync();
            ValidatePlan(m, all);
            if (!ModelState.IsValid)
            {
                await PreparePlan("Create a plan", Url.Action("PlanCreate", "Trainer")!);
                return View("PlanForm", m);
            }

            var plan = new WorkoutPlan { TrainerId = Uid };
            ApplyPlan(plan, m, all);
            await _fb.SavePlanAsync(plan);
            TempData["Success"] = "Plan created. You can assign it to your clients now.";
            return RedirectToAction("Assign", new { id = plan.Id });
        }

        [HttpGet]
        public async Task<IActionResult> PlanEdit(string id)
        {
            var plan = await _fb.GetPlanAsync(id ?? "");
            if (plan == null || plan.TrainerId != Uid) return NotFound();

            await PreparePlan("Edit plan", Url.Action("PlanEdit", "Trainer")!);
            return View("PlanForm", new PlanForm
            {
                Id = plan.Id,
                Name = plan.Name,
                Notes = plan.Notes,
                Items = plan.Exercises.Select(e => new PlanItemForm
                { ExerciseId = e.ExerciseId, TargetSets = e.TargetSets, TargetReps = e.TargetReps }).ToList()
            });
        }

        [HttpPost]
        public async Task<IActionResult> PlanEdit(PlanForm m)
        {
            var plan = await _fb.GetPlanAsync(m.Id ?? "");
            if (plan == null || plan.TrainerId != Uid) return NotFound();

            var all = await _fb.GetExercisesAsync();
            ValidatePlan(m, all);
            if (!ModelState.IsValid)
            {
                await PreparePlan("Edit plan", Url.Action("PlanEdit", "Trainer")!);
                return View("PlanForm", m);
            }

            ApplyPlan(plan, m, all);
            await _fb.SavePlanAsync(plan);
            TempData["Success"] = "Plan updated.";
            return RedirectToAction("Plans");
        }

        [HttpPost]
        public async Task<IActionResult> PlanDelete(string id)
        {
            var plan = await _fb.GetPlanAsync(id ?? "");
            if (plan == null || plan.TrainerId != Uid) return NotFound();
            await _fb.DeletePlanAsync(plan.Id);   // logged workouts keep the plan name
            TempData["Success"] = "Plan deleted.";
            return RedirectToAction("Plans");
        }

        // ---------- assigning plans ----------
        [HttpGet]
        public async Task<IActionResult> Assign(string id)
        {
            var plan = await _fb.GetPlanAsync(id ?? "");
            if (plan == null || plan.TrainerId != Uid) return NotFound();

            ViewBag.Clients = await _fb.GetClientsOfTrainerAsync(Uid);
            ViewBag.Assigned = (await _fb.GetAssignmentsForPlanAsync(plan.Id)).Select(a => a.ClientId).ToHashSet();
            return View(plan);
        }

        [HttpPost]
        public async Task<IActionResult> Assign(string id, string[]? clientIds)
        {
            var plan = await _fb.GetPlanAsync(id ?? "");
            if (plan == null || plan.TrainerId != Uid) return NotFound();

            var own = (await _fb.GetClientsOfTrainerAsync(Uid)).Select(c => c.Id).ToHashSet();
            var chosen = (clientIds ?? Array.Empty<string>()).Where(own.Contains).ToList();
            if (chosen.Count == 0)
            {
                TempData["Error"] = "Select at least one of your clients.";
                return RedirectToAction("Assign", new { id = plan.Id });
            }

            int added = await _fb.AssignPlanAsync(plan, chosen);
            TempData["Success"] = added == 0
                ? "Those clients already have this plan."
                : $"Plan assigned to {added} client{(added == 1 ? "" : "s")}.";
            return RedirectToAction("Plans");
        }

        [HttpPost]
        public async Task<IActionResult> AssignToClient(string clientId, string planId)
        {
            var client = await OwnClient(clientId);
            var plan = await _fb.GetPlanAsync(planId ?? "");
            if (client == null || plan == null || plan.TrainerId != Uid) return NotFound();

            int added = await _fb.AssignPlanAsync(plan, new[] { client.Id });
            if (added == 0) TempData["Error"] = "This client already has that plan.";
            else TempData["Success"] = $"{plan.Name} assigned to {client.FullName}.";
            return RedirectToAction("Client", new { id = client.Id });
        }

        [HttpPost]
        public async Task<IActionResult> Unassign(string id)
        {
            var a = await _fb.GetAssignmentAsync(id ?? "");
            if (a == null || a.TrainerId != Uid) return NotFound();
            await _fb.UnassignAsync(a.Id);
            TempData["Success"] = "Plan unassigned.";
            return RedirectToAction("Client", new { id = a.ClientId });
        }

        // ---------- connection requests ----------
        public async Task<IActionResult> Requests()
        {
            ViewBag.Uid = Uid;
            return View(await _fb.GetRequestsForAsync(Uid));
        }

        [HttpPost]
        public async Task<IActionResult> Respond(string id, bool accept)
        {
            var req = await _fb.GetRequestAsync(id ?? "");
            if (req == null || req.TrainerId != Uid || req.Status != "Pending" || req.InitiatedBy != "Client")
                return NotFound();

            await _fb.RespondToRequestAsync(req, accept);
            TempData["Success"] = accept ? "Request accepted. The member is now your client." : "Request declined.";
            return RedirectToAction("Requests");
        }

        [HttpPost]
        public async Task<IActionResult> Invite(string email)
        {
            var member = await _fb.GetUserByEmailAsync((email ?? "").Trim().ToLowerInvariant());
            if (member == null || member.Role != "Member" || !member.IsActive)
                TempData["Error"] = "No active member was found with that email.";
            else if (member.TrainerId == Uid)
                TempData["Error"] = "This member is already your client.";
            else
            {
                var error = await _fb.CreateRequestAsync(member.Id, Uid, "Trainer");
                if (error != null) TempData["Error"] = error;
                else TempData["Success"] = $"Invitation sent to {member.FullName}.";
            }
            return RedirectToAction("Requests");
        }
    }
}

