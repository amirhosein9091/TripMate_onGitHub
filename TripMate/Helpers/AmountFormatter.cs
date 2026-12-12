
using System.Globalization;

namespace TripMate.Helpers
{
    public static class AmountFormatter
    {
        public static string Format(decimal amount)
        {
            return amount.ToString("#,##0.##", CultureInfo.InvariantCulture);
        }

        public static string Format(decimal? amount)
        {
            return amount.HasValue
                ? Format(amount.Value)
                : "—";
        }
    }
}
