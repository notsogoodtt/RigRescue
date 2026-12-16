using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RigRescue.Data;
using RigRescue.Models;

namespace RigRescue.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _env;
        private readonly UserManager<ApplicationUser> _userManager;

        public AdminController(
            AppDbContext context,
            IWebHostEnvironment env,
            UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _env = env;
            _userManager = userManager;
        }

        public async Task<IActionResult> Dashboard()
        {
            var technicians = await _context.TechnicianProfiles
                                            .OrderBy(t => t.IsVerified)
                                            .ThenBy(t => t.Name)
                                            .ToListAsync();

            var clients = await _userManager.GetUsersInRoleAsync("Client");

            ViewBag.TotalClients = clients.Count;
            ViewBag.ActiveGigs = await _context.ServiceRequests.CountAsync(r =>
                r.Status == "Consult Request" ||
                r.Status == "Pending" ||
                r.Status == "Accepted" ||
                r.Status == "In Progress");
            ViewBag.CompletedRepairs = await _context.ServiceRequests.CountAsync(r =>
                r.Status == "Completed");
            ViewBag.TotalReviews = await _context.Reviews.CountAsync();

            ViewBag.RecentTickets = await _context.ServiceRequests
                .Include(r => r.TechnicianProfile)
                .Include(r => r.Review)
                .OrderByDescending(r => r.RequestDate)
                .ThenByDescending(r => r.Id)
                .Take(20)
                .ToListAsync();

            return View(technicians);
        }

        [HttpPost]
        public async Task<IActionResult> ApproveTechnician(int id)
        {
            var tech = await _context.TechnicianProfiles.FindAsync(id);
            if (tech != null)
            {
                tech.IsVerified = true;
                await _context.SaveChangesAsync();
            }
            return RedirectToAction("Dashboard");
        }

        [HttpPost]
        public async Task<IActionResult> RejectTechnician(int id)
        {
            var tech = await _context.TechnicianProfiles.FindAsync(id);
            if (tech != null)
            {
                // Delete the uploaded ID image from wwwroot/uploads
                if (!string.IsNullOrEmpty(tech.StudentIdPath))
                {
                    var filePath = Path.Combine(_env.WebRootPath, "uploads", tech.StudentIdPath);
                    if (System.IO.File.Exists(filePath))
                    {
                        System.IO.File.Delete(filePath);
                    }
                }

                // Removing the profile sends the tech back to SetupProfile to re-upload a valid ID
                _context.TechnicianProfiles.Remove(tech);
                await _context.SaveChangesAsync();
            }
            return RedirectToAction("Dashboard");
        }
    }
}