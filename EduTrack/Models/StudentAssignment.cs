using System.ComponentModel.DataAnnotations;

namespace EduTrack.Models
{
    public class StudentAssignment
    {
        [Key]
        public int StudentAssignmentID { get; set; }
        public int StudentID { get; set; }
        public int AssignmentID { get; set; }
        public int? Score { get; set; }

        public Student Student { get; set; } = null!;
        public Assignment Assignment { get; set; } = null!;
    }
}