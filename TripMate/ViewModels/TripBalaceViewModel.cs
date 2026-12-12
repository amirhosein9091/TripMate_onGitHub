
namespace TripMate.ViewModels
{
    public class TripBalanceViewModel
    {
        public string UserId { get; set; } = string.Empty;

        public string FullName { get; set; } = string.Empty;

        // مجموع هزینه‌هایی که این شخص پرداخت کرده
        public decimal TotalPaid { get; set; }

        // مجموع سهم این شخص از هزینه‌های سفر
        public decimal TotalShare { get; set; }

        // مثبت: طلبکار، منفی: بدهکار
        public decimal Balance => TotalPaid - TotalShare;
    }
}
