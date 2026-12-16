using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RigRescue.Models;
using RigRescue.Data;

namespace RigRescue.Controllers
{
    [Authorize(Roles = "Technician")]
    public class TechnicianController : Controller
    {
        private readonly AppDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IWebHostEnvironment _env;

        public TechnicianController(AppDbContext context, UserManager<ApplicationUser> userManager, IWebHostEnvironment env)
        {
            _context = context;
            _userManager = userManager;
            _env = env;
        }

        public async Task<IActionResult> Dashboard()
        {
            var userId = _userManager.GetUserId(User);
            var myProfile = await _context.TechnicianProfiles.FirstOrDefaultAsync(t => t.UserId == userId);

            if (myProfile == null)
            {
                return RedirectToAction("SetupProfile");
            }

            var incomingRequests = await _context.ServiceRequests
                                                 .Where(r => r.TechnicianProfileId == myProfile.Id)
                                                 .ToListAsync();

            var clientAddresses = new Dictionary<string, string>();
            foreach (var req in incomingRequests)
            {
                if (!clientAddresses.ContainsKey(req.ClientId))
                {
                    var clientUser = await _userManager.FindByIdAsync(req.ClientId);
                    clientAddresses[req.ClientId] = clientUser?.Location ?? "Address not found";
                }
            }
            ViewBag.ClientAddresses = clientAddresses;

            ViewBag.TechnicianName = myProfile.Name;
            ViewBag.IsVerified = myProfile.IsVerified;
            ViewBag.IsActive = myProfile.IsActive;
            return View(incomingRequests);
        }

        [HttpGet]
        public IActionResult SetupProfile()
        {
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> SetupProfile(string name, string specialty, IFormFile studentIdFile)
        {
            if (studentIdFile == null || studentIdFile.Length == 0)
            {
                ModelState.AddModelError("", "You must upload a valid Student ID to continue.");
                return View();
            }

            var allowedExtensions = new[] { ".jpg", ".jpeg", ".png" };
            var extension = Path.GetExtension(studentIdFile.FileName).ToLowerInvariant();
            if (!allowedExtensions.Contains(extension))
            {
                ModelState.AddModelError("", "Only .jpg, .jpeg, and .png Student ID images are allowed.");
                return View();
            }
            var currentUser = await _userManager.GetUserAsync(User);

            string uploadsFolder = Path.Combine(_env.WebRootPath, "uploads");
            Directory.CreateDirectory(uploadsFolder);
            string uniqueFileName = Guid.NewGuid().ToString() + "_" + studentIdFile.FileName;
            string filePath = Path.Combine(uploadsFolder, uniqueFileName);

            using (var fileStream = new FileStream(filePath, FileMode.Create))
            {
                await studentIdFile.CopyToAsync(fileStream);
            }

            var profile = new TechnicianProfile
            {
                UserId = currentUser.Id,
                Name = name,
                Location = currentUser.Location ?? "No location provided",
                Specialty = specialty,
                StudentIdPath = uniqueFileName,
                IsVerified = false,
                IsActive = false
            };

            _context.TechnicianProfiles.Add(profile);
            await _context.SaveChangesAsync();

            return RedirectToAction("Dashboard");
        }

        [HttpPost]
        public async Task<IActionResult> ToggleStatus(bool isActive)
        {
            var userId = _userManager.GetUserId(User);
            var profile = await _context.TechnicianProfiles.FirstOrDefaultAsync(t => t.UserId == userId);

            if (profile != null && profile.IsVerified)
            {
                profile.IsActive = isActive;
                await _context.SaveChangesAsync();
            }
            return RedirectToAction("Dashboard");
        }

        [HttpPost]
        public async Task<IActionResult> UpdateStatus(int requestId, string newStatus)
        {
            var allowedStatuses = new[] { "Accepted", "Declined", "In Progress", "Completed" };
            if (!allowedStatuses.Contains(newStatus))
            {
                return RedirectToAction("Dashboard");
            }

            var userId = _userManager.GetUserId(User);
            var myProfile = await _context.TechnicianProfiles.FirstOrDefaultAsync(t => t.UserId == userId);

            if (myProfile == null)
            {
                return RedirectToAction("SetupProfile");
            }

            var request = await _context.ServiceRequests.FirstOrDefaultAsync(r => r.Id == requestId && r.TechnicianProfileId == myProfile.Id);

            if (request != null)
            {
                bool isValidTransition = request.Status switch
                {
                    "Pending" or "Consult Request" => newStatus == "Accepted" || newStatus == "Declined",
                    "Accepted" => newStatus == "In Progress",
                    "In Progress" => newStatus == "Completed",
                    _ => false
                };

                if (!isValidTransition)
                {
                    return RedirectToAction("Dashboard");
                }

                request.Status = newStatus;
                await _context.SaveChangesAsync();
            }

            return RedirectToAction("Dashboard");
        }

        [HttpGet]
        public async Task<IActionResult> EditProfile()
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var myProfile = await _context.TechnicianProfiles.FirstOrDefaultAsync(t => t.UserId == currentUser.Id);
            if (myProfile == null)
            {
                return RedirectToAction("SetupProfile");
            }

            ViewBag.PhoneNumber = currentUser.PhoneNumber;
            return View(myProfile);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditProfile(string name, string location, string specialty, string? phoneNumber)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var myProfile = await _context.TechnicianProfiles.FirstOrDefaultAsync(t => t.UserId == currentUser.Id);
            if (myProfile == null)
            {
                return RedirectToAction("SetupProfile");
            }

            myProfile.Name = name.Trim();
            myProfile.Location = location.Trim();
            myProfile.Specialty = specialty;

            currentUser.Location = location.Trim();
            currentUser.PhoneNumber = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim();
            await _userManager.UpdateAsync(currentUser);
            await _context.SaveChangesAsync();

            return RedirectToAction("Dashboard");
        }
    }
}