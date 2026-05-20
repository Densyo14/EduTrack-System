namespace EduTrack.Models
{
    public class Quiz
    {
        public int QuizID { get; set; }
        public int ClassID { get; set; }
        public string Title { get; set; } = string.Empty;
        public int TotalItems { get; set; } = 10;
        public int Quarter { get; set; }
        public bool IsPosted { get; set; } = false;  // NEW: Controls parent visibility
        public DateTime? PostedDate { get; set; }   // NEW: When grades were released

        public Class Class { get; set; } = null!;
        public ICollection<StudentQuiz> StudentQuizzes { get; set; } = new List<StudentQuiz>();
    }
}