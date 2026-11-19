using FirebaseAdmin.Auth;
using FitLog.Data;
using FitLog.Models;
using FitLog.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitLog.Controllers
{
    public class AuthController : AppController
    {
        private readonly FirebaseService _fb;
        public AuthController(FirebaseService fb) { _fb = fb; }

        // ---------- login ----------
        [HttpGet]
        public IActionResult Login() =>
            User.Identity?.IsAuthenticated == true ? RedirectToAction("Index", "Home") : View(new LoginForm());

        [HttpPost]
        public async Task<IActionResult> Login(LoginForm m)
        {
            if (!ModelState.IsValid) return View(m);

            var (uid, error) = await _fb.SignInAsync(m.Email!.Trim().ToLowerInvariant(), m.Password!);
            if (uid == null)
            {
                ModelState.AddModelError("", error == "disabled"
                    ? "This account has been deactivated. Please contact an administrator."
                    : "Invalid email or password.");
                return View(m);
            }

            var user = await _fb.GetUserAsync(uid);
            if (user == null)
            {
                ModelState.AddModelError("", "Your profile could not be found. Please contact an administrator.");
                return View(m);
            }
            if (!user.IsActive)
            {
                ModelState.AddModelError("", "This account has been deactivated. Please contact an administrator.");
                return View(m);
            }

            await AuthHelper.SignInAsync(HttpContext, user);
            return user.MustChangePassword ? RedirectToAction("ChangePassword") : RedirectToAction("Index", "Home");
        }

        // ---------- register ----------
        [HttpGet]
        public IActionResult Register() =>
            User.Identity?.IsAuthenticated == true ? RedirectToAction("Index", "Home") : View(new RegisterForm());

        [HttpPost]
        public async Task<IActionResult> Register(RegisterForm m)
        {
            var email = (m.Email ?? "").Trim().ToLowerInvariant();

            var pwError = PasswordRules.Check(m.Password);
            if (pwError != null) ModelState.AddModelError("Password", pwError);

            if (ModelState.IsValid && await _fb.GetUserByEmailAsync(email) != null)
                ModelState.AddModelError("Email", "An account with this email already exists.");

            if (!ModelState.IsValid) return View(m);

            try
            {
                var user = await _fb.CreateAccountAsync(m.FullName!.Trim(), email, m.Password!, "Member",
                    null, false, m.ApplyAsTrainer);
                await AuthHelper.SignInAsync(HttpContext, user);
                TempData["Success"] = m.ApplyAsTrainer
                    ? "Welcome to FitLog! Your trainer application is waiting for Admin approval."
                    : "Welcome to FitLog!";
                return RedirectToAction("Index", "Home");
            }
            catch (FirebaseAuthException)
            {
                ModelState.AddModelError("", "The account could not be created. The email may already be registered.");
                return View(m);
            }
        }

        // ---------- logout ----------
        [HttpPost, Authorize]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction("Login");
        }

        // ---------- change password ----------
        [HttpGet, Authorize]
        public IActionResult ChangePassword() => View(new ChangePasswordForm());

        [HttpPost, Authorize]
        public async Task<IActionResult> ChangePassword(ChangePasswordForm m)
        {
            var user = await _fb.GetUserAsync(Uid);
            if (user == null) return RedirectToAction("Login");

            var pwError = PasswordRules.Check(m.NewPassword);
            if (pwError != null) ModelState.AddModelError("NewPassword", pwError);
            if (ModelState.IsValid && m.NewPassword == m.CurrentPassword)
                ModelState.AddModelError("NewPassword", "The new password must be different from the current one.");

            if (ModelState.IsValid)
            {
                var (uid, _) = await _fb.SignInAsync(user.Email, m.CurrentPassword!);
                if (uid == null) ModelState.AddModelError("CurrentPassword", "The current password is not correct.");
            }
            if (!ModelState.IsValid) return View(new ChangePasswordForm());

            await _fb.SetPasswordAsync(user.Id, m.NewPassword!);
            user.MustChangePassword = false;
            user.UpdatedAt = DateTime.UtcNow;
            await _fb.SaveUserAsync(user);
            await AuthHelper.SignInAsync(HttpContext, user);

            TempData["Success"] = "Your password has been changed.";
            return RedirectToAction("Index", "Home");
        }

        public IActionResult AccessDenied() => View();
    }
}