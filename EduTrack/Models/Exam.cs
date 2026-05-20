namespace EduTrack.Models
{
    public class Exam
    {
        public int ExamID { get; set; }
        public int ClassID { get; set; }
        public string Title { get; set; } = string.Empty;
        public int TotalItems { get; set; } = 50;
        public int Quarter { get; set; }
        public bool IsPosted { get; set; } = false;
        public DateTime? PostedDate { get; set; }

        public Class Class { get; set; } = null!;
        public ICollection<StudentExam> StudentExams { get; set; } = new List<StudentExam>();
    }
}