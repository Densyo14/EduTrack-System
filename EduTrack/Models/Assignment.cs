namespace EduTrack.Models
{
    public class Assignment
    {
        public int AssignmentID { get; set; }
        public int ClassID { get; set; }
        public string Title { get; set; } = string.Empty;
        public int TotalItems { get; set; } = 10;
        public int Quarter { get; set; }
        public bool IsPosted { get; set; } = false;
        public DateTime? PostedDate { get; set; }

        public Class Class { get; set; } = null!;
        public ICollection<StudentAssignment> StudentAssignments { get; set; } = new List<StudentAssignment>();
    }
}