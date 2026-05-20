using EduTrack.Models;
using Microsoft.EntityFrameworkCore;

namespace EduTrack.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        // New Grading Tables - Using fully qualified names to avoid ambiguity
        public DbSet<EduTrack.Models.Quiz> Quizzes { get; set; }
        public DbSet<EduTrack.Models.StudentQuiz> StudentQuizzes { get; set; }
        public DbSet<EduTrack.Models.Assignment> Assignments { get; set; }
        public DbSet<EduTrack.Models.StudentAssignment> StudentAssignments { get; set; }
        public DbSet<EduTrack.Models.Exam> Exams { get; set; }
        public DbSet<EduTrack.Models.StudentExam> StudentExams { get; set; }
        public DbSet<EduTrack.Models.ClassActivity> ClassActivities { get; set; }
        public DbSet<EduTrack.Models.StudentClassActivity> StudentClassActivities { get; set; }
        public DbSet<EduTrack.Models.PerformanceTask> PerformanceTasks { get; set; }
        public DbSet<EduTrack.Models.StudentPerformanceTask> StudentPerformanceTasks { get; set; }

        // Existing Tables
        public DbSet<Role> Roles { get; set; }
        public DbSet<User> Users { get; set; }
        public DbSet<Student> Students { get; set; }
        public DbSet<Staff> Staff { get; set; }
        public DbSet<GradeLevel> GradeLevels { get; set; }
        public DbSet<Section> Sections { get; set; }
        public DbSet<Subject> Subjects { get; set; }
        public DbSet<Class> Classes { get; set; }
        public DbSet<Enrollment> Enrollments { get; set; }
        public DbSet<Grade> Grades { get; set; }
        public DbSet<AcademicClassification> AcademicClassifications { get; set; }
        public DbSet<AttendanceStudent> AttendanceStudents { get; set; }
        public DbSet<AttendanceStaff> AttendanceStaff { get; set; }
        public DbSet<ConductRecord> ConductRecords { get; set; }
        public DbSet<HealthRecord> HealthRecords { get; set; }
        public DbSet<Billing> Billings { get; set; }
        public DbSet<Payment> Payments { get; set; }
        public DbSet<FinancialTransaction> FinancialTransactions { get; set; }
        public DbSet<SystemLog> SystemLogs { get; set; }

        // NEW TABLES
        public DbSet<Expense> Expenses { get; set; }
        public DbSet<SystemSetting> SystemSettings { get; set; }
        public DbSet<Holiday> Holidays { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<User>().ToTable("user");
            modelBuilder.Entity<Role>().ToTable("role");
            modelBuilder.Entity<Student>().ToTable("student");
            modelBuilder.Entity<Staff>().ToTable("staff");
            modelBuilder.Entity<GradeLevel>().ToTable("gradelevel");
            modelBuilder.Entity<Section>().ToTable("section");
            modelBuilder.Entity<Subject>().ToTable("subject");
            modelBuilder.Entity<Class>().ToTable("class");
            modelBuilder.Entity<Enrollment>().ToTable("enrollment");
            modelBuilder.Entity<Grade>().ToTable("grade");
            modelBuilder.Entity<AcademicClassification>().ToTable("academicclassification");
            modelBuilder.Entity<AttendanceStudent>().ToTable("attendancestudent");
            modelBuilder.Entity<AttendanceStaff>().ToTable("attendancestaff");
            modelBuilder.Entity<ConductRecord>().ToTable("conductrecord");
            modelBuilder.Entity<HealthRecord>().ToTable("healthrecord");
            modelBuilder.Entity<Billing>().ToTable("billing");
            modelBuilder.Entity<Payment>().ToTable("payment");
            modelBuilder.Entity<FinancialTransaction>().ToTable("financialtransaction");
            modelBuilder.Entity<SystemLog>().ToTable("systemlog");

            // New table mappings
            modelBuilder.Entity<EduTrack.Models.Quiz>().ToTable("quiz");
            modelBuilder.Entity<EduTrack.Models.StudentQuiz>().ToTable("studentquiz");
            modelBuilder.Entity<EduTrack.Models.Assignment>().ToTable("assignment");
            modelBuilder.Entity<EduTrack.Models.StudentAssignment>().ToTable("studentassignment");
            modelBuilder.Entity<EduTrack.Models.Exam>().ToTable("exam");
            modelBuilder.Entity<EduTrack.Models.StudentExam>().ToTable("studentexam");
            modelBuilder.Entity<EduTrack.Models.ClassActivity>().ToTable("classactivity");
            modelBuilder.Entity<EduTrack.Models.StudentClassActivity>().ToTable("studentclassactivity");
            modelBuilder.Entity<EduTrack.Models.PerformanceTask>().ToTable("performancetask");
            modelBuilder.Entity<EduTrack.Models.StudentPerformanceTask>().ToTable("studentperformancetask");

            // Expense, SystemSetting, Holiday mappings
            modelBuilder.Entity<Expense>().ToTable("expenses");
            modelBuilder.Entity<SystemSetting>().ToTable("systemsettings");
            modelBuilder.Entity<Holiday>().ToTable("holidays");

            // Configure relationships for ConductRecord
            modelBuilder.Entity<ConductRecord>()
                .HasOne(c => c.Student)
                .WithMany(s => s.ConductRecords)
                .HasForeignKey(c => c.StudentID)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<ConductRecord>()
                .HasOne(c => c.Recorder)
                .WithMany(s => s.ConductRecordsRecorded)
                .HasForeignKey(c => c.RecordedBy)
                .OnDelete(DeleteBehavior.NoAction);

            // ADD THIS: Configure relationships for HealthRecord
            modelBuilder.Entity<HealthRecord>()
                .HasOne(h => h.Recorder)
                .WithMany(s => s.HealthRecordsRecorded)
                .HasForeignKey(h => h.RecordedBy)
                .OnDelete(DeleteBehavior.SetNull);
        }
    }
}