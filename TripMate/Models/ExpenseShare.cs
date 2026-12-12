
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TripMate.Models
{
    public class ExpenseShare
    {
        public int Id { get; set; }

        // هزینه‌ای که این سهم به آن تعلق دارد
        public int TripExpenseId { get; set; }
        public TripExpense TripExpense { get; set; } = null!;

        // کاربری که باید این سهم را پرداخت کند
        [Required]
        public string UserId { get; set; } = string.Empty;
        public ApplicationUser User { get; set; } = null!;

        // مبلغ سهم این کاربر
        [Range(typeof(decimal), "0", "999999999999")]
        [Column(TypeName = "decimal(18,2)")]
        public decimal Amount { get; set; }
    }
}
