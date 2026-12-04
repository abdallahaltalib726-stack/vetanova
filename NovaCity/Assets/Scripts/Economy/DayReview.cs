using System;
using System.Collections.Generic;

namespace Vetanova.Economy
{
    /// <summary>
    /// Scripted cause-and-effect explanations for the end-of-day screen
    /// ("You sold out at 15:00 and missed 8 customers..."). The MVP plan asks for
    /// scripted, not AI, explanations. Event lines come first, then the main "Why?" tip.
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
        public const string Competitor = "review.competitor";
        public const string TooBusy = "review.toobusy";
        public const string CarriedOver = "review.carried";
        public const string EventPrefix = "review.event.";
        public const string LevelUp = "review.levelup";
        public const string SavingsProfit = "review.bank.savings";
        public const string SavingsLoss = "review.bank.savings_loss";
        public const string InstallmentPaid = "review.bank.paid";
        public const string InstallmentMissed = "review.bank.missed";
        public const string Repossessed = "review.bank.repossessed";
        public const string PartnerProfit = "review.bank.partner_profit";
        public const string PartnerLoss = "review.bank.partner_loss";
        public const string ProfitTax = "review.tax";
        public const string ZakatDue = "review.zakat";

        public static List<ReviewMessage> Explain(EconomyConfig config, DayResult r)
        {
            var tips = new List<ReviewMessage>();
            var b = config.GetBusiness(r.BusinessId ?? BusinessIds.JuiceStand);

            // What happened in town today comes first, so the rest makes sense.
            foreach (var id in r.EventIds) tips.Add(new ReviewMessage(EventPrefix + id));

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

            // Lost customers to a competitor: name the one who took the most, and their price.
            if (r.LostToCompetitor >= Math.Max(3, (int)Math.Ceiling(r.Interested * 0.2)))
            {
                CompetitorDay top = null;
                foreach (var c in r.Competitors) if (top == null || c.CustomersTaken > top.CustomersTaken) top = c;
                if (top != null) tips.Add(new ReviewMessage(Competitor, r.LostToCompetitor, "competitor." + top.CompetitorId, top.Price, r.EndPrice));
            }

            if (r.TooBusy >= 3)
                tips.Add(new ReviewMessage(TooBusy, r.TooBusy));

            if (r.WeatherId == WeatherIds.AfternoonRain)
                tips.Add(new ReviewMessage(Rain));

            if (!manyTooPricey && r.ServedOrTurnedAway >= 5 && r.TooPriceyCustomers == 0 && r.EndPrice < b.FairPrice)
                tips.Add(new ReviewMessage(Cheap));

            if (r.OperatingProfit < 0)
                tips.Add(new ReviewMessage(Loss));

            if (tips.Count == r.EventIds.Count)
                tips.Add(new ReviewMessage(Great));

            if (r.CarriedOver > 0)
                tips.Add(new ReviewMessage(CarriedOver, r.CarriedOver));

            if (r.SetupCost > 0)
                tips.Add(new ReviewMessage(Setup, r.SetupCost));

            if (r.LevelUp > 0)
                tips.Add(new ReviewMessage(LevelUp, r.LevelUp, Progression.TitleKey(config.Progression, r.LevelUp)));

            if (r.HasWeek) ExplainWeek(r.Week, tips);
            if (r.ZakatBecameDue > 0) tips.Add(new ReviewMessage(ZakatDue, r.ZakatBecameDue));

            return tips;
        }

        private static void ExplainWeek(WeekResult w, List<ReviewMessage> tips)
        {
            if (w.SavingsProfit > 0) tips.Add(new ReviewMessage(SavingsProfit, w.SavingsProfit, w.BankReturnPercent));
            if (w.SavingsProfit < 0) tips.Add(new ReviewMessage(SavingsLoss, -w.SavingsProfit, w.BankReturnPercent));
            if (w.InstallmentsPaid > 0) tips.Add(new ReviewMessage(InstallmentPaid, w.InstallmentsPaid));
            if (w.InstallmentsMissed > 0) tips.Add(new ReviewMessage(InstallmentMissed, w.InstallmentsMissed));
            foreach (var id in w.Repossessed) tips.Add(new ReviewMessage(Repossessed, "business." + id));
            if (w.PartnerShare > 0) tips.Add(new ReviewMessage(PartnerProfit, w.PartnerShare));
            if (w.PartnerShare < 0) tips.Add(new ReviewMessage(PartnerLoss, -w.PartnerShare));
            if (w.ProfitTax > 0) tips.Add(new ReviewMessage(ProfitTax, w.ProfitTax));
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
