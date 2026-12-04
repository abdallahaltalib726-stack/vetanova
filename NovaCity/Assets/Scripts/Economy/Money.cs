using System;

namespace Vetanova.Economy
{
    /// <summary>
    /// Nova coins are whole numbers. Every formula that makes a fraction rounds with
    /// these helpers, so the same rule is used everywhere:
    ///  * <see cref="Round"/>: to the nearest coin, halves away from zero (2.5 → 3).
    ///  * <see cref="Up"/>: up to the next coin. Used for amounts owed (instalments, zakat),
    ///    so a debt is never under-paid.
    ///  * <see cref="Down"/>: down. Used for profit paid out by the bank.
    /// </summary>
    public static class Money
    {
        public static int Round(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);
        public static int Up(double value) => (int)Math.Ceiling(value - 1e-9);
        public static int Down(double value) => (int)Math.Floor(value + 1e-9);
    }
}
