using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using EduTrack.Data;
using EduTrack.Models;

namespace EduTrack.Controllers
{
    public class StudentController : Controller
    {
        private readonly ApplicationDbContext _context;

        public StudentController(ApplicationDbContext context)
        {
            _context = context;
        }

        private bool IsAuthorized()
        {
            var role = HttpContext.Session.GetString("Role");
            return role == "Admin" || role == "Principal" || role == "Registrar";
        }

        // GET: Student
        public async Task<IActionResult> Index()
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");
            var students = await _context.Students.ToListAsync();
            return View(students);
        }

        // GET: Student/Details/5
        public async Task<IActionResult> Details(int id)
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");
            var student = await _context.Students
                .Include(s => s.Enrollments)
                    .ThenInclude(e => e.GradeLevel)
                .Include(s => s.Enrollments)
                    .ThenInclude(e => e.Section)
                .FirstOrDefaultAsync(s => s.StudentID == id);
            if (student == null) return NotFound();
            return View(student);
        }

        // GET: Student/Create
        public IActionResult Create()
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");
            return View();
        }

        // POST: Student/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Student student)
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");
            if (ModelState.IsValid)
            {
                student.Status = "Enrolled";
                _context.Add(student);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            return View(student);
        }

        // GET: Student/Edit/5
        public async Task<IActionResult> Edit(int id)
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");
            var student = await _context.Students.FindAsync(id);
            if (student == null) return NotFound();
            return View(student);
        }

        // GET: Student/Update/5
        public async Task<IActionResult> Update(int id)
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");
            var student = await _context.Students.FindAsync(id);
            if (student == null) return NotFound();
            return View(student);
        }

        // POST: Student/Update/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Update(int id, Student student)
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");
            if (id != student.StudentID) return NotFound();
            if (ModelState.IsValid)
            {
                _context.Update(student);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            return View(student);
        }

        // GET: Student/Graduates
        public async Task<IActionResult> Graduates()
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");

            var graduates = await _context.Students
                .Where(s => s.Status == "Graduated")
                .OrderByDescending(s => s.LastName)
                .ToListAsync();

            ViewBag.GraduateCount = graduates.Count;
            return View(graduates);
        }

        // GET: Student/Profile/5
        public async Task<IActionResult> Profile(int id)
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");

            var student = await _context.Students
                .FirstOrDefaultAsync(s => s.StudentID == id);

            if (student == null) return NotFound();

            // Get enrollments
            var enrollments = await _context.Enrollments
                .Include(e => e.GradeLevel)
                .Include(e => e.Section)
                .Where(e => e.StudentID == id && (e.Status == "Active" || e.Status == "Confirmed"))
                .ToListAsync();

            // Get grades
            var grades = await _context.Grades
                .Include(g => g.Class)
                    .ThenInclude(c => c.Subject)
                .Where(g => g.StudentID == id)
                .OrderBy(g => g.Quarter)
                .ToListAsync();

            // Get attendance
            var attendances = await _context.AttendanceStudents
                .Where(a => a.StudentID == id)
                .OrderByDescending(a => a.Date)
                .Take(30)
                .ToListAsync();

            var presentCount = attendances.Count(a => a.Status == "Present");
            var absentCount = attendances.Count(a => a.Status == "Absent");
            var lateCount = attendances.Count(a => a.Status == "Late");
            var attendancePercentage = attendances.Any() ? (double)presentCount / attendances.Count * 100 : 0;

            // Get conduct records
            var conductRecords = await _context.ConductRecords
                .Where(c => c.StudentID == id)
                .OrderByDescending(c => c.Date)
                .Take(10)
                .ToListAsync();

            // Get health records
            var healthRecords = await _context.HealthRecords
                .Where(h => h.StudentID == id)
                .OrderByDescending(h => h.Date)
                .Take(10)
                .ToListAsync();

            // Get billing summary
            var billings = await _context.Billings
                .Where(b => b.StudentID == id)
                .ToListAsync();

            var totalBilled = billings.Sum(b => b.Amount);
            var totalPaid = await _context.Payments
                .Where(p => billings.Select(b => b.BillingID).Contains(p.BillingID))
                .SumAsync(p => (decimal?)p.AmountPaid) ?? 0;
            var outstandingBalance = totalBilled - totalPaid;

            ViewBag.Enrollments = enrollments;
            ViewBag.Grades = grades;
            ViewBag.Attendances = attendances;
            ViewBag.PresentCount = presentCount;
            ViewBag.AbsentCount = absentCount;
            ViewBag.LateCount = lateCount;
            ViewBag.AttendancePercentage = attendancePercentage;
            ViewBag.ConductRecords = conductRecords;
            ViewBag.HealthRecords = healthRecords;
            ViewBag.TotalBilled = totalBilled;
            ViewBag.TotalPaid = totalPaid;
            ViewBag.OutstandingBalance = outstandingBalance;

            return View(student);
        }

        // GET: Student/Grades (For Parent view)
        public async Task<IActionResult> Grades()
        {
            var userId = HttpContext.Session.GetInt32("UserID");
            var role = HttpContext.Session.GetString("Role");

            if (role != "Student") return RedirectToAction("Login", "Account");

            var student = await _context.Students.FirstOrDefaultAsync(s => s.UserID == userId);
            if (student == null)
            {
                TempData["Error"] = "No student record found for your account.";
                return RedirectToAction("Index", "Home");
            }

            var grades = await _context.Grades
                .Include(g => g.Class)
                    .ThenInclude(c => c.Subject)
                .Where(g => g.StudentID == student.StudentID)
                .OrderBy(g => g.Quarter)
                .ToListAsync();

            var subjects = grades
                .GroupBy(g => g.Class.Subject.SubjectName)
                .Select(g => new
                {
                    Subject = g.Key,
                    Q1 = g.FirstOrDefault(gr => gr.Quarter == 1)?.QuarterlyAverage ?? 0,
                    Q2 = g.FirstOrDefault(gr => gr.Quarter == 2)?.QuarterlyAverage ?? 0,
                    Q3 = g.FirstOrDefault(gr => gr.Quarter == 3)?.QuarterlyAverage ?? 0,
                    Q4 = g.FirstOrDefault(gr => gr.Quarter == 4)?.QuarterlyAverage ?? 0,
                    Average = g.Average(gr => gr.QuarterlyAverage ?? 0)
                })
                .ToList();

            ViewBag.Student = student;
            ViewBag.Subjects = subjects;
            ViewBag.IsParent = true;

            return View();
        }

        // GET: Student/Attendance (For Parent view)
        public async Task<IActionResult> Attendance()
        {
            var userId = HttpContext.Session.GetInt32("UserID");
            var role = HttpContext.Session.GetString("Role");

            if (role != "Student") return RedirectToAction("Login", "Account");

            var student = await _context.Students.FirstOrDefaultAsync(s => s.UserID == userId);
            if (student == null)
            {
                TempData["Error"] = "No student record found.";
                return RedirectToAction("Index", "Home");
            }

            var attendances = await _context.AttendanceStudents
                .Where(a => a.StudentID == student.StudentID)
                .OrderByDescending(a => a.Date)
                .Take(50)
                .ToListAsync();

            var summary = new
            {
                Present = attendances.Count(a => a.Status == "Present"),
                Absent = attendances.Count(a => a.Status == "Absent"),
                Late = attendances.Count(a => a.Status == "Late"),
                Excused = attendances.Count(a => a.Status == "Excused"),
                Total = attendances.Count,
                Percentage = attendances.Any() ? (double)attendances.Count(a => a.Status == "Present") / attendances.Count * 100 : 0
            };

            ViewBag.Student = student;
            ViewBag.Attendances = attendances;
            ViewBag.Summary = summary;

            return View();
        }

        // GET: Student/Conduct (For Parent view)
        public async Task<IActionResult> Conduct()
        {
            var userId = HttpContext.Session.GetInt32("UserID");
            var role = HttpContext.Session.GetString("Role");

            if (role != "Student") return RedirectToAction("Login", "Account");

            var student = await _context.Students.FirstOrDefaultAsync(s => s.UserID == userId);
            if (student == null)
            {
                TempData["Error"] = "No student record found.";
                return RedirectToAction("Index", "Home");
            }

            var conductRecords = await _context.ConductRecords
                .Include(c => c.Recorder)
                .Where(c => c.StudentID == student.StudentID)
                .OrderByDescending(c => c.Date)
                .ToListAsync();

            ViewBag.Student = student;
            ViewBag.ConductRecords = conductRecords;

            return View();
        }

        // GET: Student/Health (For Parent view)
        public async Task<IActionResult> Health()
        {
            var userId = HttpContext.Session.GetInt32("UserID");
            var role = HttpContext.Session.GetString("Role");

            if (role != "Student") return RedirectToAction("Login", "Account");

            var student = await _context.Students.FirstOrDefaultAsync(s => s.UserID == userId);
            if (student == null)
            {
                TempData["Error"] = "No student record found.";
                return RedirectToAction("Index", "Home");
            }

            var healthRecords = await _context.HealthRecords
                .Where(h => h.StudentID == student.StudentID)
                .OrderByDescending(h => h.Date)
                .ToListAsync();

            ViewBag.Student = student;
            ViewBag.HealthRecords = healthRecords;

            return View();
        }

        // GET: Student/Billing (For Parent view)
        public async Task<IActionResult> Billing()
        {
            var userId = HttpContext.Session.GetInt32("UserID");
            var role = HttpContext.Session.GetString("Role");

            if (role != "Student") return RedirectToAction("Login", "Account");

            var student = await _context.Students.FirstOrDefaultAsync(s => s.UserID == userId);
            if (student == null)
            {
                TempData["Error"] = "No student record found.";
                return RedirectToAction("Index", "Home");
            }

            var billings = await _context.Billings
                .Where(b => b.StudentID == student.StudentID)
                .Include(b => b.Payments)
                .OrderByDescending(b => b.DueDate)
                .ToListAsync();

            var totalBalance = billings.Sum(b => b.Balance);
            var totalPaid = billings.SelectMany(b => b.Payments).Sum(p => p.AmountPaid);

            ViewBag.Student = student;
            ViewBag.Billings = billings;
            ViewBag.TotalBalance = totalBalance;
            ViewBag.TotalPaid = totalPaid;

            return View();
        }
    }
}