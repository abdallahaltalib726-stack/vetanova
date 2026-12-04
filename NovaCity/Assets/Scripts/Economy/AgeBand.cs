using System;
using System.Collections.Generic;

namespace Vetanova.Economy
{
    /// <summary>The plan's three age bands. One world, different depth.</summary>
    public enum AgeBand
    {
        /// <summary>Ages 7 to 10.</summary>
        Explorers,
        /// <summary>Ages 11 to 13.</summary>
        Builders,
        /// <summary>Ages 14 to 17.</summary>
        Founders,
    }

    [Serializable]
    public sealed class AgeBandConfig
    {
        public AgeBand Band;
        public int MinAge;
        public int MaxAge;
        public int StartingCoins;
        /// <summary>Multiplies every event's daily chance.</summary>
        public float EventChanceMultiplier = 1f;
        /// <summary>How hard bad events hit: 1 = full, 0.5 = half the effect.</summary>
        public float NegativeSeverity = 1f;
        /// <summary>Chance an interested customer also looks at each competitor.</summary>
        public float CompetitorPresence = 0.4f;
        public List<CompetitorEntry> Competitors = new List<CompetitorEntry>();
        /// <summary>Most the bank will finance at trust 50.</summary>
        public int FinancingCap;
        public bool CanHireHelper;
        public bool CanUseIjarah;
        public bool CanUseMusharakah;
        /// <summary>Interest-based bank for comparison. Founders only, and parents can turn it off.</summary>
        public bool CanSeeConventionalBank;
        public bool PaysTax;
        /// <summary>Plan screen shows the fair price as a number (Explorers only see the feeling).</summary>
        public bool ShowsFairPrice;
        /// <summary>Can run a customer survey (price test) before the day.</summary>
        public bool CanRunSurvey;
    }

    /// <summary>Choices a parent makes in the parent dashboard.</summary>
    [Serializable]
    public sealed class ParentControls
    {
        /// <summary>Show the conventional (interest) bank to a Founders child. Has no effect for younger bands.</summary>
        public bool AllowConventionalBank = true;
        /// <summary>Gentle mode: bad events half as likely and half as strong.</summary>
        public bool GentleMode;
    }

    public static class AgeBands
    {
        public static AgeBand FromAge(int age)
        {
            if (age <= 10) return AgeBand.Explorers;
            if (age <= 13) return AgeBand.Builders;
            return AgeBand.Founders;
        }
    }
}
