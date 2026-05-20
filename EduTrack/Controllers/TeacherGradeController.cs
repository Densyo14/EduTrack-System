using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using EduTrack.Data;
using EduTrack.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace EduTrack.Controllers
{
    public class TeacherGradeController : Controller
    {
        private readonly ApplicationDbContext _context;

        public TeacherGradeController(ApplicationDbContext context)
        {
            _context = context;
        }

        private bool IsTeacher()
        {
            var role = HttpContext.Session.GetString("Role");
            return role == "Admin" || role == "Principal" || role == "Teacher";
        }

        private async Task<int?> GetCurrentTeacherId()
        {
            var username = HttpContext.Session.GetString("Username");
            var teacher = await _context.Staff
                .FirstOrDefaultAsync(s => s.User != null && s.User.Username == username);
            return teacher?.StaffID;
        }

        // ==================== MY CLASSES ====================
        public async Task<IActionResult> MyClasses()
        {
            if (!IsTeacher()) return RedirectToAction("Login", "Account");

            var teacherId = await GetCurrentTeacherId();
            if (teacherId == null)
            {
                ViewBag.Classes = new List<Class>();
                return View();
            }

            var classes = await _context.Classes
                .Include(c => c.Subject)
                .Include(c => c.Section)
                    .ThenInclude(s => s.GradeLevel)
                .Where(c => c.TeacherID == teacherId)
                .ToListAsync();

            var classWithCounts = new List<dynamic>();
            foreach (var cls in classes)
            {
                var studentCount = await _context.Enrollments
                    .CountAsync(e => e.SectionID == cls.SectionID && e.Status == "Active");

                classWithCounts.Add(new
                {
                    Class = cls,
                    StudentCount = studentCount
                });
            }

            ViewBag.ClassWithCounts = classWithCounts;
            return View();
        }

        // ==================== QUIZZES ====================
        public async Task<IActionResult> ManageQuizzes(int? classId, int quarter = 1)
        {
            if (!IsTeacher()) return RedirectToAction("Login", "Account");

            var teacherId = await GetCurrentTeacherId();
            var myClasses = await _context.Classes
                .Include(c => c.Subject)
                .Include(c => c.Section)
                .Where(c => c.TeacherID == teacherId)
                .ToListAsync();

            ViewBag.MyClasses = myClasses;
            ViewBag.SelectedClassId = classId;
            ViewBag.Quarter = quarter;

            if (classId.HasValue)
            {
                var classInfo = await _context.Classes.FindAsync(classId.Value);
                if (classInfo != null)
                {
                    bool isReleased = await _context.Grades
                        .AnyAsync(g => g.ClassID == classId && g.Quarter == quarter && g.IsReleased == true);
                    ViewBag.IsReleased = isReleased;

                    var quizzes = await _context.Quizzes
                        .Where(q => q.ClassID == classId && q.Quarter == quarter)
                        .OrderBy(q => q.Title)
                        .ToListAsync();

                    var students = await _context.Enrollments
                        .Include(e => e.Student)
                        .Where(e => e.SectionID == classInfo.SectionID && e.Status == "Active")
                        .Select(e => e.Student)
                        .ToListAsync();

                    var studentScores = new Dictionary<int, Dictionary<int, int?>>();
                    foreach (var student in students)
                    {
                        var scores = new Dictionary<int, int?>();
                        foreach (var quiz in quizzes)
                        {
                            var studentQuiz = await _context.StudentQuizzes
                                .FirstOrDefaultAsync(sq => sq.StudentID == student.StudentID && sq.QuizID == quiz.QuizID);
                            scores[quiz.QuizID] = studentQuiz?.Score;
                        }
                        studentScores[student.StudentID] = scores;
                    }

                    ViewBag.Quizzes = quizzes;
                    ViewBag.Students = students;
                    ViewBag.StudentScores = studentScores;
                }
            }

            return View();
        }

        [HttpPost]
        public async Task<IActionResult> AddQuiz(int classId, int quarter, string title, int totalItems)
        {
            if (!IsTeacher()) return RedirectToAction("Login", "Account");

            if (string.IsNullOrWhiteSpace(title))
            {
                TempData["Error"] = "Quiz title is required.";
                return RedirectToAction("ManageQuizzes", new { classId, quarter });
            }

            var quiz = new Quiz
            {
                ClassID = classId,
                Quarter = quarter,
                Title = title.Trim(),
                TotalItems = totalItems > 0 ? totalItems : 10
            };

            _context.Quizzes.Add(quiz);
            await _context.SaveChangesAsync();

            TempData["Success"] = $"Quiz '{title}' added successfully.";
            return RedirectToAction("ManageQuizzes", new { classId, quarter });
        }

        [HttpPost]
        public async Task<IActionResult> SaveQuizScores(int quizId, List<int> studentIds, List<int?> scores)
        {
            if (!IsTeacher()) return RedirectToAction("Login", "Account");

            if (studentIds == null || scores == null || studentIds.Count != scores.Count)
                return BadRequest(new { success = false, message = "Invalid data" });

            for (int i = 0; i < studentIds.Count; i++)
            {
                var existing = await _context.StudentQuizzes
                    .FirstOrDefaultAsync(sq => sq.StudentID == studentIds[i] && sq.QuizID == quizId);

                if (existing != null)
                {
                    existing.Score = scores[i];
                    _context.Update(existing);
                }
                else
                {
                    var studentQuiz = new StudentQuiz
                    {
                        StudentID = studentIds[i],
                        QuizID = quizId,
                        Score = scores[i]
                    };
                    _context.Add(studentQuiz);
                }
            }

            await _context.SaveChangesAsync();
            return Ok(new { success = true });
        }

        [HttpPost]
        public async Task<IActionResult> DeleteQuiz(int quizId, int classId, int quarter)
        {
            if (!IsTeacher()) return RedirectToAction("Login", "Account");

            var quiz = await _context.Quizzes.FindAsync(quizId);
            if (quiz != null)
            {
                _context.Quizzes.Remove(quiz);
                await _context.SaveChangesAsync();
            }

            return RedirectToAction("ManageQuizzes", new { classId, quarter });
        }

        [HttpPost]
        public async Task<IActionResult> ReleaseQuiz(int quizId, int classId, int quarter)
        {
            if (!IsTeacher()) return RedirectToAction("Login", "Account");

            var quiz = await _context.Quizzes.FindAsync(quizId);
            if (quiz != null)
            {
                quiz.IsPosted = true;
                quiz.PostedDate = DateTime.Now;
                await _context.SaveChangesAsync();
            }

            return RedirectToAction("ManageQuizzes", new { classId, quarter });
        }

        [HttpPost]
        public async Task<IActionResult> UnreleaseQuiz(int quizId, int classId, int quarter)
        {
            if (!IsTeacher()) return RedirectToAction("Login", "Account");

            var quiz = await _context.Quizzes.FindAsync(quizId);
            if (quiz != null)
            {
                quiz.IsPosted = false;
                quiz.PostedDate = null;
                await _context.SaveChangesAsync();
            }

            return RedirectToAction("ManageQuizzes", new { classId, quarter });
        }

        // ==================== ASSIGNMENTS ====================
        public async Task<IActionResult> ManageAssignments(int? classId, int quarter = 1)
        {
            if (!IsTeacher()) return RedirectToAction("Login", "Account");

            var teacherId = await GetCurrentTeacherId();
            var myClasses = await _context.Classes
                .Include(c => c.Subject)
                .Include(c => c.Section)
                .Where(c => c.TeacherID == teacherId)
                .ToListAsync();

            ViewBag.MyClasses = myClasses;
            ViewBag.SelectedClassId = classId;
            ViewBag.Quarter = quarter;

            if (classId.HasValue)
            {
                var classInfo = await _context.Classes.FindAsync(classId.Value);
                if (classInfo != null)
                {
                    bool isReleased = await _context.Grades
                        .AnyAsync(g => g.ClassID == classId && g.Quarter == quarter && g.IsReleased == true);
                    ViewBag.IsReleased = isReleased;

                    var assignments = await _context.Assignments
                        .Where(a => a.ClassID == classId && a.Quarter == quarter)
                        .OrderBy(a => a.Title)
                        .ToListAsync();

                    var students = await _context.Enrollments
                        .Include(e => e.Student)
                        .Where(e => e.SectionID == classInfo.SectionID && e.Status == "Active")
                        .Select(e => e.Student)
                        .ToListAsync();

                    var studentScores = new Dictionary<int, Dictionary<int, int?>>();
                    foreach (var student in students)
                    {
                        var scores = new Dictionary<int, int?>();
                        foreach (var assignment in assignments)
                        {
                            var studentAssignment = await _context.StudentAssignments
                                .FirstOrDefaultAsync(sa => sa.StudentID == student.StudentID && sa.AssignmentID == assignment.AssignmentID);
                            scores[assignment.AssignmentID] = studentAssignment?.Score;
                        }
                        studentScores[student.StudentID] = scores;
                    }

                    ViewBag.Assignments = assignments;
                    ViewBag.Students = students;
                    ViewBag.StudentScores = studentScores;
                }
            }

            return View();
        }

        [HttpPost]
        public async Task<IActionResult> AddAssignment(int classId, int quarter, string title, int totalItems)
        {
            if (!IsTeacher()) return RedirectToAction("Login", "Account");

            if (string.IsNullOrWhiteSpace(title))
            {
                TempData["Error"] = "Assignment title is required.";
                return RedirectToAction("ManageAssignments", new { classId, quarter });
            }

            var assignment = new Assignment
            {
                ClassID = classId,
                Quarter = quarter,
                Title = title.Trim(),
                TotalItems = totalItems > 0 ? totalItems : 10
            };

            _context.Assignments.Add(assignment);
            await _context.SaveChangesAsync();

            TempData["Success"] = $"Assignment '{title}' added successfully.";
            return RedirectToAction("ManageAssignments", new { classId, quarter });
        }

        [HttpPost]
        public async Task<IActionResult> SaveAssignmentScores(int assignmentId, List<int> studentIds, List<int?> scores)
        {
            if (!IsTeacher()) return RedirectToAction("Login", "Account");

            if (studentIds == null || scores == null || studentIds.Count != scores.Count)
                return BadRequest(new { success = false, message = "Invalid data" });

            for (int i = 0; i < studentIds.Count; i++)
            {
                var existing = await _context.StudentAssignments
                    .FirstOrDefaultAsync(sa => sa.StudentID == studentIds[i] && sa.AssignmentID == assignmentId);

                if (existing != null)
                {
                    existing.Score = scores[i];
                    _context.Update(existing);
                }
                else
                {
                    var studentAssignment = new StudentAssignment
                    {
                        StudentID = studentIds[i],
                        AssignmentID = assignmentId,
                        Score = scores[i]
                    };
                    _context.Add(studentAssignment);
                }
            }

            await _context.SaveChangesAsync();
            return Ok(new { success = true });
        }

        [HttpPost]
        public async Task<IActionResult> DeleteAssignment(int assignmentId, int classId, int quarter)
        {
            if (!IsTeacher()) return RedirectToAction("Login", "Account");

            var assignment = await _context.Assignments.FindAsync(assignmentId);
            if (assignment != null)
            {
                _context.Assignments.Remove(assignment);
                await _context.SaveChangesAsync();
            }

            return RedirectToAction("ManageAssignments", new { classId, quarter });
        }

        [HttpPost]
        public async Task<IActionResult> ReleaseAssignment(int assignmentId, int classId, int quarter)
        {
            if (!IsTeacher()) return RedirectToAction("Login", "Account");

            var assignment = await _context.Assignments.FindAsync(assignmentId);
            if (assignment != null)
            {
                assignment.IsPosted = true;
                assignment.PostedDate = DateTime.Now;
                await _context.SaveChangesAsync();
            }

            return RedirectToAction("ManageAssignments", new { classId, quarter });
        }

        [HttpPost]
        public async Task<IActionResult> UnreleaseAssignment(int assignmentId, int classId, int quarter)
        {
            if (!IsTeacher()) return RedirectToAction("Login", "Account");

            var assignment = await _context.Assignments.FindAsync(assignmentId);
            if (assignment != null)
            {
                assignment.IsPosted = false;
                assignment.PostedDate = null;
                await _context.SaveChangesAsync();
            }

            return RedirectToAction("ManageAssignments", new { classId, quarter });
        }

        // ==================== EXAMS ====================
        public async Task<IActionResult> ManageExams(int? classId, int quarter = 1)
        {
            if (!IsTeacher()) return RedirectToAction("Login", "Account");

            var teacherId = await GetCurrentTeacherId();
            var myClasses = await _context.Classes
                .Include(c => c.Subject)
                .Include(c => c.Section)
                .Where(c => c.TeacherID == teacherId)
                .ToListAsync();

            ViewBag.MyClasses = myClasses;
            ViewBag.SelectedClassId = classId;
            ViewBag.Quarter = quarter;

            if (classId.HasValue)
            {
                var classInfo = await _context.Classes.FindAsync(classId.Value);
                if (classInfo != null)
                {
                    bool isReleased = await _context.Grades
                        .AnyAsync(g => g.ClassID == classId && g.Quarter == quarter && g.IsReleased == true);
                    ViewBag.IsReleased = isReleased;

                    var exams = await _context.Exams
                        .Where(e => e.ClassID == classId && e.Quarter == quarter)
                        .OrderBy(e => e.Title)
                        .ToListAsync();

                    var students = await _context.Enrollments
                        .Include(e => e.Student)
                        .Where(e => e.SectionID == classInfo.SectionID && e.Status == "Active")
                        .Select(e => e.Student)
                        .ToListAsync();

                    var studentScores = new Dictionary<int, Dictionary<int, int?>>();
                    foreach (var student in students)
                    {
                        var scores = new Dictionary<int, int?>();
                        foreach (var exam in exams)
                        {
                            var studentExam = await _context.StudentExams
                                .FirstOrDefaultAsync(se => se.StudentID == student.StudentID && se.ExamID == exam.ExamID);
                            scores[exam.ExamID] = studentExam?.Score;
                        }
                        studentScores[student.StudentID] = scores;
                    }

                    ViewBag.Exams = exams;
                    ViewBag.Students = students;
                    ViewBag.StudentScores = studentScores;
                }
            }

            return View();
        }

        [HttpPost]
        public async Task<IActionResult> AddExam(int classId, int quarter, string title, int totalItems)
        {
            if (!IsTeacher()) return RedirectToAction("Login", "Account");

            if (string.IsNullOrWhiteSpace(title))
            {
                TempData["Error"] = "Exam title is required.";
                return RedirectToAction("ManageExams", new { classId, quarter });
            }

            var exam = new Exam
            {
                ClassID = classId,
                Quarter = quarter,
                Title = title.Trim(),
                TotalItems = totalItems > 0 ? totalItems : 50
            };

            _context.Exams.Add(exam);
            await _context.SaveChangesAsync();

            TempData["Success"] = $"Exam '{title}' added successfully.";
            return RedirectToAction("ManageExams", new { classId, quarter });
        }

        [HttpPost]
        public async Task<IActionResult> SaveExamScores(int examId, List<int> studentIds, List<int?> scores)
        {
            if (!IsTeacher()) return RedirectToAction("Login", "Account");

            if (studentIds == null || scores == null || studentIds.Count != scores.Count)
                return BadRequest(new { success = false, message = "Invalid data" });

            for (int i = 0; i < studentIds.Count; i++)
            {
                var existing = await _context.StudentExams
                    .FirstOrDefaultAsync(se => se.StudentID == studentIds[i] && se.ExamID == examId);

                if (existing != null)
                {
                    existing.Score = scores[i];
                    _context.Update(existing);
                }
                else
                {
                    var studentExam = new StudentExam
                    {
                        StudentID = studentIds[i],
                        ExamID = examId,
                        Score = scores[i]
                    };
                    _context.Add(studentExam);
                }
            }

            await _context.SaveChangesAsync();
            return Ok(new { success = true });
        }

        [HttpPost]
        public async Task<IActionResult> DeleteExam(int examId, int classId, int quarter)
        {
            if (!IsTeacher()) return RedirectToAction("Login", "Account");

            var exam = await _context.Exams.FindAsync(examId);
            if (exam != null)
            {
                _context.Exams.Remove(exam);
                await _context.SaveChangesAsync();
            }

            return RedirectToAction("ManageExams", new { classId, quarter });
        }

        [HttpPost]
        public async Task<IActionResult> ReleaseExam(int examId, int classId, int quarter)
        {
            if (!IsTeacher()) return RedirectToAction("Login", "Account");

            var exam = await _context.Exams.FindAsync(examId);
            if (exam != null)
            {
                exam.IsPosted = true;
                exam.PostedDate = DateTime.Now;
                await _context.SaveChangesAsync();
            }

            return RedirectToAction("ManageExams", new { classId, quarter });
        }

        // ==================== ACTIVITIES ====================
        public async Task<IActionResult> ManageActivities(int? classId, int quarter = 1)
        {
            if (!IsTeacher()) return RedirectToAction("Login", "Account");

            var teacherId = await GetCurrentTeacherId();
            var myClasses = await _context.Classes
                .Include(c => c.Subject)
                .Include(c => c.Section)
                .Where(c => c.TeacherID == teacherId)
                .ToListAsync();

            ViewBag.MyClasses = myClasses;
            ViewBag.SelectedClassId = classId;
            ViewBag.Quarter = quarter;

            if (classId.HasValue)
            {
                var classInfo = await _context.Classes.FindAsync(classId.Value);
                if (classInfo != null)
                {
                    bool isReleased = await _context.Grades
                        .AnyAsync(g => g.ClassID == classId && g.Quarter == quarter && g.IsReleased == true);
                    ViewBag.IsReleased = isReleased;

                    var activities = await _context.ClassActivities
                        .Where(a => a.ClassID == classId && a.Quarter == quarter)
                        .OrderBy(a => a.Title)
                        .ToListAsync();

                    var students = await _context.Enrollments
                        .Include(e => e.Student)
                        .Where(e => e.SectionID == classInfo.SectionID && e.Status == "Active")
                        .Select(e => e.Student)
                        .ToListAsync();

                    var studentScores = new Dictionary<int, Dictionary<int, int?>>();
                    foreach (var student in students)
                    {
                        var scores = new Dictionary<int, int?>();
                        foreach (var activity in activities)
                        {
                            var studentActivity = await _context.StudentClassActivities
                                .FirstOrDefaultAsync(sa => sa.StudentID == student.StudentID && sa.ClassActivityID == activity.ClassActivityID);
                            scores[activity.ClassActivityID] = studentActivity?.Score;
                        }
                        studentScores[student.StudentID] = scores;
                    }

                    ViewBag.Activities = activities;
                    ViewBag.Students = students;
                    ViewBag.StudentScores = studentScores;
                }
            }

            return View();
        }

        [HttpPost]
        public async Task<IActionResult> AddActivity(int classId, int quarter, string title, int totalItems)
        {
            if (!IsTeacher()) return RedirectToAction("Login", "Account");

            if (string.IsNullOrWhiteSpace(title))
            {
                TempData["Error"] = "Activity title is required.";
                return RedirectToAction("ManageActivities", new { classId, quarter });
            }

            var activity = new ClassActivity
            {
                ClassID = classId,
                Quarter = quarter,
                Title = title.Trim(),
                TotalItems = totalItems > 0 ? totalItems : 10
            };

            _context.ClassActivities.Add(activity);
            await _context.SaveChangesAsync();

            TempData["Success"] = $"Activity '{title}' added successfully.";
            return RedirectToAction("ManageActivities", new { classId, quarter });
        }

        [HttpPost]
        public async Task<IActionResult> SaveActivityScores(int activityId, List<int> studentIds, List<int?> scores)
        {
            if (!IsTeacher()) return RedirectToAction("Login", "Account");

            if (studentIds == null || scores == null || studentIds.Count != scores.Count)
                return BadRequest(new { success = false, message = "Invalid data" });

            for (int i = 0; i < studentIds.Count; i++)
            {
                var existing = await _context.StudentClassActivities
                    .FirstOrDefaultAsync(sa => sa.StudentID == studentIds[i] && sa.ClassActivityID == activityId);

                if (existing != null)
                {
                    existing.Score = scores[i];
                    _context.Update(existing);
                }
                else
                {
                    var studentActivity = new StudentClassActivity
                    {
                        StudentID = studentIds[i],
                        ClassActivityID = activityId,
                        Score = scores[i]
                    };
                    _context.Add(studentActivity);
                }
            }

            await _context.SaveChangesAsync();
            return Ok(new { success = true });
        }

        [HttpPost]
        public async Task<IActionResult> DeleteActivity(int activityId, int classId, int quarter)
        {
            if (!IsTeacher()) return RedirectToAction("Login", "Account");

            var activity = await _context.ClassActivities.FindAsync(activityId);
            if (activity != null)
            {
                _context.ClassActivities.Remove(activity);
                await _context.SaveChangesAsync();
            }

            return RedirectToAction("ManageActivities", new { classId, quarter });
        }

        [HttpPost]
        public async Task<IActionResult> ReleaseActivity(int activityId, int classId, int quarter)
        {
            if (!IsTeacher()) return RedirectToAction("Login", "Account");

            var activity = await _context.ClassActivities.FindAsync(activityId);
            if (activity != null)
            {
                activity.IsPosted = true;
                activity.PostedDate = DateTime.Now;
                await _context.SaveChangesAsync();
            }

            return RedirectToAction("ManageActivities", new { classId, quarter });
        }

        // ==================== PERFORMANCE TASKS ====================
        public async Task<IActionResult> ManagePerformanceTasks(int? classId, int quarter = 1)
        {
            if (!IsTeacher()) return RedirectToAction("Login", "Account");

            var teacherId = await GetCurrentTeacherId();
            var myClasses = await _context.Classes
                .Include(c => c.Subject)
                .Include(c => c.Section)
                .Where(c => c.TeacherID == teacherId)
                .ToListAsync();

            ViewBag.MyClasses = myClasses;
            ViewBag.SelectedClassId = classId;
            ViewBag.Quarter = quarter;

            if (classId.HasValue)
            {
                var classInfo = await _context.Classes.FindAsync(classId.Value);
                if (classInfo != null)
                {
                    bool isReleased = await _context.Grades
                        .AnyAsync(g => g.ClassID == classId && g.Quarter == quarter && g.IsReleased == true);
                    ViewBag.IsReleased = isReleased;

                    var tasks = await _context.PerformanceTasks
                        .Where(p => p.ClassID == classId && p.Quarter == quarter)
                        .OrderBy(p => p.Title)
                        .ToListAsync();

                    var students = await _context.Enrollments
                        .Include(e => e.Student)
                        .Where(e => e.SectionID == classInfo.SectionID && e.Status == "Active")
                        .Select(e => e.Student)
                        .ToListAsync();

                    var studentScores = new Dictionary<int, Dictionary<int, int?>>();
                    foreach (var student in students)
                    {
                        var scores = new Dictionary<int, int?>();
                        foreach (var task in tasks)
                        {
                            var studentTask = await _context.StudentPerformanceTasks
                                .FirstOrDefaultAsync(sp => sp.StudentID == student.StudentID && sp.PerformanceTaskID == task.PerformanceTaskID);
                            scores[task.PerformanceTaskID] = studentTask?.Score;
                        }
                        studentScores[student.StudentID] = scores;
                    }

                    ViewBag.PerformanceTasks = tasks;
                    ViewBag.Students = students;
                    ViewBag.StudentScores = studentScores;
                }
            }

            return View();
        }

        [HttpPost]
        public async Task<IActionResult> AddPerformanceTask(int classId, int quarter, string title, int totalItems)
        {
            if (!IsTeacher()) return RedirectToAction("Login", "Account");

            if (string.IsNullOrWhiteSpace(title))
            {
                TempData["Error"] = "Performance task title is required.";
                return RedirectToAction("ManagePerformanceTasks", new { classId, quarter });
            }

            var task = new PerformanceTask
            {
                ClassID = classId,
                Quarter = quarter,
                Title = title.Trim(),
                TotalItems = totalItems > 0 ? totalItems : 100
            };

            _context.PerformanceTasks.Add(task);
            await _context.SaveChangesAsync();

            TempData["Success"] = $"Performance task '{title}' added successfully.";
            return RedirectToAction("ManagePerformanceTasks", new { classId, quarter });
        }

        [HttpPost]
        public async Task<IActionResult> SavePerformanceTaskScores(int taskId, List<int> studentIds, List<int?> scores, List<string> remarks)
        {
            if (!IsTeacher()) return RedirectToAction("Login", "Account");

            if (studentIds == null || scores == null || studentIds.Count != scores.Count)
                return BadRequest(new { success = false, message = "Invalid data" });

            for (int i = 0; i < studentIds.Count; i++)
            {
                var existing = await _context.StudentPerformanceTasks
                    .FirstOrDefaultAsync(sp => sp.StudentID == studentIds[i] && sp.PerformanceTaskID == taskId);

                var remarkValue = (remarks != null && remarks.Count > i) ? (remarks[i] ?? "") : "";

                if (existing != null)
                {
                    existing.Score = scores[i];
                    existing.Remarks = remarkValue;
                    _context.Update(existing);
                }
                else
                {
                    var studentTask = new StudentPerformanceTask
                    {
                        StudentID = studentIds[i],
                        PerformanceTaskID = taskId,
                        Score = scores[i],
                        Remarks = remarkValue
                    };
                    _context.Add(studentTask);
                }
            }

            await _context.SaveChangesAsync();
            return Ok(new { success = true });
        }

        [HttpPost]
        public async Task<IActionResult> DeletePerformanceTask(int taskId, int classId, int quarter)
        {
            if (!IsTeacher()) return RedirectToAction("Login", "Account");

            var task = await _context.PerformanceTasks.FindAsync(taskId);
            if (task != null)
            {
                _context.PerformanceTasks.Remove(task);
                await _context.SaveChangesAsync();
            }

            return RedirectToAction("ManagePerformanceTasks", new { classId, quarter });
        }

        [HttpPost]
        public async Task<IActionResult> ReleasePerformanceTask(int taskId, int classId, int quarter)
        {
            if (!IsTeacher()) return RedirectToAction("Login", "Account");

            var task = await _context.PerformanceTasks.FindAsync(taskId);
            if (task != null)
            {
                task.IsPosted = true;
                task.PostedDate = DateTime.Now;
                await _context.SaveChangesAsync();
            }

            return RedirectToAction("ManagePerformanceTasks", new { classId, quarter });
        }

        // ==================== ATTENDANCE ====================
        public async Task<IActionResult> RecordAttendance(int? classId)
        {
            if (!IsTeacher()) return RedirectToAction("Login", "Account");

            var teacherId = await GetCurrentTeacherId();
            var myClasses = await _context.Classes
                .Include(c => c.Subject)
                .Include(c => c.Section)
                    .ThenInclude(s => s.GradeLevel)
                .Where(c => c.TeacherID == teacherId)
                .ToListAsync();

            ViewBag.MyClasses = myClasses;
            ViewBag.SelectedClassId = classId;

            if (classId.HasValue)
            {
                var classInfo = await _context.Classes
                    .Include(c => c.Section)
                    .FirstOrDefaultAsync(c => c.ClassID == classId);

                if (classInfo != null)
                {
                    var students = await _context.Enrollments
                        .Include(e => e.Student)
                        .Where(e => e.SectionID == classInfo.SectionID && e.Status == "Active")
                        .Select(e => e.Student)
                        .ToListAsync();

                    var today = DateTime.Today;
                    var existingAttendance = await _context.AttendanceStudents
                        .Where(a => a.Date == today && students.Select(s => s.StudentID).Contains(a.StudentID))
                        .ToDictionaryAsync(a => a.StudentID, a => a);

                    ViewBag.ClassInfo = classInfo;
                    ViewBag.Students = students;
                    ViewBag.Today = today;
                    ViewBag.ExistingAttendance = existingAttendance;
                }
            }

            return View();
        }

        [HttpPost]
        public async Task<IActionResult> SaveAttendance(int classId, List<int> studentIds, List<string> statuses, List<string> remarks)
        {
            if (!IsTeacher()) return RedirectToAction("Login", "Account");

            var today = DateTime.Today;

            for (int i = 0; i < studentIds.Count; i++)
            {
                var existing = await _context.AttendanceStudents
                    .FirstOrDefaultAsync(a => a.StudentID == studentIds[i] && a.Date == today);

                if (existing != null)
                {
                    existing.Status = statuses[i];
                    existing.Remarks = remarks?[i] ?? "";
                    _context.Update(existing);
                }
                else
                {
                    var attendance = new AttendanceStudent
                    {
                        StudentID = studentIds[i],
                        Date = today,
                        Status = statuses[i],
                        Remarks = remarks?[i] ?? ""
                    };
                    _context.Add(attendance);
                }
            }

            await _context.SaveChangesAsync();
            TempData["Success"] = "Attendance recorded!";
            return RedirectToAction("RecordAttendance", new { classId });
        }

        public async Task<IActionResult> AttendanceSummary(int? classId)
        {
            if (!IsTeacher()) return RedirectToAction("Login", "Account");

            var teacherId = await GetCurrentTeacherId();
            var myClasses = await _context.Classes
                .Include(c => c.Subject)
                .Include(c => c.Section)
                    .ThenInclude(s => s.GradeLevel)
                .Where(c => c.TeacherID == teacherId)
                .ToListAsync();

            ViewBag.MyClasses = myClasses;
            ViewBag.SelectedClassId = classId;

            if (classId.HasValue)
            {
                var classInfo = await _context.Classes
                    .Include(c => c.Section)
                    .FirstOrDefaultAsync(c => c.ClassID == classId);

                if (classInfo != null)
                {
                    var students = await _context.Enrollments
                        .Include(e => e.Student)
                        .Where(e => e.SectionID == classInfo.SectionID && e.Status == "Active")
                        .Select(e => e.Student)
                        .ToListAsync();

                    var attendanceData = new List<AttendanceSummaryViewModel>();

                    foreach (var student in students)
                    {
                        var records = await _context.AttendanceStudents
                            .Where(a => a.StudentID == student.StudentID)
                            .ToListAsync();

                        var totalDays = records.Count;
                        var present = records.Count(a => a.Status == "Present");
                        var absent = records.Count(a => a.Status == "Absent");
                        var late = records.Count(a => a.Status == "Late");
                        var excused = records.Count(a => a.Status == "Excused");

                        var percentage = totalDays > 0 ? (double)present / totalDays * 100 : 0;

                        attendanceData.Add(new AttendanceSummaryViewModel
                        {
                            StudentID = student.StudentID,
                            StudentName = $"{student.FirstName ?? ""} {student.LastName ?? ""}".Trim(),
                            TotalDays = totalDays,
                            Present = present,
                            Absent = absent,
                            Late = late,
                            Excused = excused,
                            Percentage = percentage,
                            Score = Math.Round(percentage, 2)
                        });
                    }

                    ViewBag.ClassInfo = classInfo;
                    ViewBag.AttendanceData = attendanceData;
                }
            }

            return View();
        }

        public class AttendanceSummaryViewModel
        {
            public int StudentID { get; set; }
            public string StudentName { get; set; } = string.Empty;
            public int TotalDays { get; set; }
            public int Present { get; set; }
            public int Absent { get; set; }
            public int Late { get; set; }
            public int Excused { get; set; }
            public double Percentage { get; set; }
            public double Score { get; set; }
        }

        // ==================== CALCULATE AVERAGE HELPER ====================
        private double CalculateAverage<T>(List<T> items, int studentId, ApplicationDbContext context) where T : class
        {
            if (items == null || !items.Any()) return 0;

            var scores = new List<double>();

            foreach (var item in items)
            {
                try
                {
                    int? score = null;
                    int totalItems = 0;

                    if (item is Quiz quiz)
                    {
                        var studentQuiz = context.StudentQuizzes
                            .FirstOrDefault(sq => sq.StudentID == studentId && sq.QuizID == quiz.QuizID);
                        score = studentQuiz?.Score;
                        totalItems = quiz.TotalItems;
                    }
                    else if (item is Assignment assignment)
                    {
                        var studentAssignment = context.StudentAssignments
                            .FirstOrDefault(sa => sa.StudentID == studentId && sa.AssignmentID == assignment.AssignmentID);
                        score = studentAssignment?.Score;
                        totalItems = assignment.TotalItems;
                    }
                    else if (item is Exam exam)
                    {
                        var studentExam = context.StudentExams
                            .FirstOrDefault(se => se.StudentID == studentId && se.ExamID == exam.ExamID);
                        score = studentExam?.Score;
                        totalItems = exam.TotalItems;
                    }
                    else if (item is ClassActivity activity)
                    {
                        var studentActivity = context.StudentClassActivities
                            .FirstOrDefault(sa => sa.StudentID == studentId && sa.ClassActivityID == activity.ClassActivityID);
                        score = studentActivity?.Score;
                        totalItems = activity.TotalItems;
                    }
                    else if (item is PerformanceTask task)
                    {
                        var studentTask = context.StudentPerformanceTasks
                            .FirstOrDefault(st => st.StudentID == studentId && st.PerformanceTaskID == task.PerformanceTaskID);
                        score = studentTask?.Score;
                        totalItems = task.TotalItems;
                    }

                    if (score.HasValue && score.Value > 0 && totalItems > 0 && score.Value <= totalItems)
                    {
                        double percentage = (double)score.Value / totalItems * 100;
                        scores.Add(percentage);
                    }
                }
                catch { continue; }
            }

            return scores.Any() ? scores.Average() : 0;
        }

        // ==================== CLASS GRADES ====================
        public async Task<IActionResult> ClassGrades(int classId, int quarter = 1)
        {
            if (!IsTeacher()) return RedirectToAction("Login", "Account");

            var classInfo = await _context.Classes
                .Include(c => c.Subject)
                .Include(c => c.Section)
                    .ThenInclude(s => s.GradeLevel)
                .FirstOrDefaultAsync(c => c.ClassID == classId);

            if (classInfo == null) return NotFound();

            bool isReleased = await _context.Grades
                .AnyAsync(g => g.ClassID == classId && g.Quarter == quarter && g.IsReleased == true);
            ViewBag.IsReleased = isReleased;

            var students = await _context.Enrollments
                .Include(e => e.Student)
                .Where(e => e.SectionID == classInfo.SectionID && e.Status == "Active")
                .Select(e => e.Student)
                .Where(s => s != null)
                .ToListAsync();

            var studentGrades = new List<StudentGradeViewModel>();

            var quizzes = await _context.Quizzes
                .Where(q => q.ClassID == classId && q.Quarter == quarter)
                .ToListAsync();

            var assignments = await _context.Assignments
                .Where(a => a.ClassID == classId && a.Quarter == quarter)
                .ToListAsync();

            var exams = await _context.Exams
                .Where(e => e.ClassID == classId && e.Quarter == quarter)
                .ToListAsync();

            var activities = await _context.ClassActivities
                .Where(a => a.ClassID == classId && a.Quarter == quarter)
                .ToListAsync();

            var tasks = await _context.PerformanceTasks
                .Where(p => p.ClassID == classId && p.Quarter == quarter)
                .ToListAsync();

            foreach (var student in students)
            {
                if (student == null) continue;

                string studentName = $"{student.FirstName ?? ""} {student.LastName ?? ""}".Trim();
                if (string.IsNullOrWhiteSpace(studentName))
                    studentName = $"Student ID: {student.StudentID}";

                double quizAvg = CalculateAverage(quizzes, student.StudentID, _context);
                double assignmentAvg = CalculateAverage(assignments, student.StudentID, _context);
                double examAvg = CalculateAverage(exams, student.StudentID, _context);
                double activityAvg = CalculateAverage(activities, student.StudentID, _context);
                double taskAvg = CalculateAverage(tasks, student.StudentID, _context);

                var attendanceRecords = await _context.AttendanceStudents
                    .Where(a => a.StudentID == student.StudentID)
                    .ToListAsync();
                int totalDays = attendanceRecords.Count;
                int presentDays = attendanceRecords.Count(a => a.Status == "Present");
                double attendanceScore = totalDays > 0 ? (double)presentDays / totalDays * 100 : 0;

                double quarterlyAverage = (quizAvg * 0.15) + (assignmentAvg * 0.20) + (examAvg * 0.25) +
                                           (activityAvg * 0.15) + (attendanceScore * 0.10) + (taskAvg * 0.15);
                quarterlyAverage = Math.Min(quarterlyAverage, 100);

                string status = quarterlyAverage >= 90 ? "Excellent" : (quarterlyAverage >= 75 ? "Passed" :
                               (quarterlyAverage > 0 ? "Failed" : "Pending"));

                studentGrades.Add(new StudentGradeViewModel
                {
                    StudentID = student.StudentID,
                    StudentName = studentName,
                    QuizAverage = Math.Round(quizAvg, 1),
                    AssignmentAverage = Math.Round(assignmentAvg, 1),
                    ExamAverage = Math.Round(examAvg, 1),
                    ActivityAverage = Math.Round(activityAvg, 1),
                    AttendanceScore = Math.Round(attendanceScore, 1),
                    PerformanceTaskAverage = Math.Round(taskAvg, 1),
                    QuarterlyAverage = Math.Round(quarterlyAverage, 1),
                    Status = status
                });
            }

            ViewBag.Class = new
            {
                ClassID = classInfo.ClassID,
                SubjectName = classInfo.Subject?.SubjectName ?? "Unknown Subject",
                GradeName = classInfo.Section?.GradeLevel?.GradeName ?? "Unknown Grade",
                SectionName = classInfo.Section?.SectionName ?? "Unknown Section"
            };
            ViewBag.Quarter = quarter;
            ViewBag.Students = studentGrades;

            return View();
        }

        public class StudentGradeViewModel
        {
            public int StudentID { get; set; }
            public string StudentName { get; set; } = string.Empty;
            public double QuizAverage { get; set; }
            public double AssignmentAverage { get; set; }
            public double ExamAverage { get; set; }
            public double ActivityAverage { get; set; }
            public double AttendanceScore { get; set; }
            public double PerformanceTaskAverage { get; set; }
            public double QuarterlyAverage { get; set; }
            public string Status { get; set; } = string.Empty;
        }

        // ==================== SAVE QUARTERLY GRADES ====================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveQuarterlyGrades(int classId, int quarter)
        {
            if (!IsTeacher()) return RedirectToAction("Login", "Account");

            var classInfo = await _context.Classes
                .Include(c => c.Section)
                .FirstOrDefaultAsync(c => c.ClassID == classId);

            if (classInfo == null) return NotFound();

            var students = await _context.Enrollments
                .Include(e => e.Student)
                .Where(e => e.SectionID == classInfo.SectionID && e.Status == "Active")
                .Select(e => e.Student)
                .Where(s => s != null)
                .ToListAsync();

            var quizzes = await _context.Quizzes
                .Where(q => q.ClassID == classId && q.Quarter == quarter)
                .ToListAsync();

            var assignments = await _context.Assignments
                .Where(a => a.ClassID == classId && a.Quarter == quarter)
                .ToListAsync();

            var exams = await _context.Exams
                .Where(e => e.ClassID == classId && e.Quarter == quarter)
                .ToListAsync();

            var activities = await _context.ClassActivities
                .Where(a => a.ClassID == classId && a.Quarter == quarter)
                .ToListAsync();

            var tasks = await _context.PerformanceTasks
                .Where(p => p.ClassID == classId && p.Quarter == quarter)
                .ToListAsync();

            int savedCount = 0;

            foreach (var student in students)
            {
                double quizAvg = CalculateAverage(quizzes, student.StudentID, _context);
                double assignmentAvg = CalculateAverage(assignments, student.StudentID, _context);
                double examAvg = CalculateAverage(exams, student.StudentID, _context);
                double activityAvg = CalculateAverage(activities, student.StudentID, _context);
                double taskAvg = CalculateAverage(tasks, student.StudentID, _context);

                var attendanceRecords = await _context.AttendanceStudents
                    .Where(a => a.StudentID == student.StudentID)
                    .ToListAsync();
                int totalDays = attendanceRecords.Count;
                int presentDays = attendanceRecords.Count(a => a.Status == "Present");
                double attendanceScore = totalDays > 0 ? (double)presentDays / totalDays * 100 : 0;

                double quarterlyAverage = (quizAvg * 0.15) + (assignmentAvg * 0.20) + (examAvg * 0.25) +
                                           (activityAvg * 0.15) + (attendanceScore * 0.10) + (taskAvg * 0.15);
                quarterlyAverage = Math.Min(quarterlyAverage, 100);
                quarterlyAverage = Math.Round(quarterlyAverage, 2);

                var existingGrade = await _context.Grades
                    .FirstOrDefaultAsync(g => g.StudentID == student.StudentID && g.ClassID == classId && g.Quarter == quarter);

                if (existingGrade != null)
                {
                    if (!existingGrade.IsReleased)
                    {
                        existingGrade.QuizScore = (decimal)Math.Round(quizAvg, 2);
                        existingGrade.AssignmentScore = (decimal)Math.Round(assignmentAvg, 2);
                        existingGrade.ExamScore = (decimal)Math.Round(examAvg, 2);
                        existingGrade.ActivityScore = (decimal)Math.Round(activityAvg, 2);
                        existingGrade.AttendanceScore = (decimal)Math.Round(attendanceScore, 2);
                        existingGrade.ProjectScore = (decimal)Math.Round(taskAvg, 2);
                        existingGrade.QuarterlyAverage = (decimal)quarterlyAverage;
                        existingGrade.Score = (decimal)quarterlyAverage;
                        _context.Update(existingGrade);
                        savedCount++;
                    }
                }
                else
                {
                    var newGrade = new Grade
                    {
                        StudentID = student.StudentID,
                        ClassID = classId,
                        Quarter = (byte)quarter,
                        QuizScore = (decimal)Math.Round(quizAvg, 2),
                        AssignmentScore = (decimal)Math.Round(assignmentAvg, 2),
                        ExamScore = (decimal)Math.Round(examAvg, 2),
                        ActivityScore = (decimal)Math.Round(activityAvg, 2),
                        AttendanceScore = (decimal)Math.Round(attendanceScore, 2),
                        ProjectScore = (decimal)Math.Round(taskAvg, 2),
                        QuarterlyAverage = (decimal)quarterlyAverage,
                        Score = (decimal)quarterlyAverage,
                        IsReleased = false
                    };
                    _context.Grades.Add(newGrade);
                    savedCount++;
                }
            }

            await _context.SaveChangesAsync();
            TempData["Success"] = $"Quarter {quarter} grades saved for {savedCount} student(s)!";
            return RedirectToAction("ClassGrades", new { classId, quarter });
        }

        // ==================== RELEASE QUARTERLY GRADES ====================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ReleaseQuarterlyGrade(int classId, int quarter)
        {
            if (!IsTeacher()) return RedirectToAction("Login", "Account");

            var grades = await _context.Grades
                .Where(g => g.ClassID == classId && g.Quarter == quarter)
                .ToListAsync();

            if (!grades.Any())
            {
                TempData["Error"] = "No grades found to release. Please save grades first.";
                return RedirectToAction("ClassGrades", new { classId, quarter });
            }

            int releasedCount = 0;
            foreach (var grade in grades)
            {
                if (!grade.IsReleased)
                {
                    grade.IsReleased = true;
                    grade.ReleasedDate = DateTime.Now;
                    releasedCount++;
                }
            }

            await _context.SaveChangesAsync();
            TempData["Success"] = $"{releasedCount} student(s) grades for Quarter {quarter} have been RELEASED and LOCKED!";
            return RedirectToAction("ClassGrades", new { classId, quarter });
        }

        // ==================== STUDENT FINAL GRADE ====================
        // GET: TeacherGrade/StudentFinalGrade
        public async Task<IActionResult> StudentFinalGrade(int studentId, int classId)
        {
            if (!IsTeacher()) return RedirectToAction("Login", "Account");

            var student = await _context.Students.FindAsync(studentId);
            if (student == null) return NotFound();

            var classInfo = await _context.Classes
                .Include(c => c.Subject)
                .Include(c => c.Section)
                    .ThenInclude(s => s.GradeLevel)
                .FirstOrDefaultAsync(c => c.ClassID == classId);

            // Get ALL grades for this student and class
            var allGrades = await _context.Grades
                .Where(g => g.StudentID == studentId && g.ClassID == classId)
                .ToListAsync();

            // Debug - check if grades exist
            if (!allGrades.Any())
            {
                ViewBag.DebugMessage = "No grades found in database for this student and class.";
            }

            decimal q1 = 0, q2 = 0, q3 = 0, q4 = 0;

            foreach (var grade in allGrades)
            {
                decimal avg = grade.QuarterlyAverage ?? 0;
                switch (grade.Quarter)
                {
                    case 1: q1 = avg; break;
                    case 2: q2 = avg; break;
                    case 3: q3 = avg; break;
                    case 4: q4 = avg; break;
                }
            }

            // If no grades, check if there's a grade with Quarter = 0 or null
            if (q1 == 0 && allGrades.Any())
            {
                // Try to get any grade regardless of quarter
                var anyGrade = allGrades.FirstOrDefault();
                if (anyGrade != null)
                {
                    q1 = anyGrade.QuarterlyAverage ?? 0;
                    ViewBag.WarningMessage = $"Using grade from Quarter {anyGrade.Quarter} as Q1";
                }
            }

            decimal finalGrade = (q1 + q2 + q3 + q4) / 4;
            string finalStatus = finalGrade >= 90 ? "Excellent" : (finalGrade >= 75 ? "Passed" :
                                   (finalGrade > 0 ? "Failed" : "Pending"));

            // Pass ALL grades to view for debugging
            ViewBag.AllGrades = allGrades;
            ViewBag.Student = student;
            ViewBag.Class = classInfo;
            ViewBag.Q1 = q1;
            ViewBag.Q2 = q2;
            ViewBag.Q3 = q3;
            ViewBag.Q4 = q4;
            ViewBag.FinalGrade = finalGrade;
            ViewBag.FinalStatus = finalStatus;

            return View();
        }

        // ==================== VIEW STUDENT GRADES (for Parents) ====================
        public async Task<IActionResult> StudentGrades(int studentId, int classId)
        {
            var student = await _context.Students.FindAsync(studentId);
            if (student == null) return NotFound();

            var classInfo = await _context.Classes
                .Include(c => c.Subject)
                .Include(c => c.Section)
                .FirstOrDefaultAsync(c => c.ClassID == classId);

            var quizzes = await _context.StudentQuizzes
                .Include(sq => sq.Quiz)
                .Where(sq => sq.StudentID == studentId && sq.Quiz.ClassID == classId)
                .ToListAsync();

            var assignments = await _context.StudentAssignments
                .Include(sa => sa.Assignment)
                .Where(sa => sa.StudentID == studentId && sa.Assignment.ClassID == classId)
                .ToListAsync();

            var exams = await _context.StudentExams
                .Include(se => se.Exam)
                .Where(se => se.StudentID == studentId && se.Exam.ClassID == classId)
                .ToListAsync();

            var activities = await _context.StudentClassActivities
                .Include(sa => sa.ClassActivity)
                .Where(sa => sa.StudentID == studentId && sa.ClassActivity.ClassID == classId)
                .ToListAsync();

            var tasks = await _context.StudentPerformanceTasks
                .Include(sp => sp.PerformanceTask)
                .Where(sp => sp.StudentID == studentId && sp.PerformanceTask.ClassID == classId)
                .ToListAsync();

            ViewBag.Student = student;
            ViewBag.Class = classInfo;
            ViewBag.Quizzes = quizzes;
            ViewBag.Assignments = assignments;
            ViewBag.Exams = exams;
            ViewBag.Activities = activities;
            ViewBag.PerformanceTasks = tasks;

            return View();
        }
    }
}