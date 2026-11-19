using FirebaseAdmin.Auth;
using FitLog.Data;
using FitLog.Models;
using FitLog.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitLog.Controllers
{
    [Authorize]
    public class ProfileController : AppController
    {
        private static readonly string[] Levels = { "", "Beginner", "Intermediate", "Advanced" };

        private readonly FirebaseService _fb;
        public ProfileController(FirebaseService fb) { _fb = fb; }

        private async Task FillAsync(User u)
        {
            ViewBag.Role = u.Role;
            ViewBag.Applied = u.RequestedTrainer;
            ViewBag.TrainerName = u.TrainerId == null ? null : (await _fb.GetUserAsync(u.TrainerId))?.FullName;
        }

        private static ProfileForm ToForm(User u) => new()
        {
            FullName = u.FullName,
            Email = u.Email,
            Phone = u.Phone,
            Bio = u.Bio,
            Goal = u.Goal,
            Level = u.Level,
            HeightCm = u.HeightCm,
            WeightKg = u.WeightKg,
            Specialization = u.Specialization,
            YearsExperience = u.YearsExperience,
            Certifications = u.Certifications
        };

        // ---------- my profile ----------
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var user = await _fb.GetUserAsync(Uid);
            if (user == null) return RedirectToAction("Login", "Auth");
            await FillAsync(user);
            return View(ToForm(user));
        }

        [HttpPost]
        public async Task<IActionResult> Index(ProfileForm m)
        {
            var user = await _fb.GetUserAsync(Uid);
            if (user == null) return RedirectToAction("Login", "Auth");

            var name = (m.FullName ?? "").Trim();
            var email = (m.Email ?? "").Trim().ToLowerInvariant();

            if (name.Length < 2 || name.Length > 100) ModelState.AddModelError("FullName", "Full name must be 2 to 100 characters.");
            if (!new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(email))
                ModelState.AddModelError("Email", "Enter a valid email address.");
            if ((m.Phone?.Length ?? 0) > 30) ModelState.AddModelError("Phone", "Phone can be at most 30 characters.");
            if ((m.Bio?.Length ?? 0) > 500) ModelState.AddModelError("Bio", "Bio can be at most 500 characters.");
            if ((m.Goal?.Length ?? 0) > 200) ModelState.AddModelError("Goal", "Goal can be at most 200 characters.");
            if (!Levels.Contains(m.Level ?? "")) ModelState.AddModelError("Level", "Choose a valid level.");
            if (m.HeightCm.HasValue && (m.HeightCm < 50 || m.HeightCm > 250)) ModelState.AddModelError("HeightCm", "Height must be between 50 and 250 cm.");
            if (m.WeightKg.HasValue && (m.WeightKg < 20 || m.WeightKg > 400)) ModelState.AddModelError("WeightKg", "Weight must be between 20 and 400 kg.");
            if (m.YearsExperience.HasValue && (m.YearsExperience < 0 || m.YearsExperience > 60)) ModelState.AddModelError("YearsExperience", "Years of experience must be between 0 and 60.");
            if ((m.Specialization?.Length ?? 0) > 100) ModelState.AddModelError("Specialization", "Specialization can be at most 100 characters.");
            if ((m.Certifications?.Length ?? 0) > 300) ModelState.AddModelError("Certifications", "Certifications can be at most 300 characters.");

            bool emailChanged = !email.Equals(user.Email, StringComparison.OrdinalIgnoreCase);
            if (ModelState.IsValid && emailChanged)
            {
                var other = await _fb.GetUserByEmailAsync(email);
                if (other != null && other.Id != Uid) ModelState.AddModelError("Email", "Another account already uses this email.");
            }

            if (ModelState.IsValid)
            {
                try
                {
                    if (emailChanged) await _fb.UpdateAuthProfileAsync(Uid, name, email);
                    else if (name != user.FullName) await _fb.UpdateAuthNameAsync(Uid, name);
                }
                catch (FirebaseAuthException)
                {
                    ModelState.AddModelError("Email", "The email could not be updated. Please try another one.");
                }
            }

            if (!ModelState.IsValid)
            {
                await FillAsync(user);
                return View(m);
            }

            user.FullName = name;
            user.Email = email;
            user.Phone = (m.Phone ?? "").Trim();
            user.Bio = (m.Bio ?? "").Trim();
            if (user.Role == "Trainer")
            {
                user.Specialization = (m.Specialization ?? "").Trim();
                user.YearsExperience = m.YearsExperience;
                user.Certifications = (m.Certifications ?? "").Trim();
            }
            else
            {
                user.Goal = (m.Goal ?? "").Trim();
                user.Level = m.Level ?? "";
                user.HeightCm = m.HeightCm;
                user.WeightKg = m.WeightKg;
            }
            user.UpdatedAt = DateTime.UtcNow;

            await _fb.SaveUserAsync(user);
            await AuthHelper.SignInAsync(HttpContext, user);   // refresh the name in the sign-in cookie

            TempData["Success"] = "Profile saved.";
            return RedirectToAction("Index");
        }

        // ---------- members: my trainer and connection requests ----------
        [HttpGet]
        public async Task<IActionResult> Trainer()
        {
            var user = await _fb.GetUserAsync(Uid);
            if (user == null) return RedirectToAction("Login", "Auth");

            return View(new TrainerPageModel
            {
                Trainer = user.TrainerId == null ? null : await _fb.GetUserAsync(user.TrainerId),
                Trainers = await _fb.GetTrainersAsync(),
                Requests = await _fb.GetRequestsForAsync(Uid),
                Applied = user.RequestedTrainer
            });
        }

        [HttpPost]
        public async Task<IActionResult> RequestTrainer(string trainerId)
        {
            var trainer = await _fb.GetUserAsync(trainerId ?? "");
            if (trainer == null || trainer.Role != "Trainer" || !trainer.IsActive)
            {
                TempData["Error"] = "That trainer is not available.";
                return RedirectToAction("Trainer");
            }

            var error = await _fb.CreateRequestAsync(Uid, trainer.Id, "Client");
            if (error != null) TempData["Error"] = error;
            else TempData["Success"] = $"Request sent to {trainer.FullName}.";
            return RedirectToAction("Trainer");
        }

        // A member answers a trainer's invitation.
        [HttpPost]
        public async Task<IActionResult> Respond(string id, bool accept)
        {
            var req = await _fb.GetRequestAsync(id ?? "");
            if (req == null || req.ClientId != Uid || req.Status != "Pending" || req.InitiatedBy != "Trainer")
                return NotFound();

            await _fb.RespondToRequestAsync(req, accept);
            TempData["Success"] = accept ? "You are now connected with your trainer." : "Invitation declined.";
            return RedirectToAction("Trainer");
        }

        [HttpPost]
        public async Task<IActionResult> RemoveTrainer()
        {
            var user = await _fb.GetUserAsync(Uid);
            if (user == null) return NotFound();
            user.TrainerId = null;
            user.UpdatedAt = DateTime.UtcNow;
            await _fb.SaveUserAsync(user);
            TempData["Success"] = "You are no longer connected to a trainer.";
            return RedirectToAction("Trainer");
        }

        // A member asks the Admin to approve them as a trainer.
        [HttpPost]
        public async Task<IActionResult> ApplyTrainer()
        {
            var user = await _fb.GetUserAsync(Uid);
            if (user == null || user.Role != "Member") return NotFound();
            user.RequestedTrainer = true;
            user.UpdatedAt = DateTime.UtcNow;
            await _fb.SaveUserAsync(user);
            TempData["Success"] = "Your trainer application was sent to the Admin.";
            return RedirectToAction("Index");
        }
    }
}