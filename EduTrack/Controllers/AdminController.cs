using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using EduTrack.Data;
using EduTrack.Models;

namespace EduTrack.Controllers
{
    public class AdminController : Controller
    {
        private readonly ApplicationDbContext _context;

        public AdminController(ApplicationDbContext context)
        {
            _context = context;
        }

        // Check if user is logged in and is Admin
        private bool IsAdmin()
        {
            var role = HttpContext.Session.GetString("Role");
            return role == "Admin";
        }

        // GET: Admin/Dashboard
        public IActionResult Dashboard()
        {
            if (!IsAdmin()) return RedirectToAction("Login", "Account");
            return View();
        }

        // GET: Admin/Users
        public async Task<IActionResult> Users()
        {
            if (!IsAdmin()) return RedirectToAction("Login", "Account");
            var users = await _context.Users.Include(u => u.Role).ToListAsync();
            return View(users);
        }

        // GET: Admin/Roles
        public async Task<IActionResult> Roles()
        {
            if (!IsAdmin()) return RedirectToAction("Login", "Account");
            var roles = await _context.Roles.ToListAsync();
            return View(roles);
        }

        // GET: Admin/SystemLogs
        public async Task<IActionResult> SystemLogs()
        {
            if (!IsAdmin()) return RedirectToAction("Login", "Account");
            var logs = await _context.SystemLogs.Include(l => l.User).OrderByDescending(l => l.Timestamp).Take(100).ToListAsync();
            return View(logs);
        }

        // GET: Admin/GradeLevels
        public async Task<IActionResult> GradeLevels()
        {
            if (!IsAdmin()) return RedirectToAction("Login", "Account");
            var gradeLevels = await _context.GradeLevels.ToListAsync();
            return View(gradeLevels);
        }

        // GET: Admin/Sections
        public async Task<IActionResult> Sections()
        {
            if (!IsAdmin()) return RedirectToAction("Login", "Account");
            var sections = await _context.Sections.Include(s => s.GradeLevel).Include(s => s.Adviser).ToListAsync();
            return View(sections);
        }

        // GET: Admin/Subjects
        public async Task<IActionResult> Subjects()
        {
            if (!IsAdmin()) return RedirectToAction("Login", "Account");
            var subjects = await _context.Subjects.Include(s => s.GradeLevel).ToListAsync();
            return View(subjects);
        }

        // POST: Admin/CreateStaff
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateStaff(string FirstName, string LastName, string StaffRole, DateTime? HireDate, string Username, string Email)
        {
            if (!IsAdmin()) return RedirectToAction("Login", "Account");

            try
            {
                // Check if username already exists
                var existingUser = await _context.Users.FirstOrDefaultAsync(u => u.Username == Username);
                if (existingUser != null)
                {
                    return Json(new { success = false, message = "Username already exists. Please choose a different username." });
                }

                // Get RoleID based on StaffRole
                int roleId = StaffRole switch
                {
                    "Teacher" => 3,
                    "Guidance" => 6,
                    "Nurse" => 7,
                    "Accountant" => 4,
                    "Registrar" => 5,
                    "Cashier" => 4,
                    "Principal" => 2,
                    "Admin" => 1,
                    _ => 3
                };

                // Create User account
                var user = new User
                {
                    Username = Username,
                    PasswordHash = "5e884898da28047151d0e56f8dc6292773603d0d6aabbdd62a11ef721d1542d8", // 'password'
                    Email = Email,
                    RoleID = roleId,
                    IsActive = true
                };

                _context.Users.Add(user);
                await _context.SaveChangesAsync();

                // Create Staff record
                var staff = new Staff
                {
                    FirstName = FirstName,
                    LastName = LastName,
                    StaffRole = StaffRole,
                    UserID = user.UserID,
                    HireDate = HireDate ?? DateTime.Now
                };

                _context.Staff.Add(staff);
                await _context.SaveChangesAsync();

                return Json(new { success = true, message = $"Staff {FirstName} {LastName} created successfully! Username: {Username}, Password: password" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }
        // GET: Admin/GetAllStaff
        [HttpGet]
        public async Task<IActionResult> GetAllStaff()
        {
            if (!IsAdmin()) return Unauthorized();

            var staff = await _context.Staff
                .Include(s => s.User)
                .Select(s => new
                {
                    s.StaffID,
                    s.FirstName,
                    s.LastName,
                    s.StaffRole,
                    s.HireDate,
                    Username = s.User != null ? s.User.Username : null,
                    Email = s.User != null ? s.User.Email : null
                })
                .OrderBy(s => s.FirstName)
                .ToListAsync();

            return Json(staff);
        }

        // GET: Admin/GetStaffDetails
        [HttpGet]
        public async Task<IActionResult> GetStaffDetails(int staffId)
        {
            if (!IsAdmin()) return Unauthorized();

            var staff = await _context.Staff
                .Include(s => s.User)
                .Where(s => s.StaffID == staffId)
                .Select(s => new
                {
                    s.StaffID,
                    s.FirstName,
                    s.LastName,
                    s.StaffRole,
                    s.HireDate,
                    Email = s.User != null ? s.User.Email : null,
                    User = s.User != null ? new { s.User.UserID, s.User.Username, s.User.Email } : null
                })
                .FirstOrDefaultAsync();

            if (staff == null)
                return Json(new { error = "Staff not found" });

            return Json(staff);
        }
    }

}