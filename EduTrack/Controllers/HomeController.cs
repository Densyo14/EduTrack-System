using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using EduTrack.Data;
using Microsoft.EntityFrameworkCore;
using System.Linq;

namespace EduTrack.Controllers
{
    public class HomeController : Controller
    {
        private readonly ApplicationDbContext _context;

        public HomeController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var username = HttpContext.Session.GetString("Username");
            var role = HttpContext.Session.GetString("Role");

            if (string.IsNullOrEmpty(username))
            {
                return RedirectToAction("Login", "Account");
            }

            ViewBag.Username = username;
            ViewBag.Role = role;
            ViewBag.CurrentDate = DateTime.Now.ToString("dddd, MMMM dd, yyyy");

            // Role-based dashboard routing
            switch (role)
            {
                case "Student":
                    return await ParentDashboard();
                case "Teacher":
                    return await TeacherDashboard();
                case "Principal":
                    return await PrincipalDashboard();
                case "Admin":
                    return await AdminDashboard();
                case "Registrar":
                    return await RegistrarDashboard();
                case "Cashier":
                    return await CashierDashboard();
                case "Guidance":
                    return await GuidanceDashboard();
                case "Nurse":
                    return await NurseDashboard();
                default:
                    return View("Index");
            }
        }

        // ==================== PARENT / STUDENT DASHBOARD ====================
        private async Task<IActionResult> ParentDashboard()
        {
            var username = HttpContext.Session.GetString("Username");
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Username == username);

            if (user != null)
            {
                var student = await _context.Students.FirstOrDefaultAsync(s => s.UserID == user.UserID);
                if (student != null)
                {
                    var enrollment = await _context.Enrollments
                        .Include(e => e.GradeLevel)
                        .Include(e => e.Section)
                        .FirstOrDefaultAsync(e => e.StudentID == student.StudentID && (e.Status == "Active" || e.Status == "Confirmed"));

                    ViewBag.StudentName = $"{student.FirstName} {student.LastName}";
                    ViewBag.GradeLevel = enrollment?.GradeLevel?.GradeName ?? "Not Enrolled";
                    ViewBag.Section = enrollment?.Section?.SectionName ?? "Not Assigned";

                    var grades = await _context.Grades
                        .Where(g => g.StudentID == student.StudentID && g.QuarterlyAverage.HasValue)
                        .ToListAsync();
                    ViewBag.AverageGrade = grades.Any() ? grades.Average(g => g.QuarterlyAverage ?? 0).ToString("F1") : "No grades yet";

                    var attendances = await _context.AttendanceStudents
                        .Where(a => a.StudentID == student.StudentID)
                        .ToListAsync();
                    var presentCount = attendances.Count(a => a.Status == "Present");
                    var totalDays = attendances.Count;
                    ViewBag.AttendanceRate = totalDays > 0 ? ((double)presentCount / totalDays * 100).ToString("F0") : "No data";

                    var billingBalance = await _context.Billings
                        .Where(b => b.StudentID == student.StudentID)
                        .SumAsync(b => b.Balance);
                    ViewBag.Balance = billingBalance.ToString("N2");
                }
            }
            return View("StudentDashboard");
        }

        // ==================== TEACHER DASHBOARD ====================
        private async Task<IActionResult> TeacherDashboard()
        {
            var username = HttpContext.Session.GetString("Username");
            var teacher = await _context.Staff
                .FirstOrDefaultAsync(s => s.User != null && s.User.Username == username);

            if (teacher != null)
            {
                var myClasses = await _context.Classes
                    .Include(c => c.Subject)
                    .Include(c => c.Section)
                        .ThenInclude(s => s.GradeLevel)
                    .Where(c => c.TeacherID == teacher.StaffID)
                    .ToListAsync();

                var totalStudents = 0;
                foreach (var cls in myClasses)
                {
                    var studentCount = await _context.Enrollments
                        .CountAsync(e => e.SectionID == cls.SectionID && e.Status == "Active");
                    totalStudents += studentCount;
                }

                // REMOVED: Activities reference - comment out or remove
                // var recentActivities = await _context.Activities
                //     .OrderByDescending(a => a.CreatedAt)
                //     .Take(5)
                //     .ToListAsync();
                // ViewBag.RecentActivities = recentActivities;

                // Temporary replacement
                ViewBag.RecentActivities = new List<dynamic>();

                ViewBag.MyClassCount = myClasses.Count;
                ViewBag.TotalStudents = totalStudents;
                ViewBag.TeacherName = $"{teacher.FirstName} {teacher.LastName}";
            }
            return View("TeacherDashboard");
        }

        // ==================== PRINCIPAL DASHBOARD ====================
        private async Task<IActionResult> PrincipalDashboard()
        {
            // Executive Summary - All KPIs in one dashboard
            var totalStudents = await _context.Students.CountAsync();
            var totalTeachers = await _context.Staff.CountAsync(s => s.StaffRole == "Teacher");
            var totalEnrolled = await _context.Enrollments.CountAsync(e => e.Status == "Active" || e.Status == "Confirmed");
            var totalCollections = await _context.Payments.SumAsync(p => (decimal?)p.AmountPaid) ?? 0;

            // Attendance Rate (全校)
            var allAttendances = await _context.AttendanceStudents.ToListAsync();
            var presentCount = allAttendances.Count(a => a.Status == "Present");
            var attendanceRate = allAttendances.Any() ? (double)presentCount / allAttendances.Count * 100 : 0;

            // Passing Rate (全校)
            var allGrades = await _context.Grades
                .Where(g => g.QuarterlyAverage.HasValue)
                .ToListAsync();
            var passingCount = allGrades.Count(g => g.QuarterlyAverage >= 75);
            var passingRate = allGrades.Any() ? (double)passingCount / allGrades.Count * 100 : 0;

            // Grade Level Distribution
            var gradeLevelDistribution = await _context.Enrollments
                .Where(e => e.Status == "Active")
                .GroupBy(e => e.GradeLevel.GradeName)
                .Select(g => new { Grade = g.Key, Count = g.Count() })
                .ToListAsync();

            // Recent System Logs
            var recentLogs = await _context.SystemLogs
                .OrderByDescending(l => l.Timestamp)
                .Take(10)
                .ToListAsync();

            ViewBag.TotalStudents = totalStudents;
            ViewBag.TotalTeachers = totalTeachers;
            ViewBag.TotalEnrolled = totalEnrolled;
            ViewBag.TotalCollections = totalCollections.ToString("N2");
            ViewBag.AttendanceRate = Math.Round(attendanceRate, 1);
            ViewBag.PassingRate = Math.Round(passingRate, 1);
            ViewBag.GradeLevelDistribution = gradeLevelDistribution;
            ViewBag.RecentLogs = recentLogs;

            return View("PrincipalDashboard");
        }

        // ==================== ADMIN DASHBOARD ====================
        private async Task<IActionResult> AdminDashboard()
        {
            var totalUsers = await _context.Users.CountAsync();
            var activeUsers = await _context.Users.CountAsync(u => u.IsActive);
            var totalRoles = await _context.Roles.CountAsync();
            var recentLogs = await _context.SystemLogs
                .OrderByDescending(l => l.Timestamp)
                .Take(20)
                .ToListAsync();

            ViewBag.TotalUsers = totalUsers;
            ViewBag.ActiveUsers = activeUsers;
            ViewBag.TotalRoles = totalRoles;
            ViewBag.RecentLogs = recentLogs;

            return View("AdminDashboard");
        }

        // ==================== REGISTRAR DASHBOARD ====================
        private async Task<IActionResult> RegistrarDashboard()
        {
            var totalStudents = await _context.Students.CountAsync();
            var enrolledThisYear = await _context.Enrollments
                .CountAsync(e => e.SchoolYear == "2025-2026" && (e.Status == "Active" || e.Status == "Confirmed"));
            var pendingEnrollments = await _context.Enrollments
                .CountAsync(e => e.Status == "Pending");
            var graduates = await _context.Students.CountAsync(s => s.Status == "Graduated");

            ViewBag.TotalStudents = totalStudents;
            ViewBag.EnrolledThisYear = enrolledThisYear;
            ViewBag.PendingEnrollments = pendingEnrollments;
            ViewBag.Graduates = graduates;

            return View("RegistrarDashboard");
        }

        // ==================== CASHIER DASHBOARD ====================
        private async Task<IActionResult> CashierDashboard()
        {
            var totalCollections = await _context.Payments.SumAsync(p => (decimal?)p.AmountPaid) ?? 0;
            var todayCollections = await _context.Payments
                .Where(p => p.PaymentDate.Date == DateTime.Today)
                .SumAsync(p => (decimal?)p.AmountPaid) ?? 0;
            var outstandingBalance = await _context.Billings.SumAsync(b => b.Balance);
            var recentPayments = await _context.Payments
                .Include(p => p.Billing)
                    .ThenInclude(b => b.Student)
                .OrderByDescending(p => p.PaymentDate)
                .Take(10)
                .ToListAsync();

            ViewBag.TotalCollections = totalCollections.ToString("N2");
            ViewBag.TodayCollections = todayCollections.ToString("N2");
            ViewBag.OutstandingBalance = outstandingBalance.ToString("N2");
            ViewBag.RecentPayments = recentPayments;

            return View("CashierDashboard");
        }

        // ==================== GUIDANCE DASHBOARD ====================
        private async Task<IActionResult> GuidanceDashboard()
        {
            var totalNegativeConduct = await _context.ConductRecords
                .CountAsync(c => c.Type == "Negative");
            var totalPositiveConduct = await _context.ConductRecords
                .CountAsync(c => c.Type == "Positive");
            var recentConduct = await _context.ConductRecords
                .Include(c => c.Student)
                .Include(c => c.Recorder)
                .OrderByDescending(c => c.Date)
                .Take(20)
                .ToListAsync();

            ViewBag.TotalNegative = totalNegativeConduct;
            ViewBag.TotalPositive = totalPositiveConduct;
            ViewBag.RecentConduct = recentConduct;

            return View("GuidanceDashboard");
        }

        // ==================== NURSE DASHBOARD ====================
        private async Task<IActionResult> NurseDashboard()
        {
            var totalClinicVisits = await _context.HealthRecords.CountAsync();
            var recentVisits = await _context.HealthRecords
                .Include(h => h.Student)
                .OrderByDescending(h => h.Date)
                .Take(20)
                .ToListAsync();
            var immunizationCount = await _context.HealthRecords
                .CountAsync(h => h.VisitType == "Immunization");

            ViewBag.TotalVisits = totalClinicVisits;
            ViewBag.ImmunizationCount = immunizationCount;
            ViewBag.RecentVisits = recentVisits;

            return View("NurseDashboard");
        }
    }
}