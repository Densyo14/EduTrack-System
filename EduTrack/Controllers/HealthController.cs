using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using EduTrack.Data;
using EduTrack.Models;

namespace EduTrack.Controllers
{
    public class HealthController : Controller
    {
        private readonly ApplicationDbContext _context;

        public HealthController(ApplicationDbContext context)
        {
            _context = context;
        }

        private bool IsAuthorized()
        {
            var role = HttpContext.Session.GetString("Role");
            return role == "Admin" || role == "Principal" || role == "Nurse";
        }

        // GET: Health/Dashboard (Updated with search)
        public async Task<IActionResult> Dashboard(string searchStudent, string filterType)
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");

            var currentMonth = DateTime.Now.Month;
            var currentYear = DateTime.Now.Year;

            // Base query
            var query = _context.HealthRecords
                .Include(h => h.Student)
                .AsQueryable();

            // Apply search filter
            if (!string.IsNullOrEmpty(searchStudent))
            {
                query = query.Where(h => h.Student.FirstName.Contains(searchStudent) || h.Student.LastName.Contains(searchStudent));
            }

            // Apply type filter
            if (!string.IsNullOrEmpty(filterType) && filterType != "All")
            {
                query = query.Where(h => h.VisitType == filterType);
            }

            // Get filtered records for recent visits
            var recentVisits = await query
                .OrderByDescending(h => h.Date)
                .Take(20)
                .ToListAsync();

            // Get ALL records for stats (without filters for totals)
            var totalVisits = await _context.HealthRecords.CountAsync();
            var thisMonthVisits = await _context.HealthRecords
                .CountAsync(h => h.Date.Month == currentMonth && h.Date.Year == currentYear);

            ViewBag.TotalVisits = totalVisits;
            ViewBag.ThisMonthVisits = thisMonthVisits;
            ViewBag.RecentVisits = recentVisits;
            ViewBag.SearchStudent = searchStudent;
            ViewBag.FilterType = filterType;

            return View();
        }

        // GET: Health/Index
        public async Task<IActionResult> Index(string searchStudent, string filterType, DateTime? startDate, DateTime? endDate)
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");

            try
            {
                var query = _context.HealthRecords
                    .Include(h => h.Student)
                    .AsQueryable();

                if (!string.IsNullOrEmpty(searchStudent))
                {
                    query = query.Where(h => h.Student.FirstName.Contains(searchStudent) || h.Student.LastName.Contains(searchStudent));
                }

                if (!string.IsNullOrEmpty(filterType) && filterType != "All")
                {
                    query = query.Where(h => h.VisitType == filterType);
                }

                if (startDate.HasValue)
                {
                    query = query.Where(h => h.Date >= startDate.Value);
                }

                if (endDate.HasValue)
                {
                    query = query.Where(h => h.Date <= endDate.Value);
                }

                var healthRecords = await query
                    .OrderByDescending(h => h.Date)
                    .Select(h => new HealthRecordViewModel
                    {
                        HealthRecordID = h.HealthRecordID,
                        Date = h.Date,
                        VisitType = h.VisitType,
                        Description = h.Description,
                        Diagnosis = h.Diagnosis,
                        FollowUp = h.FollowUp,
                        StudentID = h.StudentID,
                        StudentName = h.Student != null ? (h.Student.FirstName ?? "") + " " + (h.Student.LastName ?? "") : "Unknown"
                    })
                    .ToListAsync();

                ViewBag.TotalRecords = healthRecords.Count;
                ViewBag.ClinicCount = healthRecords.Count(r => r.VisitType == "Clinic Visit");
                ViewBag.ImmunizationCount = healthRecords.Count(r => r.VisitType == "Immunization");
                ViewBag.PhysicalCount = healthRecords.Count(r => r.VisitType == "Physical Exam");
                ViewBag.SearchStudent = searchStudent;
                ViewBag.FilterType = filterType;
                ViewBag.StartDate = startDate?.ToString("yyyy-MM-dd");
                ViewBag.EndDate = endDate?.ToString("yyyy-MM-dd");

                return View(healthRecords);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error loading health records: {ex.Message}");
                return View(new List<HealthRecordViewModel>());
            }
        }

        // GET: Health/Create
        public async Task<IActionResult> Create()
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");

            var students = await _context.Students
                .Where(s => s.Status == "Enrolled")
                .OrderBy(s => s.LastName)
                .Select(s => new { s.StudentID, FullName = (s.FirstName ?? "") + " " + (s.LastName ?? "") })
                .ToListAsync();

            ViewBag.Students = students;
            return View();
        }

        // POST: Health/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("StudentID,VisitType,Description,Diagnosis,FollowUp")] HealthRecord healthRecord)
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");

            // Hardcode StaffID for nurse_maria - StaffID = 8
            int currentStaffId = 8;

            if (healthRecord.StudentID == 0)
            {
                TempData["Error"] = "Please select a student.";
                var students = await _context.Students
                    .Where(s => s.Status == "Enrolled")
                    .OrderBy(s => s.LastName)
                    .Select(s => new { s.StudentID, FullName = (s.FirstName ?? "") + " " + (s.LastName ?? "") })
                    .ToListAsync();
                ViewBag.Students = students;
                return View(healthRecord);
            }

            if (string.IsNullOrWhiteSpace(healthRecord.VisitType))
            {
                TempData["Error"] = "Please select a visit type.";
                var students = await _context.Students
                    .Where(s => s.Status == "Enrolled")
                    .OrderBy(s => s.LastName)
                    .Select(s => new { s.StudentID, FullName = (s.FirstName ?? "") + " " + (s.LastName ?? "") })
                    .ToListAsync();
                ViewBag.Students = students;
                return View(healthRecord);
            }

            try
            {
                healthRecord.Date = DateTime.Now;
                healthRecord.RecordedBy = currentStaffId;

                _context.HealthRecords.Add(healthRecord);
                await _context.SaveChangesAsync();

                TempData["Success"] = "Health record added successfully!";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error saving health record: {ex.Message}");
                TempData["Error"] = $"Error saving record: {ex.Message}";
            }

            var studentsList = await _context.Students
                .Where(s => s.Status == "Enrolled")
                .OrderBy(s => s.LastName)
                .Select(s => new { s.StudentID, FullName = (s.FirstName ?? "") + " " + (s.LastName ?? "") })
                .ToListAsync();
            ViewBag.Students = studentsList;
            return View(healthRecord);
        }

        // GET: Health/Details/5
        public async Task<IActionResult> Details(int id)
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");

            var healthRecord = await _context.HealthRecords
                .Include(h => h.Student)
                .FirstOrDefaultAsync(h => h.HealthRecordID == id);

            if (healthRecord == null) return NotFound();

            var viewModel = new HealthRecordViewModel
            {
                HealthRecordID = healthRecord.HealthRecordID,
                Date = healthRecord.Date,
                VisitType = healthRecord.VisitType,
                Description = healthRecord.Description,
                Diagnosis = healthRecord.Diagnosis,
                FollowUp = healthRecord.FollowUp,
                StudentID = healthRecord.StudentID,
                StudentName = healthRecord.Student != null ? (healthRecord.Student.FirstName ?? "") + " " + (healthRecord.Student.LastName ?? "") : "Unknown"
            };

            return View(viewModel);
        }

        // GET: Health/StudentRecords/5
        public async Task<IActionResult> StudentRecords(int studentId)
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");

            var student = await _context.Students.FindAsync(studentId);
            if (student == null) return NotFound();

            var records = await _context.HealthRecords
                .Where(h => h.StudentID == studentId)
                .OrderByDescending(h => h.Date)
                .Select(h => new HealthRecordViewModel
                {
                    HealthRecordID = h.HealthRecordID,
                    Date = h.Date,
                    VisitType = h.VisitType,
                    Description = h.Description,
                    Diagnosis = h.Diagnosis,
                    FollowUp = h.FollowUp
                })
                .ToListAsync();

            ViewBag.Student = student;
            ViewBag.TotalVisits = records.Count;
            ViewBag.ClinicVisits = records.Count(r => r.VisitType == "Clinic Visit");
            ViewBag.Immunizations = records.Count(r => r.VisitType == "Immunization");
            ViewBag.PhysicalExams = records.Count(r => r.VisitType == "Physical Exam");

            return View(records);
        }
    }

    // ViewModel for Health Records
    public class HealthRecordViewModel
    {
        public int HealthRecordID { get; set; }
        public DateTime Date { get; set; }
        public string VisitType { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Diagnosis { get; set; } = string.Empty;
        public string FollowUp { get; set; } = string.Empty;
        public int StudentID { get; set; }
        public string StudentName { get; set; } = string.Empty;
    }

    public class MonthlyHealthData
    {
        public string Month { get; set; } = string.Empty;
        public int Count { get; set; }
    }
}