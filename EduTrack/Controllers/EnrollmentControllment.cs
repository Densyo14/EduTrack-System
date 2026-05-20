using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using EduTrack.Data;
using EduTrack.Models;

namespace EduTrack.Controllers
{
    public class EnrollmentController : Controller
    {
        private readonly ApplicationDbContext _context;

        public EnrollmentController(ApplicationDbContext context)
        {
            _context = context;
        }

        private bool IsAuthorized()
        {
            var role = HttpContext.Session.GetString("Role");
            return role == "Admin" || role == "Principal" || role == "Registrar";
        }

        // GET: Enrollment
        public async Task<IActionResult> Index()
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");

            var enrollments = await _context.Enrollments
                .Include(e => e.Student)
                .Include(e => e.GradeLevel)
                .OrderByDescending(e => e.EnrollmentDate)
                .ToListAsync();

            return View(enrollments);
        }

        // GET: Enrollment/Create
        public async Task<IActionResult> Create()
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");

            var currentSchoolYear = "2025-2026";

            // Get students already enrolled this school year
            var enrolledStudentIds = await _context.Enrollments
                .Where(e => e.SchoolYear == currentSchoolYear)
                .Select(e => e.StudentID)
                .ToListAsync();

            // Get existing students NOT enrolled this year
            var existingStudents = await _context.Students
                .Where(s => !enrolledStudentIds.Contains(s.StudentID))
                .Select(s => new { s.StudentID, FullName = (s.FirstName ?? "") + " " + (s.LastName ?? ""), s.Status })
                .ToListAsync();

            var gradeLevels = await _context.GradeLevels.ToListAsync();

            ViewBag.ExistingStudents = existingStudents;
            ViewBag.GradeLevels = gradeLevels;
            ViewBag.CurrentSchoolYear = currentSchoolYear;

            return View();
        }

        // POST: Enrollment/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            string studentType,
            int? existingStudentId,
            string firstName, string lastName, DateTime? dateOfBirth, string gender, string address,
            int gradeLevelId, string schoolYear, decimal tuitionAmount, decimal? downpayment)
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");

            int studentId;

            // Create new student or use existing
            if (studentType == "new")
            {
                if (string.IsNullOrWhiteSpace(firstName) || string.IsNullOrWhiteSpace(lastName))
                {
                    TempData["Error"] = "First name and last name are required for new students.";
                    return RedirectToAction(nameof(Create));
                }

                var newStudent = new Student
                {
                    FirstName = firstName.Trim(),
                    LastName = lastName.Trim(),
                    DateOfBirth = dateOfBirth,
                    Gender = gender,
                    Address = address,
                    Status = "Enrolled"
                };
                _context.Students.Add(newStudent);
                await _context.SaveChangesAsync();
                studentId = newStudent.StudentID;
            }
            else
            {
                if (!existingStudentId.HasValue)
                {
                    TempData["Error"] = "Please select an existing student.";
                    return RedirectToAction(nameof(Create));
                }
                studentId = existingStudentId.Value;
            }

            // Check if student is already enrolled for this school year
            var existing = await _context.Enrollments
                .FirstOrDefaultAsync(e => e.StudentID == studentId && e.SchoolYear == schoolYear);

            if (existing != null)
            {
                TempData["Error"] = "This student is already enrolled for this school year.";
                return RedirectToAction(nameof(Create));
            }

            var student = await _context.Students.FindAsync(studentId);
            var previousEnrollments = await _context.Enrollments
                .Where(e => e.StudentID == studentId)
                .CountAsync();

            var enrollmentType = previousEnrollments == 0 ? "NEW" : "OLD";
            decimal balance = tuitionAmount - (downpayment ?? 0);

            // Create enrollment record (SectionID = null initially)
            var enrollment = new Enrollment
            {
                StudentID = studentId,
                GradeLevelID = gradeLevelId,
                SchoolYear = schoolYear,
                EnrollmentDate = DateTime.Now,
                EnrollmentType = enrollmentType,
                Status = "Pending", // Pending until section assigned
                PaymentStatus = downpayment.HasValue && downpayment > 0 ? "Partial" : "Unpaid",
                DownpaymentAmount = downpayment,
                TotalTuition = tuitionAmount,
                Balance = balance
            };

            _context.Enrollments.Add(enrollment);
            await _context.SaveChangesAsync();

            // Create billing record
            var billing = new Billing
            {
                StudentID = studentId,
                SchoolYear = schoolYear,
                FeeType = "Tuition Fee - " + schoolYear,
                Amount = tuitionAmount,
                DueDate = DateTime.Now.AddMonths(1),
                Balance = balance
            };
            _context.Billings.Add(billing);
            await _context.SaveChangesAsync();

            // Record downpayment if any
            if (downpayment.HasValue && downpayment.Value > 0)
            {
                var payment = new Payment
                {
                    BillingID = billing.BillingID,
                    PaymentDate = DateTime.Now,
                    AmountPaid = downpayment.Value,
                    ReceiptNumber = "DP-" + DateTime.Now.Ticks.ToString()
                };
                _context.Payments.Add(payment);
                await _context.SaveChangesAsync();
            }

            // Redirect to SectionAssignment to assign section
            TempData["Success"] = $"Student {student?.FirstName} {student?.LastName} has been successfully enrolled for {schoolYear}!";
            TempData["BillingMessage"] = $"Billing record created. Total: ₱{tuitionAmount:N2}, Downpayment: ₱{(downpayment ?? 0):N2}, Balance: ₱{balance:N2}";
            TempData["EnrollmentID"] = enrollment.EnrollmentID;

            return RedirectToAction("Index", "SectionAssignment");
        }

        // GET: Enrollment/Edit/5
        public async Task<IActionResult> Edit(int id)
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");

            var enrollment = await _context.Enrollments
                .Include(e => e.Student)
                .Include(e => e.GradeLevel)
                .FirstOrDefaultAsync(e => e.EnrollmentID == id);

            if (enrollment == null) return NotFound();

            var students = await _context.Students
                .Select(s => new { s.StudentID, FullName = (s.FirstName ?? "") + " " + (s.LastName ?? "") })
                .ToListAsync();

            var gradeLevels = await _context.GradeLevels.ToListAsync();

            ViewBag.Students = students;
            ViewBag.GradeLevels = gradeLevels;

            return View(enrollment);
        }

        // POST: Enrollment/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Enrollment enrollment)
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");
            if (id != enrollment.EnrollmentID) return NotFound();

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(enrollment);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Enrollment updated successfully!";
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!_context.Enrollments.Any(e => e.EnrollmentID == id))
                        return NotFound();
                    throw;
                }
                return RedirectToAction(nameof(Index));
            }

            var students = await _context.Students
                .Select(s => new { s.StudentID, FullName = (s.FirstName ?? "") + " " + (s.LastName ?? "") })
                .ToListAsync();

            var gradeLevels = await _context.GradeLevels.ToListAsync();

            ViewBag.Students = students;
            ViewBag.GradeLevels = gradeLevels;

            return View(enrollment);
        }

        // GET: Enrollment/Details/5
        public async Task<IActionResult> Details(int id)
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");

            var enrollment = await _context.Enrollments
                .Include(e => e.Student)
                .Include(e => e.GradeLevel)
                .Include(e => e.Section)
                .ThenInclude(s => s.Adviser)
                .FirstOrDefaultAsync(e => e.EnrollmentID == id);

            if (enrollment == null) return NotFound();

            var billing = await _context.Billings
                .FirstOrDefaultAsync(b => b.StudentID == enrollment.StudentID && b.SchoolYear == enrollment.SchoolYear);

            ViewBag.Billing = billing;

            return View(enrollment);
        }
    }
}