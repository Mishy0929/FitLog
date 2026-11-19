using FirebaseAdmin.Auth;
using FitLog.Data;
using FitLog.Models;
using FitLog.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitLog.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminController : AppController
    {
        private static readonly string[] Roles = { "Member", "Trainer", "Admin" };

        private readonly FirebaseService _fb;
        public AdminController(FirebaseService fb) { _fb = fb; }

        // ---------- all users ----------
        public async Task<IActionResult> Index(string? role, string? q)
        {
            var users = (await _fb.GetUsersByRoleAsync("Member"))
                .Concat(await _fb.GetUsersByRoleAsync("User"))     // older accounts, read as Member
                .Concat(await _fb.GetUsersByRoleAsync("Trainer"))
                .Concat(await _fb.GetUsersByRoleAsync("Admin"))
                .GroupBy(u => u.Id).Select(g => g.First()).ToList();

            var trainers = users.Where(u => u.Role == "Trainer").OrderBy(u => u.FullName).ToList();

            var list = users.AsEnumerable();
            if (!string.IsNullOrEmpty(role)) list = list.Where(u => u.Role == role);
            if (!string.IsNullOrWhiteSpace(q))
                list = list.Where(u => u.FullName.Contains(q.Trim(), StringComparison.OrdinalIgnoreCase)
                                    || u.Email.Contains(q.Trim(), StringComparison.OrdinalIgnoreCase));

            return View(new AdminIndexModel
            {
                Users = list.OrderBy(u => u.Role).ThenBy(u => u.FullName).ToList(),
                Trainers = trainers.Where(t => t.IsActive).ToList(),
                TrainerNames = trainers.ToDictionary(t => t.Id, t => t.FullName),
                Role = role,
                Q = q,
                SelfId = Uid
            });
        }

        // ---------- create an account with a temporary password ----------
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            ViewBag.Trainers = await _fb.GetTrainersAsync();
            return View(new AdminCreateForm());
        }

        [HttpPost]
        public async Task<IActionResult> Create(AdminCreateForm m)
        {
            var name = (m.FullName ?? "").Trim();
            var email = (m.Email ?? "").Trim().ToLowerInvariant();

            if (name.Length < 2 || name.Length > 100) ModelState.AddModelError("", "Full name must be 2 to 100 characters.");
            if (!new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(email))
                ModelState.AddModelError("", "Enter a valid email address.");
            if (!Roles.Contains(m.Role)) ModelState.AddModelError("", "Choose a role.");
            if (ModelState.IsValid && await _fb.GetUserByEmailAsync(email) != null)
                ModelState.AddModelError("", "An account with this email already exists.");

            string? trainerId = null;
            if (ModelState.IsValid && m.Role == "Member" && !string.IsNullOrEmpty(m.TrainerId))
            {
                var t = await _fb.GetUserAsync(m.TrainerId);
                if (t == null || t.Role != "Trainer" || !t.IsActive) ModelState.AddModelError("", "Choose a valid trainer.");
                else trainerId = t.Id;
            }

            if (!ModelState.IsValid)
            {
                ViewBag.Trainers = await _fb.GetTrainersAsync();
                return View(m);
            }

            var temp = PasswordRules.Generate();
            try
            {
                await _fb.CreateAccountAsync(name, email, temp, m.Role!, trainerId, mustChangePassword: true);
            }
            catch (FirebaseAuthException)
            {
                ModelState.AddModelError("", "The account could not be created. The email may already be registered.");
                ViewBag.Trainers = await _fb.GetTrainersAsync();
                return View(m);
            }

            TempData["Temp"] = $"{email}|{temp}";
            return RedirectToAction("Index");
        }

        // ---------- activate / deactivate (data is kept) ----------
        [HttpPost]
        public async Task<IActionResult> SetActive(string id, bool active)
        {
            if (id == Uid)
            {
                TempData["Error"] = "You cannot deactivate your own account.";
                return RedirectToAction("Index");
            }
            var user = await _fb.GetUserAsync(id ?? "");
            if (user == null) return NotFound();

            await _fb.SetActiveAsync(user.Id, active);
            TempData["Success"] = active ? $"{user.FullName} can sign in again." : $"{user.FullName} has been deactivated.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        public async Task<IActionResult> ResetPassword(string id)
        {
            var user = await _fb.GetUserAsync(id ?? "");
            if (user == null) return NotFound();

            var temp = PasswordRules.Generate();
            await _fb.SetPasswordAsync(user.Id, temp);
            user.MustChangePassword = true;
            user.UpdatedAt = DateTime.UtcNow;
            await _fb.SaveUserAsync(user);

            TempData["Temp"] = $"{user.Email}|{temp}";
            return RedirectToAction("Index");
        }

        [HttpPost]
        public async Task<IActionResult> AssignTrainer(string id, string? trainerId)
        {
            var user = await _fb.GetUserAsync(id ?? "");
            if (user == null || user.Role != "Member") return NotFound();

            if (string.IsNullOrEmpty(trainerId)) user.TrainerId = null;
            else
            {
                var t = await _fb.GetUserAsync(trainerId);
                if (t == null || t.Role != "Trainer" || !t.IsActive) return NotFound();
                user.TrainerId = t.Id;
            }
            user.UpdatedAt = DateTime.UtcNow;
            await _fb.SaveUserAsync(user);
            TempData["Success"] = "Trainer updated.";
            return RedirectToAction("Index");
        }

        // ---------- trainer applications ----------
        public async Task<IActionResult> Applicants() => View(await _fb.GetApplicantsAsync());

        [HttpPost]
        public async Task<IActionResult> Approve(string id)
        {
            var user = await _fb.GetUserAsync(id ?? "");
            if (user == null) return NotFound();
            user.Role = "Trainer";
            user.RequestedTrainer = false;
            user.TrainerId = null;
            user.UpdatedAt = DateTime.UtcNow;
            await _fb.SaveUserAsync(user);
            TempData["Success"] = $"{user.FullName} is now a trainer (they see the change after their next sign-in).";
            return RedirectToAction("Applicants");
        }

        [HttpPost]
        public async Task<IActionResult> Reject(string id)
        {
            var user = await _fb.GetUserAsync(id ?? "");
            if (user == null) return NotFound();
            user.RequestedTrainer = false;
            user.UpdatedAt = DateTime.UtcNow;
            await _fb.SaveUserAsync(user);
            TempData["Success"] = "Application rejected.";
            return RedirectToAction("Applicants");
        }
    }
}