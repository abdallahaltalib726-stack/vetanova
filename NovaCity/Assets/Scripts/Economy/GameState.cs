using System;
using System.Collections.Generic;

namespace Vetanova.Economy
{
    /// <summary>
    /// Everything that is saved between sessions. Plain data, so it can be written
    /// to JSON (see the Unity SaveSystem) or later sent to a server.
    /// </summary>
    [Serializable]
    public sealed class GameState
    {
        /// <summary>The day the player is about to plan (starts at 1).</summary>
        public int Day = 1;
        public bool StandBuilt;
        public float Reputation;
        public int Seed;
        public DayPlan LastPlan = new DayPlan();
        public Ledger Ledger = new Ledger();
        public List<string> Badges = new List<string>();
        public List<DayResult> History = new List<DayResult>();
        public int TotalCupsSold;

        public int Coins => Ledger.Balance;

        public static GameState CreateNew(EconomyConfig config, int seed)
        {
            var s = new GameState
            {
                Seed = seed,
                Reputation = config.StartingReputation,
                LastPlan = new DayPlan
                {
                    LocationId = config.Locations.Count > 0 ? config.Locations[0].Id : LocationIds.Park,
                    Price = config.DefaultPrice,
                    Cups = config.DefaultCups,
                },
            };
            s.Ledger.Add(0, 0, LedgerCategory.StartingMoney, config.StartingCoins);
            return s;
        }

        /// <summary>Seed for a given day, so replaying a day gives the same customers.</summary>
        public int SeedForDay(int day) => unchecked(Seed * 7919 + day * 104729 + 17);
    }
}
