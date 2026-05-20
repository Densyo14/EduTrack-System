using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EduTrack.Models
{
    public class Enrollment
    {
        [Key]
        public int EnrollmentID { get; set; }

        public int StudentID { get; set; }

        public int? SectionID { get; set; }  // Nullable - assigned after enrollment

        public int GradeLevelID { get; set; }

        public string SchoolYear { get; set; } = string.Empty;

        public DateTime EnrollmentDate { get; set; }

        public string EnrollmentType { get; set; } = string.Empty;

        public string Status { get; set; } = "Pending";

        public string PaymentStatus { get; set; } = "Unpaid";

        public decimal? DownpaymentAmount { get; set; }

        public decimal? TotalTuition { get; set; }

        public decimal? Balance { get; set; }

        public int? ClassificationID { get; set; }

        // Navigation properties
        [ForeignKey("StudentID")]
        public Student? Student { get; set; }

        [ForeignKey("SectionID")]
        public Section? Section { get; set; }

        [ForeignKey("GradeLevelID")]
        public GradeLevel? GradeLevel { get; set; }

        [ForeignKey("ClassificationID")]
        public AcademicClassification? Classification { get; set; }
    }
}