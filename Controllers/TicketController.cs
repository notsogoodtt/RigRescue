using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RigRescue.Data;
using RigRescue.Models;

namespace RigRescue.Controllers
{
    [Authorize]
    public class TicketController : Controller
    {
        private readonly AppDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public TicketController(AppDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var userId = _userManager.GetUserId(User);

            var request = await _context.ServiceRequests
                .Include(r => r.TechnicianProfile)
                .Include(r => r.Messages.OrderBy(m => m.SentAt))
                .Include(r => r.Review)
                .FirstOrDefaultAsync(r => r.Id == id);

            if (request == null)
            {
                return NotFound();
            }

            var isClient = request.ClientId == userId;
            var isTechnician = request.TechnicianProfile?.UserId == userId;
            var isAdmin = User.IsInRole("Admin");

            if (!isClient && !isTechnician && !isAdmin)
            {
                return Forbid();
            }

            ViewBag.CurrentUserId = userId;
            ViewBag.IsClient = isClient;
            ViewBag.IsTechnician = isTechnician;
            ViewBag.BackController = isTechnician ? "Technician" : (isAdmin ? "Admin" : "Client");

            return View(request);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SendMessage(int serviceRequestId, string messageText)
        {
            if (string.IsNullOrWhiteSpace(messageText))
            {
                return RedirectToAction("Details", new { id = serviceRequestId });
            }

            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var request = await _context.ServiceRequests
                .Include(r => r.TechnicianProfile)
                .FirstOrDefaultAsync(r => r.Id == serviceRequestId);

            if (request == null || request.Status == "Completed" || request.Status == "Declined")
            {
                return RedirectToAction("Details", new { id = serviceRequestId });
            }

            var isClient = request.ClientId == currentUser.Id;
            var isTechnician = request.TechnicianProfile?.UserId == currentUser.Id;

            if (!isClient && !isTechnician)
            {
                return Forbid();
            }

            var message = new TicketMessage
            {
                ServiceRequestId = serviceRequestId,
                SenderId = currentUser.Id,
                SenderName = isTechnician
                    ? (request.TechnicianProfile?.Name ?? currentUser.Email ?? "Technician")
                    : (!string.IsNullOrWhiteSpace(request.ClientName) ? request.ClientName : (currentUser.Email ?? "Client")),
                SenderRole = isTechnician ? "Technician" : "Client",
                MessageText = messageText.Trim(),
                SentAt = DateTime.Now
            };

            _context.TicketMessages.Add(message);
            await _context.SaveChangesAsync();

            return RedirectToAction("Details", new { id = serviceRequestId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SubmitReview(int serviceRequestId, int rating, string comment)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var request = await _context.ServiceRequests
                .Include(r => r.Review)
                .FirstOrDefaultAsync(r => r.Id == serviceRequestId);

            if (request == null || request.ClientId != currentUser.Id)
            {
                return Forbid();
            }

            if (request.Status != "Completed")
            {
                TempData["Error"] = "You can only review a completed service.";
                return RedirectToAction("Details", new { id = serviceRequestId });
            }

            if (request.Review != null)
            {
                TempData["Error"] = "You have already submitted a review for this ticket.";
                return RedirectToAction("Details", new { id = serviceRequestId });
            }

            if (rating < 1 || rating > 5 || string.IsNullOrWhiteSpace(comment))
            {
                TempData["Error"] = "Please select a rating between 1 and 5 stars and write a short comment.";
                return RedirectToAction("Details", new { id = serviceRequestId });
            }

            var review = new Review
            {
                ServiceRequestId = request.Id,
                TechnicianProfileId = request.TechnicianProfileId,
                ClientId = currentUser.Id,
                ClientName = !string.IsNullOrWhiteSpace(request.ClientName) ? request.ClientName : (currentUser.Email ?? "Client"),
                Rating = rating,
                Comment = comment.Trim(),
                CreatedAt = DateTime.Now
            };

            _context.Reviews.Add(review);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Thank you! Your review has been posted.";
            return RedirectToAction("Details", new { id = serviceRequestId });
        }
    }
}