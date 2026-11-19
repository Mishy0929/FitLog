using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;

namespace FitLog.Controllers
{
    public abstract class AppController : Controller
    {
        protected string Uid => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
        protected static DateTime AsUtcDate(DateTime d) => DateTime.SpecifyKind(d.Date, DateTimeKind.Utc);
    }
}