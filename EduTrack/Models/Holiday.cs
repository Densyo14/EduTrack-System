using System.ComponentModel.DataAnnotations;

namespace EduTrack.Models
{
    public class Holiday
    {
        [Key]
        public int Id { get; set; }

        public DateTime Date { get; set; }

        public string Name { get; set; } = string.Empty;

        public bool IsNoClass { get; set; } = true;
    }
}