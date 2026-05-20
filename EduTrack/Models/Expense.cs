using System.ComponentModel.DataAnnotations;

namespace EduTrack.Models
{
    public class Expense
    {
        [Key]
        public int ExpenseID { get; set; }

        public DateTime Date { get; set; }

        [Required]
        public string Category { get; set; } = string.Empty;

        [Required]
        public string Description { get; set; } = string.Empty;

        [Required]
        [Range(0.01, 10000000)]
        public decimal Amount { get; set; }

        public string? ReceiptNumber { get; set; }

        public string? PaidTo { get; set; }
    }
}