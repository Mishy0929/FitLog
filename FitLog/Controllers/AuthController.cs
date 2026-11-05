using System.Security.Claims;
using FirebaseAdmin.Auth;
using FitLog.Data;
using FitLog.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;

namespace FitLog.Controllers
{
    public class AuthController : Controller
    {
        private readonly FirebaseService _fb;
        public AuthController(FirebaseService fb) => _fb = fb;

        [HttpGet]
        public IActionResult Login()
        {
            if (User.Identity?.IsAuthenticated ?? false) return RedirectToAction("Index", "Home");
            return View();
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(string email, string password)
        {
            var uid = await _fb.SignInAsync(email, password);
            var user = uid == null ? null : await _fb.GetUserAsync(uid);
            if (user == null)
            {
                ViewBag.Error = "Invalid email or password";
                return View();
            }
            await SignInCookie(user);
            return RedirectToAction("Index", "Home");
        }

        [HttpGet]
        public IActionResult Register()
        {
            if (User.Identity?.IsAuthenticated ?? false) return RedirectToAction("Index", "Home");
            return View();
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(string fullName, string email, string password, string role)
        {
            if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            {
                ViewBag.Error = "All fields are required";
                return View();
            }
            if (password.Length < 6)
            {
                ViewBag.Error = "Password must be at least 6 characters";
                return View();
            }

            // only two roles are allowed; anything else becomes a normal client
            role = role == "Trainer" ? "Trainer" : "User";

            try
            {
                var user = await _fb.RegisterAsync(fullName, email, password, role);
                await SignInCookie(user);
                return RedirectToAction("Index", "Home");
            }
            catch (FirebaseAuthException ex) when (ex.AuthErrorCode == AuthErrorCode.EmailAlreadyExists)
            {
                ViewBag.Error = "Email already registered";
                return View();
            }
        }

        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction("Index", "Home");
        }

        private Task SignInCookie(User user)
        {
            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, user.Id),
                new(ClaimTypes.Name, user.FullName),
                new(ClaimTypes.Email, user.Email),
                new(ClaimTypes.Role, user.Role)
            };
            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            return HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));
        }
    }
}