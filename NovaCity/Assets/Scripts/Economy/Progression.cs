using System;
using System.Collections.Generic;

namespace Vetanova.Economy
{
    /// <summary>XP, levels and what each level unlocks.</summary>
    [Serializable]
    public sealed class ProgressionConfig
    {
        public int XpPerDayOpened = 10;
        /// <summary>XP per happy customer (okay customers give half, rounded down overall).</summary>
        public int XpPerHappyCustomer = 1;
        /// <summary>One XP per this many coins of operating profit (losses give nothing).</summary>
        public int CoinsPerXp = 2;
        /// <summary>XP needed to reach level N is LevelXp[N-1]. Level 1 starts at 0.</summary>
        public int[] LevelXp = { 0, 60, 180, 400, 750, 1250, 2000, 3000 };
        public string[] LevelTitleKeys =
        {
            "level.street_stall", "level.young_seller", "level.shopkeeper", "level.market_star",
            "level.business_owner", "level.manager", "level.entrepreneur", "level.city_tycoon",
        };

        // Bank and tools unlocks (businesses unlock through BusinessConfig.UnlockLevel).
        public int SavingsLevel = 2;
        public int MurabahaLevel = 3;
        public int ZakatLevel = 3;
        public int IjarahLevel = 4;
        public int HelperLevel = 4;
        public int MusharakahLevel = 5;
    }

    public static class Progression
    {
        public static int XpForDay(ProgressionConfig p, DayResult r)
        {
            int xp = p.XpPerDayOpened;
            xp += r.HappyCustomers * p.XpPerHappyCustomer + (r.OkayCustomers * p.XpPerHappyCustomer) / 2;
            if (r.OperatingProfit > 0) xp += r.OperatingProfit / Math.Max(1, p.CoinsPerXp);
            return xp;
        }

        public static int LevelFor(ProgressionConfig p, int xp)
        {
            int level = 1;
            for (int i = 1; i < p.LevelXp.Length; i++)
                if (xp >= p.LevelXp[i]) level = i + 1;
            return level;
        }

        public static string TitleKey(ProgressionConfig p, int level) => p.LevelTitleKeys[Math.Max(0, Math.Min(p.LevelTitleKeys.Length - 1, level - 1))];

        public static bool IsBusinessUnlocked(EconomyConfig c, GameState s, string businessId) => s.Level >= c.GetBusiness(businessId).UnlockLevel;

        public static bool CanUseSavings(EconomyConfig c, GameState s) => s.Level >= c.Progression.SavingsLevel;
        public static bool CanUseMurabaha(EconomyConfig c, GameState s) => s.Level >= c.Progression.MurabahaLevel;
        public static bool CanUseZakat(EconomyConfig c, GameState s) => s.Level >= c.Progression.ZakatLevel;
        public static bool CanUseIjarah(EconomyConfig c, GameState s) => s.Level >= c.Progression.IjarahLevel && c.GetBand(s.Band).CanUseIjarah;
        public static bool CanHireHelper(EconomyConfig c, GameState s) => s.Level >= c.Progression.HelperLevel && c.GetBand(s.Band).CanHireHelper;
        public static bool CanUseMusharakah(EconomyConfig c, GameState s) => s.Level >= c.Progression.MusharakahLevel && c.GetBand(s.Band).CanUseMusharakah;
        /// <summary>Conventional bank: Founders only, from the murabaha level, and only if the parent allows it.</summary>
        public static bool CanSeeConventionalBank(EconomyConfig c, GameState s) =>
            c.GetBand(s.Band).CanSeeConventionalBank && s.Parent.AllowConventionalBank && s.Level >= c.Progression.MurabahaLevel;

        /// <summary>Adds the day's XP; returns the new level if the player levelled up, otherwise 0.</summary>
        public static int AddXp(EconomyConfig c, GameState s, DayResult r)
        {
            int before = s.Level;
            r.XpEarned = XpForDay(c.Progression, r);
            s.Xp += r.XpEarned;
            int after = s.Level = LevelFor(c.Progression, s.Xp);
            return after > before ? after : 0;
        }
    }
}
