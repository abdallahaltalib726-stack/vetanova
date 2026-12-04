using System;

namespace Vetanova.Economy
{
    public enum CustomerOutcome
    {
        /// <summary>On the way to the counter, not served yet.</summary>
        Waiting,
        /// <summary>Bought a cup at a price well under their limit.</summary>
        BoughtHappy,
        /// <summary>Bought a cup, but the price was close to their limit.</summary>
        BoughtOkay,
        /// <summary>Wanted a juice but the price was above their limit.</summary>
        TooPricey,
        /// <summary>Wanted a juice and would have paid, but the stand had no cups left.</summary>
        SoldOut,
    }

    public enum CustomerMood
    {
        Happy,
        Okay,
        Sad,
    }

    /// <summary>One thirsty passer-by who reached the stand during a tick.</summary>
    [Serializable]
    public struct CustomerVisit
    {
        public int Id;
        public int Hour;
        /// <summary>0..1: when within the hour they arrive. The view uses it to space people out.</summary>
        public float ArrivalInHour;
        public float MaxPrice;
        public int PricePaid;
        public CustomerOutcome Outcome;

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
}
