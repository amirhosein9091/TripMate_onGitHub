
namespace TripMate.ViewModels
{
    public class SettlementViewModel
    {
        public string PayerUserId { get; set; } = string.Empty;
        public string PayerName { get; set; } = string.Empty;

        public string ReceiverUserId { get; set; } = string.Empty;
        public string ReceiverName { get; set; } = string.Empty;

        public decimal Amount { get; set; }
    }
}
