using System.ComponentModel.DataAnnotations;

namespace EduTrack.Models
{
    public class StudentPerformanceTask
    {
        [Key]
        public int StudentPerformanceTaskID { get; set; }
        public int StudentID { get; set; }
        public int PerformanceTaskID { get; set; }
        public int? Score { get; set; }
        public string Remarks { get; set; } = string.Empty;

        public Student Student { get; set; } = null!;
        public PerformanceTask PerformanceTask { get; set; } = null!;
    }
}