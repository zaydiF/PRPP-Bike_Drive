using System.Globalization;
using System.Text.RegularExpressions;

namespace Comfort
{
    internal static class PriceInput
    {
        public static bool TryRead(string text, out long cents)
        {
            cents = 0;
            text = text.Trim();
            decimal price;
            if (!Regex.IsMatch(text, @"\A[0-9]+([,.][0-9]{1,2})?\z") ||
                !decimal.TryParse(text.Replace(',', '.'), NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture, out price) ||
                price > long.MaxValue / 100m)
                return false;

            cents = (long)(price * 100m);
            return true;
        }
    }
}
