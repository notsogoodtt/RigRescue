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
        private readonly IWebHostEnvironment _env;

        public TicketController(
            AppDbContext context,
            UserManager<ApplicationUser> userManager,
            IWebHostEnvironment env)
        {
            _context = context;
            _userManager = userManager;
            _env = env;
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

            var clientUser = !string.IsNullOrEmpty(request.ClientId)
                ? await _userManager.FindByIdAsync(request.ClientId)
                : null;
            var techUser = !string.IsNullOrEmpty(request.TechnicianProfile?.UserId)
                ? await _userManager.FindByIdAsync(request.TechnicianProfile.UserId)
                : null;

            ViewBag.ClientPhone = clientUser?.PhoneNumber;
            ViewBag.TechnicianPhone = techUser?.PhoneNumber;
            ViewBag.CurrentUserId = userId;
            ViewBag.IsClient = isClient;
            ViewBag.IsTechnician = isTechnician;
            ViewBag.BackController = isTechnician ? "Technician" : (isAdmin ? "Admin" : "Client");

            return View(request);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SendMessage(int serviceRequestId, string? messageText, IFormFile? attachment)
        {
            var hasText = !string.IsNullOrWhiteSpace(messageText);
            var hasFile = attachment != null && attachment.Length > 0;

            if (!hasText && !hasFile)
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

            string? savedFileName = null;
            string? originalFileName = null;

            if (hasFile && attachment != null)
            {
                const long maxBytes = 5 * 1024 * 1024; // 5 MB
                var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".txt" };
                var extension = Path.GetExtension(attachment.FileName).ToLowerInvariant();

                if (!allowedExtensions.Contains(extension))
                {
                    TempData["Error"] = "Only .jpg, .jpeg, .png photos or .txt (DxDiag) files can be uploaded.";
                    return RedirectToAction("Details", new { id = serviceRequestId });
                }

                if (attachment.Length > maxBytes)
                {
                    TempData["Error"] = "Attachment must be 5 MB or smaller.";
                    return RedirectToAction("Details", new { id = serviceRequestId });
                }

                var uploadsFolder = Path.Combine(_env.WebRootPath, "uploads", "tickets");
                Directory.CreateDirectory(uploadsFolder);

                savedFileName = $"{Guid.NewGuid()}{extension}";
                originalFileName = Path.GetFileName(attachment.FileName);

                var filePath = Path.Combine(uploadsFolder, savedFileName);
                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await attachment.CopyToAsync(stream);
                }
            }

            var message = new TicketMessage
            {
                ServiceRequestId = serviceRequestId,
                SenderId = currentUser.Id,
                SenderName = isTechnician
                    ? (request.TechnicianProfile?.Name ?? currentUser.Email ?? "Technician")
                    : (!string.IsNullOrWhiteSpace(request.ClientName) ? request.ClientName : (currentUser.Email ?? "Client")),
                SenderRole = isTechnician ? "Technician" : "Client",
                MessageText = hasText ? messageText!.Trim() : string.Empty,
                AttachmentPath = savedFileName,
                AttachmentName = originalFileName,
                SentAt = DateTime.Now
            };

            _context.TicketMessages.Add(message);
            await _context.SaveChangesAsync();

            return RedirectToAction("Details", new { id = serviceRequestId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetPriceQuote(int serviceRequestId, decimal? estimatedPrice)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var request = await _context.ServiceRequests
                .Include(r => r.TechnicianProfile)
                .FirstOrDefaultAsync(r => r.Id == serviceRequestId);

            if (request == null || request.TechnicianProfile?.UserId != currentUser.Id)
            {
                return Forbid();
            }

            if (request.Status == "Completed" || request.Status == "Declined")
            {
                TempData["Error"] = "Cannot update the price quote on a closed ticket.";
                return RedirectToAction("Details", new { id = serviceRequestId });
            }

            if (!estimatedPrice.HasValue || estimatedPrice.Value < 0 || estimatedPrice.Value > 100000)
            {
                TempData["Error"] = "Please enter a valid price quote between ₱0 and ₱100,000.";
                return RedirectToAction("Details", new { id = serviceRequestId });
            }

            request.EstimatedPrice = Math.Round(estimatedPrice.Value, 2);
            await _context.SaveChangesAsync();

            TempData["Success"] = $"Agreed service fee updated to ₱{request.EstimatedPrice.Value:N2} (paid off-platform).";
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