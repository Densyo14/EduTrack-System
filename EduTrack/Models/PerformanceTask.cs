namespace EduTrack.Models
{
    public class PerformanceTask
    {
        public int PerformanceTaskID { get; set; }
        public int ClassID { get; set; }
        public string Title { get; set; } = string.Empty;
        public int TotalItems { get; set; } = 100;
        public int Quarter { get; set; }
        public bool IsPosted { get; set; } = false;
        public DateTime? PostedDate { get; set; }

        public Class Class { get; set; } = null!;
        public ICollection<StudentPerformanceTask> StudentPerformanceTasks { get; set; } = new List<StudentPerformanceTask>();
    }
}