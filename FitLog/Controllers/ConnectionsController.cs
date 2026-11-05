using System.Security.Claims;
using FitLog.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitLog.Controllers
{
    [Authorize]
    public class ConnectionsController : Controller
    {
        private readonly FirebaseService _fb;
        public ConnectionsController(FirebaseService fb) => _fb = fb;

        private string Uid => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        private bool IsTrainer => User.IsInRole("Trainer");

        // Main page: requests + (client: trainer list) + (trainer: my clients)
        public async Task<IActionResult> Index()
        {
            ViewBag.IsTrainer = IsTrainer;
            ViewBag.Requests = await _fb.GetRequestsForAsync(Uid);
            if (IsTrainer)
                ViewBag.Clients = await _fb.GetClientsOfTrainerAsync(Uid);
            else
            {
                ViewBag.Trainers = await _fb.GetTrainersAsync();
                ViewBag.MyTrainerId = (await _fb.GetUserAsync(Uid))?.TrainerId;
            }
            return View();
        }

        // Client asks a trainer
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> RequestTrainer(string trainerId)
        {
            if (IsTrainer) return Forbid();
            var error = await _fb.CreateRequestAsync(Uid, trainerId, "Client");
            TempData["SuccessMessage"] = error ?? "Request sent! Waiting for the trainer to accept.";
            return RedirectToAction(nameof(Index));
        }

        // Trainer invites a client by email
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> InviteClient(string email)
        {
            if (!IsTrainer) return Forbid();
            var client = await _fb.GetUserByEmailAsync(email?.Trim() ?? "");
            if (client == null || client.Role == "Trainer")
                TempData["SuccessMessage"] = "No client account found with that email.";
            else
                TempData["SuccessMessage"] = await _fb.CreateRequestAsync(client.Id, Uid, "Trainer")
                                             ?? "Invitation sent! Waiting for the client to accept.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Respond(string id, bool accept)
        {
            var req = await _fb.GetRequestAsync(id);
            if (req == null || req.Status != "Pending") return NotFound();

            // only the person who did NOT send the request may answer it
            var allowed = req.InitiatedBy == "Client" ? req.TrainerId == Uid : req.ClientId == Uid;
            if (!allowed) return Forbid();

            await _fb.RespondToRequestAsync(req, accept);
            TempData["SuccessMessage"] = accept ? "Connection accepted!" : "Request declined.";
            return RedirectToAction(nameof(Index));
        }
    }
}