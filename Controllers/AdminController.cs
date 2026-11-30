using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RigRescue.Data;

namespace RigRescue.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _env;

        public AdminController(AppDbContext context, IWebHostEnvironment env)
        {
            _context = context;
            _env = env;
        }

        public async Task<IActionResult> Dashboard()
        {
            var technicians = await _context.TechnicianProfiles
                                            .OrderBy(t => t.IsVerified)
                                            .ThenBy(t => t.Name)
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