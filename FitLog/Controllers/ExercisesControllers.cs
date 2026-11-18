using Microsoft.AspNetCore.Mvc;

namespace FitLog.Controllers
{
    public class ExercisesControllers : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}
