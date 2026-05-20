using System.ComponentModel.DataAnnotations;

namespace EduTrack.Models
{
    public class StudentQuiz
    {
        [Key]
        public int StudentQuizID { get; set; }
        public int StudentID { get; set; }
        public int QuizID { get; set; }
        public int? Score { get; set; }

        public Student Student { get; set; } = null!;
        public Quiz Quiz { get; set; } = null!;
    }
}