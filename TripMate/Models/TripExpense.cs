
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TripMate.Models
{
    public class TripExpense
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "عنوان هزینه الزامی است.")]
        [StringLength(150)]
        public string Title { get; set; } = string.Empty;

        [Range(typeof(decimal), "0.01", "999999999999",
            ErrorMessage = "مبلغ هزینه باید بیشتر از صفر باشد.")]
        [Column(TypeName = "decimal(18,2)")]
        public decimal Amount { get; set; }

        [StringLength(1000)]
        public string? Description { get; set; }

        [Required]
        [DataType(DataType.Date)]
        public DateTime ExpenseDate { get; set; } = DateTime.Today;

        // سفر مربوط به هزینه
        public int TripId { get; set; }
        public Trip Trip { get; set; } = null!;

        // کاربری که هزینه را پرداخت کرده
        [Required]
        public string PaidByUserId { get; set; } = string.Empty;
        public ApplicationUser PaidByUser { get; set; } = null!;

        // روش تقسیم هزینه
        public ExpenseSplitMethod SplitMethod { get; set; }
            = ExpenseSplitMethod.Equal;

        // سهم‌های اعضا از این هزینه
        public ICollection<ExpenseShare> Shares { get; set; }
            = new List<ExpenseShare>();
    }

    public enum ExpenseSplitMethod
    {
        Equal = 0,
        Custom = 1
    }
}
