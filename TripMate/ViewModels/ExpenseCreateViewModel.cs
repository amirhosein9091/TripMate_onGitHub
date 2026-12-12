
using System.ComponentModel.DataAnnotations;
using TripMate.Models;

namespace TripMate.ViewModels
{
    public class ExpenseCreateViewModel : IValidatableObject
    {
        public int TripId { get; set; }

        [Required(ErrorMessage = "عنوان هزینه الزامی است.")]
        [StringLength(150, ErrorMessage = "عنوان هزینه حداکثر ۱۵۰ کاراکتر است.")]
        public string Title { get; set; } = string.Empty;

        [Range(typeof(decimal), "0.01", "999999999999",
            ErrorMessage = "مبلغ باید بیشتر از صفر باشد.")]
        public decimal Amount { get; set; }

        [StringLength(1000, ErrorMessage = "توضیحات حداکثر ۱۰۰۰ کاراکتر است.")]
        public string? Description { get; set; }

        [DataType(DataType.Date)]
        public DateTime ExpenseDate { get; set; } = DateTime.Today;

        [Required(ErrorMessage = "پرداخت‌کننده را انتخاب کن.")]
        public string PaidByUserId { get; set; } = string.Empty;

        public ExpenseSplitMethod SplitMethod { get; set; }
            = ExpenseSplitMethod.Equal;

        public List<ExpenseParticipantInput> Participants { get; set; }
            = new();

        public IEnumerable<ValidationResult> Validate(
            ValidationContext validationContext)
        {
            if (TripId <= 0)
            {
                yield return new ValidationResult(
                    "شناسه سفر معتبر نیست.",
                    new[] { nameof(TripId) });
            }

            if (Amount > 0 && Amount != decimal.Round(Amount, 2))
            {
                yield return new ValidationResult(
                    "مبلغ هزینه حداکثر می‌تواند دو رقم اعشار داشته باشد.",
                    new[] { nameof(Amount) });
            }

            if (ExpenseDate == default)
            {
                yield return new ValidationResult(
                    "تاریخ هزینه الزامی است.",
                    new[] { nameof(ExpenseDate) });
            }

            if (string.IsNullOrWhiteSpace(Title))
            {
                yield return new ValidationResult(
                    "عنوان هزینه نمی‌تواند فقط شامل فاصله باشد.",
                    new[] { nameof(Title) });
            }

            if (string.IsNullOrWhiteSpace(PaidByUserId))
            {
                yield return new ValidationResult(
                    "پرداخت‌کننده را انتخاب کن.",
                    new[] { nameof(PaidByUserId) });
            }

            if (Participants == null)
            {
                yield return new ValidationResult(
                    "فهرست اعضای شرکت‌کننده معتبر نیست.",
                    new[] { nameof(Participants) });
            }
            else
            {
                if (Participants.Any(p =>
                    string.IsNullOrWhiteSpace(p.UserId)))
                {
                    yield return new ValidationResult(
                        "شناسه یکی از اعضا معتبر نیست.",
                        new[] { nameof(Participants) });
                }

                if (Participants
                    .GroupBy(p => p.UserId)
                    .Any(g => g.Count() > 1))
                {
                    yield return new ValidationResult(
                        "یک عضو نمی‌تواند چند بار در فهرست سهم‌ها تکرار شود.",
                        new[] { nameof(Participants) });
                }

                if (Participants.Any(p =>
                    p.ShareAmount != decimal.Round(p.ShareAmount, 2)))
                {
                    yield return new ValidationResult(
                        "سهم هر عضو حداکثر می‌تواند دو رقم اعشار داشته باشد.",
                        new[] { nameof(Participants) });
                }
            }
        }
    }

    public class ExpenseParticipantInput
    {
        public string UserId { get; set; } = string.Empty;

        public string FullName { get; set; } = string.Empty;

        public bool IsSelected { get; set; }

        [Range(typeof(decimal), "0", "999999999999",
            ErrorMessage = "سهم عضو نمی‌تواند منفی باشد.")]

        public decimal ShareAmount { get; set; }
    }
}
