using System;
using System.Collections.Generic;

namespace Vetanova.Economy
{
    /// <summary>
    /// Scripted cause-and-effect explanations for the end-of-day screen
    /// ("You sold out at 15:00 and missed 8 customers..."). The MVP plan asks for
    /// scripted, not AI, explanations. The first message is the main "Why?" tip.
    /// </summary>
    public static class DayReview
    {
        public const string SoldOut = "review.soldout";
        public const string TooPricey = "review.toopricey";
        public const string Spoiled = "review.spoiled";
        public const string Cheap = "review.cheap";
        public const string Rain = "review.rain";
        public const string Loss = "review.loss";
        public const string Great = "review.great";
        public const string Setup = "review.setup";

        public static List<ReviewMessage> Explain(EconomyConfig config, DayResult r)
        {
            var tips = new List<ReviewMessage>();

            if (r.MissedSoldOut > 0 && r.SoldOutHour >= 0)
            {
                int more = RoundUpTo(r.MissedSoldOut, Math.Max(1, config.CupStep));
                tips.Add(new ReviewMessage(SoldOut, FormatHour(r.SoldOutHour), r.MissedSoldOut, more));
            }

            bool manyTooPricey = r.Interested > 0 && r.TooPriceyCustomers >= Math.Max(3, (int)Math.Ceiling(r.Interested * 0.3));
            if (manyTooPricey)
                tips.Add(new ReviewMessage(TooPricey, r.TooPriceyCustomers, r.EndPrice));

            if (r.CupsMade > 0 && r.CupsSpoiled >= Math.Max(3, (int)Math.Ceiling(r.CupsMade * 0.25)))
                tips.Add(new ReviewMessage(Spoiled, r.CupsSpoiled));

            if (r.WeatherId == WeatherIds.AfternoonRain)
                tips.Add(new ReviewMessage(Rain));

            if (!manyTooPricey && r.Interested >= 5 && r.TooPriceyCustomers == 0 && r.EndPrice < config.FairPrice)
                tips.Add(new ReviewMessage(Cheap));

            if (r.OperatingProfit < 0)
                tips.Add(new ReviewMessage(Loss));

            if (tips.Count == 0)
                tips.Add(new ReviewMessage(Great));

            if (r.SetupCost > 0)
                tips.Add(new ReviewMessage(Setup, r.SetupCost));

            return tips;
        }

        public static string FormatHour(int hour) => hour.ToString("00") + ":00";

        private static int RoundUpTo(int value, int step) => ((value + step - 1) / step) * step;
    }

    public static class Badges
    {
        public const string FirstSale = "badge.first_sale";
        public const string First50Coins = "badge.first_50";
        public const string SoldOut = "badge.sold_out";
        public const string HappyCrowd = "badge.happy_crowd";

        /// <summary>Adds newly earned badges to the state and returns them.</summary>
        public static List<string> Award(GameState state, DayResult today)
        {
            var earned = new List<string>();
            void Give(string id)
            {
                if (state.Badges.Contains(id)) return;
                state.Badges.Add(id);
                earned.Add(id);
            }

            if (today.CupsSold > 0) Give(FirstSale);

            int lifetimeSales = 0;
            foreach (var e in state.Ledger.Entries)
                if (e.Category == LedgerCategory.Sales) lifetimeSales += e.Amount;
            if (lifetimeSales >= 50) Give(First50Coins);

            if (today.SoldOutHour >= 0) Give(SoldOut);
            if (today.Interested >= 10 && today.HappyPercent >= 90) Give(HappyCrowd);
            return earned;
        }
    }
}
