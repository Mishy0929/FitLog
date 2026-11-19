using System.Security.Claims;
using FitLog.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace FitLog.Services
{
    public static class AuthHelper
    {
        // Issues (or refreshes) the sign-in cookie with the user's current profile data.
        public static Task SignInAsync(HttpContext ctx, User u)
        {
            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, u.Id),
                new(ClaimTypes.Name, u.FullName),
                new(ClaimTypes.Email, u.Email),
                new(ClaimTypes.Role, u.Role)
            };
            if (u.MustChangePassword) claims.Add(new Claim("MustChange", "1"));

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            return ctx.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(identity), new AuthenticationProperties { IsPersistent = false });
        }
    }
}