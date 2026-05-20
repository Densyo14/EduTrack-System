using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using EduTrack.Data;
using EduTrack.Models;

namespace EduTrack.Controllers
{
    public class SectionAssignmentController : Controller
    {
        private readonly ApplicationDbContext _context;

        public SectionAssignmentController(ApplicationDbContext context)
        {
            _context = context;
        }

        private bool IsAuthorized()
        {
            var role = HttpContext.Session.GetString("Role");
            return role == "Admin" || role == "Principal" || role == "Registrar" || role == "Teacher";
        }

        // GET: SectionAssignment/Index
        public async Task<IActionResult> Index()
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");

            // Get enrollments with NO section assigned yet (SectionID is null)
            var pendingEnrollments = await _context.Enrollments
                .Include(e => e.Student)
                .Include(e => e.GradeLevel)
                .Where(e => e.SectionID == null || e.SectionID == 0)
                .OrderBy(e => e.EnrollmentDate)
                .ToListAsync();

            var sections = await _context.Sections
                .Include(s => s.Adviser)
                .ToListAsync();

            ViewBag.Sections = sections;
            return View(pendingEnrollments);
        }

        // POST: SectionAssignment/Assign
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Assign(int enrollmentId, int sectionId)
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");

            var enrollment = await _context.Enrollments
                .FirstOrDefaultAsync(e => e.EnrollmentID == enrollmentId);

            if (enrollment == null)
            {
                TempData["Error"] = "Enrollment not found.";
                return RedirectToAction(nameof(Index));
            }

            // Assign the section and update status
            enrollment.SectionID = sectionId;
            enrollment.Status = "Active";

            await _context.SaveChangesAsync();

            TempData["Success"] = $"Student has been assigned to section successfully!";
            return RedirectToAction(nameof(Index));
        }

        // GET: SectionAssignment/AssignedStudents
        public async Task<IActionResult> AssignedStudents()
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");

            var assignedEnrollments = await _context.Enrollments
                .Include(e => e.Student)
                .Include(e => e.GradeLevel)
                .Include(e => e.Section)
                .ThenInclude(s => s.Adviser)
                .Where(e => e.SectionID != null && e.SectionID != 0)
                .OrderBy(e => e.GradeLevel.GradeName)
                .ThenBy(e => e.Section.SectionName)
                .ToListAsync();

            return View(assignedEnrollments);
        }
    }
}