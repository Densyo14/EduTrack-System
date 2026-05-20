using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using EduTrack.Data;
using EduTrack.Models;

namespace EduTrack.Controllers
{
    public class ConductController : Controller
    {
        private readonly ApplicationDbContext _context;

        public ConductController(ApplicationDbContext context)
        {
            _context = context;
        }

        private bool IsAuthorized()
        {
            var role = HttpContext.Session.GetString("Role");
            return role == "Admin" || role == "Principal" || role == "Teacher" || role == "Guidance";
        }

        private async Task<int?> GetCurrentStaffId()
        {
            var username = HttpContext.Session.GetString("Username");
            var staff = await _context.Staff
                .FirstOrDefaultAsync(s => s.User != null && s.User.Username == username);
            return staff?.StaffID;
        }

        // GET: Conduct - THIS IS THE FIXED METHOD
        public async Task<IActionResult> Index(string searchStudent, string filterType)
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");

            try
            {
                // Get ALL conduct records - NO filtering by staff
                var allRecords = await _context.ConductRecords
                    .Include(c => c.Student)
                    .Include(c => c.Recorder)
                    .OrderByDescending(c => c.Date)
                    .ToListAsync();

                // Apply filters in memory if needed
                var filteredRecords = allRecords.AsEnumerable();

                if (!string.IsNullOrEmpty(searchStudent))
                {
                    filteredRecords = filteredRecords.Where(c =>
                        (c.Student?.FirstName ?? "").Contains(searchStudent, StringComparison.OrdinalIgnoreCase) ||
                        (c.Student?.LastName ?? "").Contains(searchStudent, StringComparison.OrdinalIgnoreCase));
                }

                if (!string.IsNullOrEmpty(filterType) && filterType != "All")
                {
                    filteredRecords = filteredRecords.Where(c => c.Type == filterType);
                }

                // Convert to ViewModel
                var conductRecords = filteredRecords.Select(c => new ConductRecordViewModel
                {
                    ConductID = c.ConductID,
                    Date = c.Date,
                    Type = c.Type,
                    Description = c.Description,
                    ActionTaken = c.ActionTaken,
                    StudentID = c.StudentID,
                    StudentName = c.Student != null ? (c.Student.FirstName ?? "") + " " + (c.Student.LastName ?? "") : "Unknown",
                    RecorderName = c.Recorder != null ? (c.Recorder.FirstName ?? "") + " " + (c.Recorder.LastName ?? "") : "Unknown",
                    RecorderRole = c.Recorder != null ? (c.Recorder.StaffRole ?? "") : ""
                }).ToList();

                // Debug - print to Output window
                Console.WriteLine($"=== CONDUCT RECORDS DEBUG ===");
                Console.WriteLine($"Total records in database: {allRecords.Count}");
                Console.WriteLine($"Records after filters: {conductRecords.Count}");
                Console.WriteLine($"Unique students: {conductRecords.Select(r => r.StudentID).Distinct().Count()}");

                // Statistics
                ViewBag.TotalRecords = conductRecords.Count;
                ViewBag.PositiveCount = conductRecords.Count(r => r.Type == "Positive");
                ViewBag.NegativeCount = conductRecords.Count(r => r.Type == "Negative");
                ViewBag.SearchStudent = searchStudent;
                ViewBag.FilterType = filterType;

                return View(conductRecords);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error loading conduct records: {ex.Message}");
                return View(new List<ConductRecordViewModel>());
            }
        }

        // GET: Conduct/Create
        public async Task<IActionResult> Create()
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");

            var students = await _context.Students
                .Where(s => s.Status == "Enrolled")
                .Select(s => new { s.StudentID, FullName = (s.FirstName ?? "") + " " + (s.LastName ?? "") })
                .OrderBy(s => s.FullName)
                .ToListAsync();

            ViewBag.Students = students;
            return View();
        }

        // POST: Conduct/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(ConductRecord conductRecord)
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");

            var currentStaffId = await GetCurrentStaffId();

            if (currentStaffId == null)
            {
                TempData["Error"] = "Unable to identify the current user. Please log in again.";
                var students = await _context.Students
                    .Where(s => s.Status == "Enrolled")
                    .Select(s => new { s.StudentID, FullName = (s.FirstName ?? "") + " " + (s.LastName ?? "") })
                    .ToListAsync();
                ViewBag.Students = students;
                return View(conductRecord);
            }

            if (conductRecord.StudentID == 0)
            {
                TempData["Error"] = "Please select a student.";
                var students = await _context.Students
                    .Where(s => s.Status == "Enrolled")
                    .Select(s => new { s.StudentID, FullName = (s.FirstName ?? "") + " " + (s.LastName ?? "") })
                    .ToListAsync();
                ViewBag.Students = students;
                return View(conductRecord);
            }

            if (string.IsNullOrWhiteSpace(conductRecord.Description))
            {
                TempData["Error"] = "Description is required.";
                var students = await _context.Students
                    .Where(s => s.Status == "Enrolled")
                    .Select(s => new { s.StudentID, FullName = (s.FirstName ?? "") + " " + (s.LastName ?? "") })
                    .ToListAsync();
                ViewBag.Students = students;
                return View(conductRecord);
            }

            try
            {
                conductRecord.Date = DateTime.Now;
                conductRecord.RecordedBy = currentStaffId.Value;
                conductRecord.Description = conductRecord.Description ?? "";
                conductRecord.ActionTaken = conductRecord.ActionTaken ?? "";
                conductRecord.Type = conductRecord.Type ?? "Positive";

                _context.ConductRecords.Add(conductRecord);
                await _context.SaveChangesAsync();

                TempData["Success"] = "Conduct record added successfully!";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error saving conduct record: {ex.Message}");
                TempData["Error"] = $"Error saving record: {ex.Message}";
                var students = await _context.Students
                    .Where(s => s.Status == "Enrolled")
                    .Select(s => new { s.StudentID, FullName = (s.FirstName ?? "") + " " + (s.LastName ?? "") })
                    .ToListAsync();
                ViewBag.Students = students;
                return View(conductRecord);
            }
        }

        // GET: Conduct/Edit/5
        public async Task<IActionResult> Edit(int id)
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");

            var conductRecord = await _context.ConductRecords
                .Include(c => c.Recorder)
                .FirstOrDefaultAsync(c => c.ConductID == id);

            if (conductRecord == null) return NotFound();

            var students = await _context.Students
                .Where(s => s.Status == "Enrolled")
                .Select(s => new { s.StudentID, FullName = (s.FirstName ?? "") + " " + (s.LastName ?? "") })
                .OrderBy(s => s.FullName)
                .ToListAsync();

            // Get recorder name for display
            ViewBag.RecorderName = conductRecord.Recorder != null
                ? $"{conductRecord.Recorder.FirstName} {conductRecord.Recorder.LastName} ({conductRecord.Recorder.StaffRole})"
                : "Unknown";

            ViewBag.Students = students;
            return View(conductRecord);
        }

        // POST: Conduct/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, ConductRecord conductRecord)
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");

            if (id != conductRecord.ConductID) return NotFound();

            // Get the existing record to preserve original RecordedBy and Date
            var existingRecord = await _context.ConductRecords
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.ConductID == id);

            if (existingRecord == null) return NotFound();

            // Preserve the original values that shouldn't change
            conductRecord.RecordedBy = existingRecord.RecordedBy;
            conductRecord.Date = existingRecord.Date;

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(conductRecord);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Conduct record updated successfully!";
                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error updating conduct record: {ex.Message}");
                    TempData["Error"] = $"Error updating record: {ex.Message}";
                }
            }

            // Reload data if validation fails
            var students = await _context.Students
                .Where(s => s.Status == "Enrolled")
                .Select(s => new { s.StudentID, FullName = (s.FirstName ?? "") + " " + (s.LastName ?? "") })
                .OrderBy(s => s.FullName)
                .ToListAsync();

            ViewBag.Students = students;
            return View(conductRecord);
        }

        // GET: Conduct/Details/5
        public async Task<IActionResult> Details(int id)
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");

            try
            {
                var conductRecord = await _context.ConductRecords
                    .Include(c => c.Student)
                    .Include(c => c.Recorder)
                    .FirstOrDefaultAsync(c => c.ConductID == id);

                if (conductRecord == null) return NotFound();

                var viewModel = new ConductRecordViewModel
                {
                    ConductID = conductRecord.ConductID,
                    Date = conductRecord.Date,
                    Type = conductRecord.Type,
                    Description = conductRecord.Description,
                    ActionTaken = conductRecord.ActionTaken,
                    StudentID = conductRecord.StudentID,
                    StudentName = conductRecord.Student != null ? (conductRecord.Student.FirstName ?? "") + " " + (conductRecord.Student.LastName ?? "") : "Unknown",
                    RecorderName = conductRecord.Recorder != null ? (conductRecord.Recorder.FirstName ?? "") + " " + (conductRecord.Recorder.LastName ?? "") : "Unknown",
                    RecorderRole = conductRecord.Recorder != null ? (conductRecord.Recorder.StaffRole ?? "") : ""
                };

                return View(viewModel);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error loading details: {ex.Message}");
                return NotFound();
            }
        }

        // GET: Conduct/StudentRecords/5
        public async Task<IActionResult> StudentRecords(int studentId)
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");

            var student = await _context.Students.FindAsync(studentId);
            if (student == null) return NotFound();

            var records = await _context.ConductRecords
                .Include(c => c.Recorder)
                .Where(c => c.StudentID == studentId)
                .OrderByDescending(c => c.Date)
                .ToListAsync();

            var viewModels = records.Select(c => new ConductRecordViewModel
            {
                ConductID = c.ConductID,
                Date = c.Date,
                Type = c.Type,
                Description = c.Description,
                ActionTaken = c.ActionTaken,
                StudentID = c.StudentID,
                StudentName = student.FirstName + " " + student.LastName,
                RecorderName = c.Recorder != null ? (c.Recorder.FirstName ?? "") + " " + (c.Recorder.LastName ?? "") : "Unknown",
                RecorderRole = c.Recorder != null ? (c.Recorder.StaffRole ?? "") : ""
            }).ToList();

            ViewBag.Student = student;
            ViewBag.TotalRecords = viewModels.Count;
            ViewBag.PositiveCount = viewModels.Count(r => r.Type == "Positive");
            ViewBag.NegativeCount = viewModels.Count(r => r.Type == "Negative");

            return View(viewModels);
        }

        // GET: Conduct/Dashboard
        public async Task<IActionResult> Dashboard()
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");

            var currentMonth = DateTime.Now.Month;
            var currentYear = DateTime.Now.Year;

            var monthlyPositive = await _context.ConductRecords
                .CountAsync(c => c.Type == "Positive" && c.Date.Month == currentMonth && c.Date.Year == currentYear);
            var monthlyNegative = await _context.ConductRecords
                .CountAsync(c => c.Type == "Negative" && c.Date.Month == currentMonth && c.Date.Year == currentYear);

            var topStudents = await _context.ConductRecords
                .Include(c => c.Student)
                .GroupBy(c => c.StudentID)
                .Select(g => new
                {
                    StudentID = g.Key,
                    StudentName = g.First().Student.FirstName + " " + g.First().Student.LastName,
                    Count = g.Count()
                })
                .OrderByDescending(g => g.Count)
                .Take(5)
                .ToListAsync();

            ViewBag.MonthlyPositive = monthlyPositive;
            ViewBag.MonthlyNegative = monthlyNegative;
            ViewBag.TopStudents = topStudents;
            ViewBag.TotalRecords = await _context.ConductRecords.CountAsync();

            return View();
        }
    }

    // ViewModel for Conduct Records
    public class ConductRecordViewModel
    {
        public int ConductID { get; set; }
        public DateTime Date { get; set; }
        public string Type { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string ActionTaken { get; set; } = string.Empty;
        public int StudentID { get; set; }
        public string StudentName { get; set; } = string.Empty;
        public string RecorderName { get; set; } = string.Empty;
        public string RecorderRole { get; set; } = string.Empty;
    }
}