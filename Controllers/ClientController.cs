using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RigRescue.Data;
using RigRescue.Models;

namespace RigRescue.Controllers
{
    [Authorize(Roles = "Client")]
    public class ClientController : Controller
    {
        private readonly AppDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IWebHostEnvironment _env;

        public ClientController(
            AppDbContext context,
            UserManager<ApplicationUser> userManager,
            IWebHostEnvironment env)
        {
            _context = context;
            _userManager = userManager;
            _env = env;
        }

        public async Task<IActionResult> Dashboard(string? searchLocation, string? specialty, string? sortBy)
        {
            var baseQuery = _context.TechnicianProfiles
                                    .Include(t => t.Reviews)
                                    .Where(t => t.IsVerified && t.IsActive);

            var specialties = await baseQuery
                .Where(t => !string.IsNullOrWhiteSpace(t.Specialty))
                .Select(t => t.Specialty)
                .Distinct()
                .OrderBy(s => s)
                .ToListAsync();

            var filteredQuery = baseQuery;

            if (!string.IsNullOrWhiteSpace(searchLocation))
            {
                var searchLower = searchLocation.Trim().ToLower();
                filteredQuery = filteredQuery.Where(t => t.Location.ToLower().Contains(searchLower));
            }

            if (!string.IsNullOrWhiteSpace(specialty))
            {
                var specialtyLower = specialty.Trim().ToLower();
                filteredQuery = filteredQuery.Where(t => t.Specialty.ToLower() == specialtyLower);
            }

            var technicians = await filteredQuery.ToListAsync();

            technicians = sortBy switch
            {
                "highest_rated" => technicians
                    .OrderByDescending(t => t.Reviews != null && t.Reviews.Any() ? t.Reviews.Average(r => r.Rating) : 0)
                    .ThenByDescending(t => t.Reviews?.Count ?? 0)
                    .ThenBy(t => t.Name)
                    .ToList(),
                "most_reviewed" => technicians
                    .OrderByDescending(t => t.Reviews?.Count ?? 0)
                    .ThenByDescending(t => t.Reviews != null && t.Reviews.Any() ? t.Reviews.Average(r => r.Rating) : 0)
                    .ThenBy(t => t.Name)
                    .ToList(),
                _ => technicians
                    .OrderBy(t => t.Name)
                    .ToList()
            };

            var currentUser = await _userManager.GetUserAsync(User);
            var userId = currentUser?.Id ?? _userManager.GetUserId(User);

            var myRequests = await _context.ServiceRequests
                                           .Include(r => r.TechnicianProfile)
                                           .Include(r => r.Review)
                                           .Where(r => r.ClientId == userId)
                                           .OrderByDescending(r => r.RequestDate)
                                           .ToListAsync();

            ViewBag.MyRequests = myRequests;
            ViewBag.Specialties = specialties;
            ViewBag.SearchLocation = searchLocation;
            ViewBag.SelectedSpecialty = specialty;
            ViewBag.SortBy = sortBy;
            ViewBag.ClientLocation = currentUser?.Location;

            return View(technicians);
        }

        [HttpGet]
        public async Task<IActionResult> EditProfile()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToAction("Login", "Account");
            }

            return View(user);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditProfile(string location, string? phoneNumber)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToAction("Login", "Account");
            }

            if (string.IsNullOrWhiteSpace(location))
            {
                ModelState.AddModelError("Location", "Please enter your City or Barangay.");
                return View(user);
            }

            user.Location = location.Trim();
            user.PhoneNumber = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim();

            var result = await _userManager.UpdateAsync(user);
            if (!result.Succeeded)
            {
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }
                return View(user);
            }

            TempData["ProfileMessage"] = "Your profile and address have been updated.";
            return RedirectToAction("Dashboard");
        }

        [HttpPost]
        public async Task<IActionResult> RequestConsult(int technicianId, string issueDescription, IFormFile? attachment)
        {
            string? savedFileName = null;
            string? originalFileName = null;

            if (attachment != null && attachment.Length > 0)
            {
                const long maxBytes = 5 * 1024 * 1024; // 5 MB
                var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".txt" };
                var extension = Path.GetExtension(attachment.FileName).ToLowerInvariant();

                if (!allowedExtensions.Contains(extension))
                {
                    TempData["Error"] = "Only .jpg, .jpeg, .png photos or .txt (DxDiag) files can be attached.";
                    return RedirectToAction("Dashboard");
                }

                if (attachment.Length > maxBytes)
                {
                    TempData["Error"] = "Attachment must be 5 MB or smaller.";
                    return RedirectToAction("Dashboard");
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

            var clientName = User.Identity?.Name ?? "Client";

            var newRequest = new ServiceRequest
            {
                ClientId = _userManager.GetUserId(User) ?? string.Empty,
                ClientName = clientName.Split('@')[0],
                TechnicianProfileId = technicianId,
                IssueDescription = issueDescription.Trim(),
                Status = "Consult Request",
                RequestDate = DateTime.Now,
                AttachmentPath = savedFileName,
                AttachmentName = originalFileName
            };

            _context.ServiceRequests.Add(newRequest);
            await _context.SaveChangesAsync();

            TempData["ProfileMessage"] = "Consultation request sent!";
            return RedirectToAction("Dashboard");
        }

        [HttpPost]
        public async Task<IActionResult> CancelRequest(int requestId)
        {
            var userId = _userManager.GetUserId(User);
            var requestToDelete = await _context.ServiceRequests.FindAsync(requestId);

            if (requestToDelete != null
                && requestToDelete.ClientId == userId
                && (requestToDelete.Status == "Pending" || requestToDelete.Status == "Consult Request" || requestToDelete.Status == "Accepted"))
            {
                _context.ServiceRequests.Remove(requestToDelete);
                await _context.SaveChangesAsync();
            }

            return RedirectToAction("Dashboard");
        }

        [HttpGet]
        public async Task<IActionResult> EditRequest(int requestId)
        {
            var userId = _userManager.GetUserId(User);
            var request = await _context.ServiceRequests
                                        .Include(r => r.TechnicianProfile)
                                        .FirstOrDefaultAsync(r => r.Id == requestId && r.ClientId == userId);

            if (request == null || (request.Status != "Pending" && request.Status != "Consult Request"))
            {
                return RedirectToAction("Dashboard");
            }

            return View(request);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditRequest(int requestId, string issueDescription)
        {
            var userId = _userManager.GetUserId(User);
            var request = await _context.ServiceRequests
                                        .FirstOrDefaultAsync(r => r.Id == requestId && r.ClientId == userId);

            if (request != null
                && (request.Status == "Pending" || request.Status == "Consult Request")
                && !string.IsNullOrWhiteSpace(issueDescription))
            {
                request.IssueDescription = issueDescription.Trim();
                await _context.SaveChangesAsync();
            }

            return RedirectToAction("Dashboard");
        }
    }
}