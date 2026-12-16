using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using RigRescue.Models;
using RigRescue.ViewModels;

namespace RigRescue.Controllers
{
    public class AccountController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly IWebHostEnvironment _webHostEnvironment;

        public AccountController(UserManager<ApplicationUser> userManager,
                                 SignInManager<ApplicationUser> signInManager,
                                 RoleManager<IdentityRole> roleManager,
                                 IWebHostEnvironment webHostEnvironment)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _roleManager = roleManager;
            _webHostEnvironment = webHostEnvironment;
        }

        [HttpGet]
        public IActionResult Register()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (ModelState.IsValid)
            {
                var safeRole = string.Equals(model.Role, "Technician", StringComparison.OrdinalIgnoreCase)
                    ? "Technician"
                    : "Client";

                var user = new ApplicationUser
                {
                    UserName = model.Email,
                    Email = model.Email,
                    Role = safeRole,
                    Location = model.Location.Trim(),
                    PhoneNumber = model.PhoneNumber.Trim(),
                    IsVerified = false
                };

                var result = await _userManager.CreateAsync(user, model.Password);

                if (result.Succeeded)
                {
                    if (!await _roleManager.RoleExistsAsync(safeRole))
                    {
                        await _roleManager.CreateAsync(new IdentityRole(safeRole));
                    }
                    await _userManager.AddToRoleAsync(user, safeRole);

                    ViewBag.SuccessMessage = "Account successfully registered! You can now log in.";
                    ModelState.Clear();
                    return View();
                }

                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }
            }
            return View(model);
        }

        [HttpGet]
        public IActionResult Login()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (ModelState.IsValid)
            {
                var result = await _signInManager.PasswordSignInAsync(
                    model.Email, model.Password, model.RememberMe, lockoutOnFailure: false);

                if (result.Succeeded)
                {
                    var user = await _userManager.FindByEmailAsync(model.Email);
                    if (user != null)
                    {
                        if (await _userManager.IsInRoleAsync(user, "Admin"))
                            return RedirectToAction("Dashboard", "Admin");

                        // Auto-sync existing accounts that were created before AddToRoleAsync was added
                        var expectedRole = string.Equals(user.Role, "Technician", StringComparison.OrdinalIgnoreCase)
                            ? "Technician"
                            : "Client";

                        if (!await _userManager.IsInRoleAsync(user, expectedRole))
                        {
                            if (!await _roleManager.RoleExistsAsync(expectedRole))
                            {
                                await _roleManager.CreateAsync(new IdentityRole(expectedRole));
                            }
                            await _userManager.AddToRoleAsync(user, expectedRole);
                            await _signInManager.RefreshSignInAsync(user);
                        }

                        if (expectedRole == "Technician")
                            return RedirectToAction("Dashboard", "Technician");
                    }

                    return RedirectToAction("Dashboard", "Client");
                }

                ModelState.AddModelError(string.Empty, "Invalid login attempt.");
            }
            return View(model);
        }

        [HttpPost]
        public async Task<IActionResult> Logout()
        {
            await _signInManager.SignOutAsync();
            return RedirectToAction("Index", "Home");
        }

        [HttpGet]
        public IActionResult AccessDenied()
        {
            if (User.IsInRole("Admin")) return RedirectToAction("Dashboard", "Admin");
            if (User.IsInRole("Technician")) return RedirectToAction("Dashboard", "Technician");
            if (User.IsInRole("Client")) return RedirectToAction("Dashboard", "Client");
            return RedirectToAction("Login");
        }
    }
}