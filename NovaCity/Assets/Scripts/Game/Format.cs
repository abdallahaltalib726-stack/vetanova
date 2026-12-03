using System.Globalization;

namespace Vetanova.Game
{
    public static class Format
    {
        public const char Minus = '−';

        /// <summary>+46 or −24 (with a real minus sign, like the design).</summary>
        public static string Signed(int value)
        {
            if (value > 0) return "+" + value.ToString(CultureInfo.InvariantCulture);
            if (value < 0) return Minus + (-value).ToString(CultureInfo.InvariantCulture);
            return "0";
        }

        public static string Negative(int value) => value == 0 ? "0" : Minus + System.Math.Abs(value).ToString(CultureInfo.InvariantCulture);

        public static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

        /// <summary>24-hour clock, e.g. 11:30.</summary>
        public static string Clock(float hours)
        {
            int h = (int)hours;
            int m = (int)((hours - h) * 60f) / 10 * 10;
            return h.ToString("00", CultureInfo.InvariantCulture) + ":" + m.ToString("00", CultureInfo.InvariantCulture);
        }
    }
}
