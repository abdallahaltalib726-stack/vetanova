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
        public int Seed;
        public AgeBand Band = AgeBand.Explorers;
        public ParentControls Parent = new ParentControls();
        public int Xp;
        public int Level = 1;
        public DayPlan LastPlan = new DayPlan();
        /// <summary>The business account. <see cref="Coins"/> is its balance.</summary>
        public Ledger Ledger = new Ledger();
        /// <summary>Personal wallet, kept apart from business money (the plan's personal vs business account).</summary>
        public int Wallet;
        public List<BusinessState> Businesses = new List<BusinessState>();
        public List<ActiveEvent> ActiveEvents = new List<ActiveEvent>();
        public BankState Bank = new BankState();
        public List<string> Badges = new List<string>();
        public List<DayResult> History = new List<DayResult>();
        public int TotalCupsSold;

        public int Coins => Ledger.Balance;

        /// <summary>The juice stand (the prototype's only business).</summary>
        public bool StandBuilt
        {
            get => GetBusiness(BusinessIds.JuiceStand).Built;
            set => GetBusiness(BusinessIds.JuiceStand).Built = value;
        }

        /// <summary>The juice stand's reputation (0..1).</summary>
        public float Reputation
        {
            get => GetBusiness(BusinessIds.JuiceStand).Reputation;
            set => GetBusiness(BusinessIds.JuiceStand).Reputation = value;
        }

        public BusinessState GetBusiness(string id)
        {
            foreach (var b in Businesses) if (b.BusinessId == id) return b;
            var created = new BusinessState { BusinessId = id, Reputation = 0.5f };
            Businesses.Add(created);
            return created;
        }

        public static GameState CreateNew(EconomyConfig config, int seed) => CreateNew(config, seed, AgeBand.Explorers, null);

        public static GameState CreateNew(EconomyConfig config, int seed, AgeBand band, ParentControls parent = null)
        {
            var juice = config.Juice;
            var s = new GameState
            {
                Seed = seed,
                Band = band,
                Parent = parent ?? new ParentControls(),
                LastPlan = new DayPlan
                {
                    BusinessId = juice.Id,
                    LocationId = juice.DefaultLocation,
                    Price = juice.DefaultPrice,
                    Cups = juice.DefaultUnits,
                },
            };
            foreach (var b in config.Businesses)
                s.Businesses.Add(new BusinessState { BusinessId = b.Id, Reputation = config.StartingReputation });
            s.Bank.Trust = config.Bank.StartingTrust;
            s.Ledger.Add(0, 0, LedgerCategory.StartingMoney, config.GetBand(band).StartingCoins);
            return s;
        }

        /// <summary>Seed for a given day, so replaying a day gives the same customers.</summary>
        public int SeedForDay(int day) => unchecked(Seed * 7919 + day * 104729 + 17);
    }

    public static class Accounts
    {
        /// <summary>Moves money from the business account to the personal wallet ("pay yourself").</summary>
        public static bool PayYourself(GameState state, int amount)
        {
            if (amount <= 0 || amount > state.Coins) return false;
            state.Ledger.Add(state.Day, 0, LedgerCategory.OwnerPay, -amount, "owner pay");
            state.Wallet += amount;
            return true;
        }
    }
}
