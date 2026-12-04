using System;

namespace Vetanova.Economy
{
    public enum CustomerOutcome
    {
        /// <summary>On the way to the counter, not served yet.</summary>
        Waiting,
        /// <summary>Bought at a price well under their limit.</summary>
        BoughtHappy,
        /// <summary>Bought, but the price was close to their limit.</summary>
        BoughtOkay,
        /// <summary>Wanted to buy but the price was above their limit.</summary>
        TooPricey,
        /// <summary>Wanted to buy and would have paid, but there was nothing left.</summary>
        SoldOut,
        /// <summary>Went to a competitor that gave them a better deal.</summary>
        WentToCompetitor,
        /// <summary>Too many customers this hour; they did not want to wait.</summary>
        TooBusy,
    }

    public enum CustomerMood
    {
        Happy,
        Okay,
        Sad,
    }

    /// <summary>One interested passer-by who reached the business during a tick.</summary>
    [Serializable]
    public struct CustomerVisit
    {
        public int Id;
        public int Hour;
        /// <summary>0..1: when within the hour they arrive. The view uses it to space people out.</summary>
        public float ArrivalInHour;
        /// <summary>The most they would pay at the player's shop today.</summary>
        public float MaxPrice;
        /// <summary>Their limit for a standard product, before quality and reputation.</summary>
        public float BaseWillingness;
        public int PersonaIndex;
        /// <summary>Bit i set: they also looked at competitor i of today's offers.</summary>
        public int CompetitorMask;
        public int PricePaid;
        public CustomerOutcome Outcome;
        /// <summary>Index in today's competitor offers when they went to a competitor, otherwise -1.</summary>
        public int CompetitorIndex;

        public bool Bought => Outcome == CustomerOutcome.BoughtHappy || Outcome == CustomerOutcome.BoughtOkay;

        public CustomerMood Mood
        {
            get
            {
                switch (Outcome)
                {
                    case CustomerOutcome.BoughtHappy: return CustomerMood.Happy;
                    case CustomerOutcome.BoughtOkay:
                    case CustomerOutcome.Waiting: return CustomerMood.Okay;
                    default: return CustomerMood.Sad;
                }
            }
        }
    }

    /// <summary>The customer formulas, shared by the day simulation and the survey tool.</summary>
    public static class Customers
    {
        public static CustomerPersona PickPersona(EconomyConfig config, float roll) => config.Personas[PickPersonaIndex(config, roll)];

        public static int PickPersonaIndex(EconomyConfig config, float roll)
        {
            float acc = 0f;
            for (int i = 0; i < config.Personas.Count; i++)
            {
                acc += config.Personas[i].Share;
                if (roll < acc) return i;
            }
            return config.Personas.Count - 1;
        }

        /// <summary>W = AverageWillingness × persona.PriceMultiplier × (1 + spread × noise) ÷ location.PriceSensitivity, noise in [-1, 1].</summary>
        public static float BaseWillingness(EconomyConfig config, BusinessConfig b, LocationConfig loc, CustomerPersona persona, float noise)
        {
            float w = b.AverageWillingness * persona.PriceMultiplier * (1f + config.WillingnessSpread * noise) / loc.PriceSensitivity;
            return Math.Max(0f, w);
        }

        /// <summary>Limit at one shop: W × (1 + QualityWeight × (quality − 0.5)) × (0.9 + 0.2 × reputation).</summary>
        public static float LimitAt(float baseWillingness, CustomerPersona persona, float quality, float reputation)
        {
            return baseWillingness * (1f + persona.QualityWeight * (quality - 0.5f)) * (0.9f + 0.2f * reputation);
        }

        /// <summary>Limit at the player's shop: loyal customers add their bonus when reputation is 0.6 or more.</summary>
        public static float LimitAtPlayer(float baseWillingness, CustomerPersona persona, float quality, float reputation)
        {
            float l = LimitAt(baseWillingness, persona, quality, reputation);
            if (reputation >= 0.6f) l *= 1f + persona.LoyaltyBonus;
            return l;
        }
    }
}
