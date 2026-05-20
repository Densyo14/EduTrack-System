namespace EduTrack.Models
{
    public class Grade
    {
        public int GradeID { get; set; }
        public int StudentID { get; set; }
        public int ClassID { get; set; }
        public byte Quarter { get; set; } = 1;
        
        public decimal? QuizScore { get; set; }
        public decimal? AssignmentScore { get; set; }
        public decimal? ExamScore { get; set; }
        public decimal? ActivityScore { get; set; }
        public decimal? AttendanceScore { get; set; }
        public decimal? ProjectScore { get; set; }
        
        public decimal? QuarterlyAverage { get; set; }
        public decimal? FinalGrade { get; set; }
        public decimal? Score { get; set; }
        
        public bool IsReleased { get; set; } = false;  // NEW: Final grade release control
        public DateTime? ReleasedDate { get; set; }    // NEW: When final grade was released
        
        public Student Student { get; set; } = null!;
        public Class Class { get; set; } = null!;
    }
}