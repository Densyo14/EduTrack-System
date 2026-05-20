using System.ComponentModel.DataAnnotations;

namespace EduTrack.Models
{
    public class StudentExam
    {
        [Key]
        public int StudentExamID { get; set; }
        public int StudentID { get; set; }
        public int ExamID { get; set; }
        public int? Score { get; set; }

        public Student Student { get; set; } = null!;
        public Exam Exam { get; set; } = null!;
    }
}