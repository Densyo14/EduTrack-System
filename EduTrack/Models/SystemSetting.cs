using System.ComponentModel.DataAnnotations;

namespace EduTrack.Models
{
    public class SystemSetting
    {
        [Key]
        public int Id { get; set; }

        public string Key { get; set; } = string.Empty;

        public string Value { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        public DateTime? FirstDayOfSchool { get; set; }

        public DateTime? LastDayOfSchool { get; set; }
    }
}