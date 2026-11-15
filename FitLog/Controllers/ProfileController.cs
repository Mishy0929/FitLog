using System.Security.Claims;
using FitLog.Data;
using FitLog.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitLog.Controllers
{
    [Authorize]
    public class ProfileController : Controller
    {
        private readonly FirebaseService _fb;
        public ProfileController(FirebaseService fb) => _fb = fb;

        private string Uid => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        // READ (own profile)
        public async Task<IActionResult> Index()
        {
            var me = await _fb.GetUserAsync(Uid);
            if (me == null) return RedirectToAction("Logout", "Auth");
            if (!me.ProfileCompleted) return RedirectToAction(nameof(Create));

            ViewBag.Trainer = me.Role != "Trainer" && !string.IsNullOrEmpty(me.TrainerId)
                ? await _fb.GetUserAsync(me.TrainerId) : null;
            ViewBag.ClientCount = me.Role == "Trainer" ? (await _fb.GetClientsOfTrainerAsync(Uid)).Count : 0;
            return View(me);
        }

        // READ (trainer viewing a connected client, or client viewing their trainer)
        public async Task<IActionResult> Details(string id)
        {
            var me = await _fb.GetUserAsync(Uid);
            var other = await _fb.GetUserAsync(id);
            if (me == null || other == null) return NotFound();

            bool allowed = id == Uid
                || (me.Role == "Trainer" && other.TrainerId == Uid)
                || (me.Role != "Trainer" && me.TrainerId == id);
            if (!allowed) return Forbid();

            return View("Index", other);
        }

        // CREATE
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            var me = await _fb.GetUserAsync(Uid);
            if (me == null) return RedirectToAction("Logout", "Auth");
            if (me.ProfileCompleted) return RedirectToAction(nameof(Edit));

            var vm = ToForm(me);
            vm.IsNew = true;
            return View("Edit", vm);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public Task<IActionResult> Create(ProfileFormViewModel vm) => Save(vm, true);

        // UPDATE
        [HttpGet]
        public async Task<IActionResult> Edit()
        {
            var me = await _fb.GetUserAsync(Uid);
            if (me == null) return RedirectToAction("Logout", "Auth");
            return View(ToForm(me));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public Task<IActionResult> Edit(ProfileFormViewModel vm) => Save(vm, false);

        private async Task<IActionResult> Save(ProfileFormViewModel vm, bool isNew)
        {
            var me = await _fb.GetUserAsync(Uid);
            if (me == null) return RedirectToAction("Logout", "Auth");

            vm.Role = me.Role;
            vm.Email = me.Email;
            vm.IsNew = isNew;
            if (!ModelState.IsValid) return View("Edit", vm);

            var fields = new Dictionary<string, object?>
            {
                ["FullName"] = vm.FullName.Trim(),
                ["Phone"] = vm.Phone?.Trim(),
                ["Bio"] = vm.Bio?.Trim(),
                ["ProfileCompleted"] = true
            };

            if (me.Role == "Trainer")
            {
                fields["Specialty"] = vm.Specialty;
                fields["YearsExperience"] = vm.YearsExperience;
                fields["Certifications"] = vm.Certifications?.Trim();
                fields["Rate"] = vm.Rate;
            }
            else
            {
                fields["Goal"] = vm.Goal;
                fields["FitnessLevel"] = vm.FitnessLevel;
                fields["HeightCm"] = vm.HeightCm;
                fields["WeightKg"] = vm.WeightKg;
            }

            await _fb.UpdateProfileAsync(Uid, fields);
            await RefreshSignInAsync(Uid, vm.FullName.Trim(), me.Role, me.Email);

            TempData["SuccessMessage"] = isNew ? "Profile created. Welcome to FitLog!" : "Profile updated.";
            return RedirectToAction(nameof(Index));
        }

        // DELETE
        [HttpGet]
        public IActionResult Delete() => View(new DeleteAccountViewModel());

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(DeleteAccountViewModel vm)
        {
            if (!string.Equals(vm.Confirm?.Trim(), "DELETE", StringComparison.Ordinal))
            {
                ModelState.AddModelError(nameof(vm.Confirm), "Type DELETE (all capitals) to confirm.");
                return View(vm);
            }

            await _fb.DeleteAccountAsync(Uid);
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            TempData["SuccessMessage"] = "Your account has been deleted.";
            return RedirectToAction("Index", "Home");
        }

        private static ProfileFormViewModel ToForm(User u)
        {
            return new ProfileFormViewModel
            {
                Role = u.Role,
                Email = u.Email,
                FullName = u.FullName,
                Phone = u.Phone,
                Bio = u.Bio,
                Goal = u.Goal,
                FitnessLevel = u.FitnessLevel,
                HeightCm = u.HeightCm,
                WeightKg = u.WeightKg,
                Specialty = u.Specialty,
                YearsExperience = u.YearsExperience,
                Certifications = u.Certifications,
                Rate = u.Rate
            };
        }

        private async Task RefreshSignInAsync(string uid, string name, string role, string email)
        {
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, uid),
                new Claim(ClaimTypes.Name, name),
                new Claim(ClaimTypes.Email, email),
                new Claim(ClaimTypes.Role, role)
            };
            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));
        }
    }
}