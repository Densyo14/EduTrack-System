using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using EduTrack.Data;
using EduTrack.Models;

namespace EduTrack.Controllers
{
    public class AttendanceController : Controller
    {
        private readonly ApplicationDbContext _context;

        public AttendanceController(ApplicationDbContext context)
        {
            _context = context;
        }

        private bool IsTeacherOrAdmin()
        {
            var role = HttpContext.Session.GetString("Role");
            return role == "Admin" || role == "Principal" || role == "Teacher";
        }

        private bool IsAdmin()
        {
            var role = HttpContext.Session.GetString("Role");
            return role == "Admin" || role == "Principal";
        }

        // ==================== SCHOOL YEAR SETTINGS ====================

        // GET: Attendance/SchoolYearSettings
        public async Task<IActionResult> SchoolYearSettings()
        {
            if (!IsAdmin()) return RedirectToAction("Login", "Account");

            var settings = await _context.SystemSettings
                .FirstOrDefaultAsync(s => s.Key == "SchoolYear");

            if (settings == null)
            {
                settings = new SystemSetting
                {
                    Key = "SchoolYear",
                    Value = DateTime.Now.Year + "-" + (DateTime.Now.Year + 1),
                    Description = "Current School Year"
                };
                _context.SystemSettings.Add(settings);
                await _context.SaveChangesAsync();
            }

            var holidays = await _context.Holidays
                .OrderBy(h => h.Date)
                .ToListAsync();

            ViewBag.Holidays = holidays;
            return View(settings);
        }

        // POST: Attendance/UpdateSchoolYear
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateSchoolYear(int id, string schoolYear, DateTime firstDay, DateTime lastDay)
        {
            if (!IsAdmin()) return RedirectToAction("Login", "Account");

            var setting = await _context.SystemSettings.FindAsync(id);
            if (setting != null)
            {
                setting.Value = schoolYear;
                setting.FirstDayOfSchool = firstDay;
                setting.LastDayOfSchool = lastDay;
                await _context.SaveChangesAsync();
                TempData["Success"] = "School year updated successfully!";
            }

            return RedirectToAction("SchoolYearSettings");
        }

        // POST: Attendance/AddHoliday
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddHoliday(DateTime date, string name)
        {
            if (!IsAdmin()) return RedirectToAction("Login", "Account");

            var holiday = new Holiday
            {
                Date = date,
                Name = name,
                IsNoClass = true
            };
            _context.Holidays.Add(holiday);
            await _context.SaveChangesAsync();

            TempData["Success"] = $"Holiday '{name}' added successfully!";
            return RedirectToAction("SchoolYearSettings");
        }

        // POST: Attendance/DeleteHoliday
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteHoliday(int id)
        {
            if (!IsAdmin()) return RedirectToAction("Login", "Account");

            var holiday = await _context.Holidays.FindAsync(id);
            if (holiday != null)
            {
                _context.Holidays.Remove(holiday);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Holiday removed!";
            }

            return RedirectToAction("SchoolYearSettings");
        }

        // ==================== STUDENT ATTENDANCE ====================

        // GET: Attendance/Student
        public async Task<IActionResult> Student(DateTime? date)
        {
            if (!IsTeacherOrAdmin()) return RedirectToAction("Login", "Account");

            var selectedDate = date ?? DateTime.Today;

            // Check if selected date is a holiday
            var isHoliday = await _context.Holidays.AnyAsync(h => h.Date.Date == selectedDate.Date && h.IsNoClass);
            if (isHoliday)
            {
                ViewBag.IsHoliday = true;
                ViewBag.HolidayName = (await _context.Holidays.FirstOrDefaultAsync(h => h.Date.Date == selectedDate.Date))?.Name;
            }

            var attendances = await _context.AttendanceStudents
                .Include(a => a.Student)
                .Where(a => a.Date.Date == selectedDate.Date)
                .ToListAsync();

            var allStudents = await _context.Students
                .Where(s => s.Status == "Enrolled")
                .Select(s => new { s.StudentID, FullName = (s.FirstName ?? "") + " " + (s.LastName ?? ""), s.Status })
                .ToListAsync();

            // Get date range for navigation
            var schoolYearSetting = await _context.SystemSettings
                .FirstOrDefaultAsync(s => s.Key == "SchoolYear");

            var minDate = schoolYearSetting?.FirstDayOfSchool ?? new DateTime(DateTime.Now.Year, 6, 1);
            var maxDate = schoolYearSetting?.LastDayOfSchool ?? new DateTime(DateTime.Now.Year + 1, 3, 31);

            // Get statistics for the selected date
            var presentCount = attendances.Count(a => a.Status == "Present");
            var absentCount = attendances.Count(a => a.Status == "Absent");
            var lateCount = attendances.Count(a => a.Status == "Late");
            var excusedCount = attendances.Count(a => a.Status == "Excused");
            var totalRecorded = attendances.Count;

            ViewBag.Today = selectedDate;
            ViewBag.AllStudents = allStudents;
            ViewBag.Attendances = attendances;
            ViewBag.MinDate = minDate;
            ViewBag.MaxDate = maxDate;
            ViewBag.PresentCount = presentCount;
            ViewBag.AbsentCount = absentCount;
            ViewBag.LateCount = lateCount;
            ViewBag.ExcusedCount = excusedCount;
            ViewBag.TotalRecorded = totalRecorded;

            return View();
        }

        // POST: Attendance/RecordStudent
        [HttpPost]
        public async Task<IActionResult> RecordStudent(int studentId, string status, string remarks, DateTime date)
        {
            if (!IsTeacherOrAdmin()) return RedirectToAction("Login", "Account");

            try
            {
                var targetDate = date.Date;
                var existing = await _context.AttendanceStudents
                    .FirstOrDefaultAsync(a => a.StudentID == studentId && a.Date.Date == targetDate);

                if (existing != null)
                {
                    existing.Status = status ?? "Present";
                    existing.Remarks = remarks ?? "";
                    _context.Update(existing);
                }
                else
                {
                    var attendance = new AttendanceStudent
                    {
                        StudentID = studentId,
                        Date = targetDate,
                        Status = status ?? "Present",
                        Remarks = remarks ?? ""
                    };
                    _context.Add(attendance);
                }

                await _context.SaveChangesAsync();
                TempData["Success"] = $"Attendance recorded for {targetDate:MMM dd, yyyy}";
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error saving attendance: {ex.Message}");
                TempData["Error"] = "Error saving attendance";
            }

            return RedirectToAction("Student", new { date = date });
        }

        // ==================== STAFF ATTENDANCE ====================

        // GET: Attendance/Staff
        public async Task<IActionResult> Staff(DateTime? date)
        {
            if (!IsTeacherOrAdmin()) return RedirectToAction("Login", "Account");

            var selectedDate = date ?? DateTime.Today;

            var attendances = await _context.AttendanceStaff
                .Include(a => a.Staff)
                .Where(a => a.Date.Date == selectedDate.Date)
                .ToListAsync();

            var allStaff = await _context.Staff
                .Select(s => new { s.StaffID, FullName = (s.FirstName ?? "") + " " + (s.LastName ?? ""), s.StaffRole })
                .ToListAsync();

            var schoolYearSetting = await _context.SystemSettings
                .FirstOrDefaultAsync(s => s.Key == "SchoolYear");

            var minDate = schoolYearSetting?.FirstDayOfSchool ?? new DateTime(DateTime.Now.Year, 6, 1);
            var maxDate = schoolYearSetting?.LastDayOfSchool ?? new DateTime(DateTime.Now.Year + 1, 3, 31);

            ViewBag.Today = selectedDate;
            ViewBag.AllStaff = allStaff;
            ViewBag.Attendances = attendances;
            ViewBag.MinDate = minDate;
            ViewBag.MaxDate = maxDate;

            return View();
        }

        // POST: Attendance/RecordStaff
        [HttpPost]
        public async Task<IActionResult> RecordStaff(int staffId, string status, TimeSpan? timeIn, TimeSpan? timeOut, DateTime date)
        {
            if (!IsTeacherOrAdmin()) return RedirectToAction("Login", "Account");

            try
            {
                var targetDate = date.Date;
                var existing = await _context.AttendanceStaff
                    .FirstOrDefaultAsync(a => a.StaffID == staffId && a.Date.Date == targetDate);

                if (existing != null)
                {
                    existing.Status = status ?? "Present";
                    if (timeIn.HasValue) existing.TimeIn = timeIn.Value;
                    if (timeOut.HasValue) existing.TimeOut = timeOut.Value;
                    _context.Update(existing);
                }
                else
                {
                    var attendance = new AttendanceStaff
                    {
                        StaffID = staffId,
                        Date = targetDate,
                        Status = status ?? "Present",
                        TimeIn = timeIn,
                        TimeOut = timeOut
                    };
                    _context.Add(attendance);
                }

                await _context.SaveChangesAsync();
                TempData["Success"] = $"Staff attendance recorded for {targetDate:MMM dd, yyyy}";
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error saving staff attendance: {ex.Message}");
                TempData["Error"] = "Error saving attendance";
            }

            return RedirectToAction("Staff", new { date = date });
        }

        // ==================== MY ATTENDANCE (Teacher Clock In/Out) ====================

        public async Task<IActionResult> MyAttendance(DateTime? date)
        {
            var userId = HttpContext.Session.GetInt32("UserID");
            if (!userId.HasValue) return RedirectToAction("Login", "Account");

            var staff = await _context.Staff.FirstOrDefaultAsync(s => s.UserID == userId.Value);
            if (staff == null) return RedirectToAction("Login", "Account");

            var selectedDate = date ?? DateTime.Today;
            var todayAttendance = await _context.AttendanceStaff
                .FirstOrDefaultAsync(a => a.StaffID == staff.StaffID && a.Date.Date == selectedDate.Date);

            var recentRecords = await _context.AttendanceStaff
                .Where(a => a.StaffID == staff.StaffID)
                .OrderByDescending(a => a.Date)
                .Take(30)
                .ToListAsync();

            // Get date range for navigation
            var schoolYearSetting = await _context.SystemSettings
                .FirstOrDefaultAsync(s => s.Key == "SchoolYear");

            var minDate = schoolYearSetting?.FirstDayOfSchool ?? new DateTime(DateTime.Now.Year, 6, 1);
            var maxDate = schoolYearSetting?.LastDayOfSchool ?? new DateTime(DateTime.Now.Year + 1, 3, 31);

            ViewBag.Today = selectedDate;
            ViewBag.TodayAttendance = todayAttendance;
            ViewBag.RecentRecords = recentRecords;
            ViewBag.MinDate = minDate;
            ViewBag.MaxDate = maxDate;

            return View();
        }

        // POST: Attendance/ClockIn
        [HttpPost]
        public async Task<IActionResult> ClockIn(DateTime date)
        {
            var userId = HttpContext.Session.GetInt32("UserID");
            if (!userId.HasValue) return RedirectToAction("Login", "Account");

            var staff = await _context.Staff.FirstOrDefaultAsync(s => s.UserID == userId.Value);
            if (staff == null) return RedirectToAction("Login", "Account");

            var targetDate = date.Date;
            var existing = await _context.AttendanceStaff
                .FirstOrDefaultAsync(a => a.StaffID == staff.StaffID && a.Date.Date == targetDate);

            if (existing != null && existing.TimeIn.HasValue)
            {
                TempData["Error"] = "You have already clocked in for this day.";
                return RedirectToAction("MyAttendance", new { date = targetDate });
            }

            var now = DateTime.Now;
            var isLate = now.TimeOfDay > new TimeSpan(8, 30, 0);

            if (existing != null)
            {
                existing.TimeIn = now.TimeOfDay;
                existing.Status = isLate ? "Late" : "Present";
                _context.Update(existing);
            }
            else
            {
                var attendance = new AttendanceStaff
                {
                    StaffID = staff.StaffID,
                    Date = targetDate,
                    TimeIn = now.TimeOfDay,
                    Status = isLate ? "Late" : "Present"
                };
                _context.AttendanceStaff.Add(attendance);
            }

            await _context.SaveChangesAsync();
            TempData["Success"] = $"Clocked in at {now:hh:mm tt} for {targetDate:MMM dd, yyyy}. {(isLate ? "You are late!" : "Good morning!")}";
            return RedirectToAction("MyAttendance", new { date = targetDate });
        }

        // POST: Attendance/ClockOut
        [HttpPost]
        public async Task<IActionResult> ClockOut(DateTime date)
        {
            var userId = HttpContext.Session.GetInt32("UserID");
            if (!userId.HasValue) return RedirectToAction("Login", "Account");

            var staff = await _context.Staff.FirstOrDefaultAsync(s => s.UserID == userId.Value);
            if (staff == null) return RedirectToAction("Login", "Account");

            var targetDate = date.Date;
            var attendance = await _context.AttendanceStaff
                .FirstOrDefaultAsync(a => a.StaffID == staff.StaffID && a.Date.Date == targetDate);

            if (attendance == null)
            {
                TempData["Error"] = "You haven't clocked in for this day.";
                return RedirectToAction("MyAttendance", new { date = targetDate });
            }

            if (attendance.TimeOut.HasValue)
            {
                TempData["Error"] = "You have already clocked out for this day.";
                return RedirectToAction("MyAttendance", new { date = targetDate });
            }

            var now = DateTime.Now;
            attendance.TimeOut = now.TimeOfDay;

            await _context.SaveChangesAsync();

            var hours = (now.TimeOfDay - attendance.TimeIn.Value).TotalHours;
            TempData["Success"] = $"Clocked out at {now:hh:mm tt} for {targetDate:MMM dd, yyyy}. Total hours: {hours:F1} hours.";
            return RedirectToAction("MyAttendance", new { date = targetDate });
        }
    }
}