using System.ComponentModel.DataAnnotations;

namespace EduTrack.Models
{
    public class StudentClassActivity
    {
        [Key]
        public int StudentClassActivityID { get; set; }
        public int StudentID { get; set; }
        public int ClassActivityID { get; set; }
        public int? Score { get; set; }

        public Student Student { get; set; } = null!;
        public ClassActivity ClassActivity { get; set; } = null!;
    }
}