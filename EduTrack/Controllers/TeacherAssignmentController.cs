using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using EduTrack.Data;
using EduTrack.Models;

namespace EduTrack.Controllers
{
    public class TeacherAssignmentController : Controller
    {
        private readonly ApplicationDbContext _context;

        public TeacherAssignmentController(ApplicationDbContext context)
        {
            _context = context;
        }

        private bool IsAdminOrPrincipal()
        {
            var role = HttpContext.Session.GetString("Role");
            return role == "Admin" || role == "Principal";
        }

        // ==================== SECTION MANAGEMENT ====================

        // GET: TeacherAssignment/Sections
        public async Task<IActionResult> Sections()
        {
            if (!IsAdminOrPrincipal()) return RedirectToAction("Login", "Account");

            var sections = await _context.Sections
                .Include(s => s.GradeLevel)
                .Include(s => s.Adviser)
                .Include(s => s.Classes)
                    .ThenInclude(c => c.Subject)
                .OrderBy(s => s.GradeLevel.GradeName)
                .ThenBy(s => s.SectionName)
                .ToListAsync();

            var gradeLevels = await _context.GradeLevels.ToListAsync();
            var teachers = await _context.Staff
                .Where(s => s.StaffRole == "Teacher")
                .ToListAsync();

            ViewBag.GradeLevels = gradeLevels;
            ViewBag.Teachers = teachers;

            return View(sections);
        }

        // POST: TeacherAssignment/AddSection
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddSection(int gradeLevelId, string sectionName, int? adviserId)
        {
            if (!IsAdminOrPrincipal()) return RedirectToAction("Login", "Account");

            // Check if section already exists
            var existing = await _context.Sections
                .FirstOrDefaultAsync(s => s.GradeLevelID == gradeLevelId && s.SectionName == sectionName);

            if (existing != null)
            {
                TempData["Error"] = $"Section {sectionName} already exists for this grade level.";
                return RedirectToAction(nameof(Sections));
            }

            var section = new Section
            {
                GradeLevelID = gradeLevelId,
                SectionName = sectionName,
                AdviserID = adviserId
            };

            _context.Sections.Add(section);
            await _context.SaveChangesAsync();

            TempData["Success"] = $"Section {sectionName} added successfully!";
            return RedirectToAction(nameof(Sections));
        }

        // POST: TeacherAssignment/DeleteSection
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteSection(int id)
        {
            if (!IsAdminOrPrincipal()) return RedirectToAction("Login", "Account");

            var section = await _context.Sections
                .Include(s => s.Enrollments)
                .Include(s => s.Classes)
                .FirstOrDefaultAsync(s => s.SectionID == id);

            if (section == null)
            {
                TempData["Error"] = "Section not found.";
                return RedirectToAction(nameof(Sections));
            }

            // Check if section has students
            if (section.Enrollments != null && section.Enrollments.Any())
            {
                TempData["Error"] = $"Cannot delete section {section.SectionName} because it has {section.Enrollments.Count} student(s) assigned.";
                return RedirectToAction(nameof(Sections));
            }

            // Remove associated classes first
            if (section.Classes != null && section.Classes.Any())
            {
                _context.Classes.RemoveRange(section.Classes);
            }

            _context.Sections.Remove(section);
            await _context.SaveChangesAsync();

            TempData["Success"] = $"Section {section.SectionName} deleted successfully!";
            return RedirectToAction(nameof(Sections));
        }

        // POST: TeacherAssignment/UpdateAdviser
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateAdviser(int sectionId, int? adviserId)
        {
            if (!IsAdminOrPrincipal()) return RedirectToAction("Login", "Account");

            var section = await _context.Sections.FindAsync(sectionId);
            if (section == null) return NotFound();

            section.AdviserID = adviserId;
            await _context.SaveChangesAsync();

            if (adviserId.HasValue)
            {
                TempData["Success"] = "Section adviser updated successfully!";
            }
            else
            {
                TempData["Success"] = "Section adviser removed successfully!";
            }

            return RedirectToAction(nameof(Sections));
        }

        // ==================== TEACHER ASSIGNMENTS ====================

        // GET: TeacherAssignment
        public async Task<IActionResult> Index()
        {
            if (!IsAdminOrPrincipal()) return RedirectToAction("Login", "Account");

            var assignments = await _context.Classes
                .Include(c => c.Section)
                    .ThenInclude(s => s.GradeLevel)
                .Include(c => c.Subject)
                .Include(c => c.Teacher)
                .OrderBy(c => c.Section.GradeLevel.GradeName)
                .ThenBy(c => c.Section.SectionName)
                .ThenBy(c => c.Subject.SubjectName)
                .ToListAsync();

            return View(assignments);
        }

        // GET: TeacherAssignment/Create
        public async Task<IActionResult> Create()
        {
            if (!IsAdminOrPrincipal()) return RedirectToAction("Login", "Account");

            ViewBag.Sections = await _context.Sections
                .Include(s => s.GradeLevel)
                .OrderBy(s => s.GradeLevel.GradeName)
                .ThenBy(s => s.SectionName)
                .ToListAsync();

            ViewBag.Subjects = await _context.Subjects
                .OrderBy(s => s.SubjectName)
                .ToListAsync();

            ViewBag.Teachers = await _context.Staff
                .Where(s => s.StaffRole == "Teacher")
                .OrderBy(s => s.LastName)
                .ToListAsync();

            return View();
        }

        // POST: TeacherAssignment/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(int sectionId, int subjectId, int teacherId)
        {
            if (!IsAdminOrPrincipal()) return RedirectToAction("Login", "Account");

            // Check if assignment already exists
            var existing = await _context.Classes
                .FirstOrDefaultAsync(c => c.SectionID == sectionId && c.SubjectID == subjectId);

            if (existing != null)
            {
                TempData["Error"] = "This subject is already assigned to this section.";
                return RedirectToAction(nameof(Create));
            }

            var newClass = new Class
            {
                SectionID = sectionId,
                SubjectID = subjectId,
                TeacherID = teacherId
            };

            _context.Classes.Add(newClass);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Teacher assigned successfully!";
            return RedirectToAction(nameof(Index));
        }

        // POST: TeacherAssignment/Delete
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            if (!IsAdminOrPrincipal()) return RedirectToAction("Login", "Account");

            var classItem = await _context.Classes.FindAsync(id);
            if (classItem != null)
            {
                _context.Classes.Remove(classItem);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Assignment removed successfully!";
            }

            return RedirectToAction(nameof(Index));
        }

        // GET: TeacherAssignment/BySection
        public async Task<IActionResult> BySection()
        {
            if (!IsAdminOrPrincipal()) return RedirectToAction("Login", "Account");

            var sections = await _context.Sections
                .Include(s => s.GradeLevel)
                .Include(s => s.Classes)
                    .ThenInclude(c => c.Subject)
                .Include(s => s.Classes)
                    .ThenInclude(c => c.Teacher)
                .OrderBy(s => s.GradeLevel.GradeName)
                .ThenBy(s => s.SectionName)
                .ToListAsync();

            return View(sections);
        }

        // GET: TeacherAssignment/TeacherLoad
        public async Task<IActionResult> TeacherLoad()
        {
            if (!IsAdminOrPrincipal()) return RedirectToAction("Login", "Account");

            var teachers = await _context.Staff
                .Where(s => s.StaffRole == "Teacher")
                .Include(s => s.Classes)
                    .ThenInclude(c => c.Section)
                        .ThenInclude(sec => sec.GradeLevel)
                .Include(s => s.Classes)
                    .ThenInclude(c => c.Subject)
                .ToListAsync();

            return View(teachers);
        }
    }
}