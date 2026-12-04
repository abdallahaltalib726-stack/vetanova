using System;

namespace Vetanova.Economy
{
    /// <summary>What the player chose on the "Plan your stand" screen.</summary>
    [Serializable]
    public sealed class DayPlan
    {
        public string LocationId = LocationIds.Park;
        public int Price = 3;
        public int Cups = 30;

        public DayPlan Clone() => new DayPlan { LocationId = LocationId, Price = Price, Cups = Cups };
    }

    /// <summary>The money box at the bottom of the Plan screen.</summary>
    public readonly struct PlanCosts
    {
        public readonly int CoinsNow;
        public readonly int SetupCost;
        public readonly int StockCost;
        public readonly int CoinsAfterOpening;
        public readonly int ProfitPerCup;
        public readonly bool Affordable;

        public PlanCosts(int coinsNow, int setupCost, int stockCost, int profitPerCup)
        {
            CoinsNow = coinsNow;
            SetupCost = setupCost;
            StockCost = stockCost;
            CoinsAfterOpening = coinsNow - setupCost - stockCost;
            ProfitPerCup = profitPerCup;
            Affordable = CoinsAfterOpening >= 0;
        }
    }

    public enum PriceFeeling
    {
        VeryCheap,   // everyone buys, little profit per cup
        Fair,        // most people buy
        BitPricey,   // some walk away
        TooPricey,   // most walk away
    }

    public static class PlanRules
    {
        public static PlanCosts Preview(EconomyConfig config, GameState state, DayPlan plan)
        {
            int setup = state.StandBuilt ? 0 : config.StandSetupCost;
            int stock = plan.Cups * config.CostPerCup;
            return new PlanCosts(state.Coins, setup, stock, plan.Price - config.CostPerCup);
        }

        public static PriceFeeling FeelingFor(EconomyConfig config, int price)
        {
            float fair = config.FairPrice;
            if (price < fair - 0.5f) return PriceFeeling.VeryCheap;
            if (price <= fair + 0.5f) return PriceFeeling.Fair;
            if (price <= fair + 1.5f) return PriceFeeling.BitPricey;
            return PriceFeeling.TooPricey;
        }

        /// <summary>Most cups the player can afford right now.</summary>
        public static int MaxAffordableCups(EconomyConfig config, GameState state)
        {
            int setup = state.StandBuilt ? 0 : config.StandSetupCost;
            int money = state.Coins - setup;
            if (money <= 0 || config.CostPerCup <= 0) return 0;
            return Math.Min(config.MaxCups, money / config.CostPerCup);
        }

        public static DayPlan Clamp(EconomyConfig config, DayPlan plan)
        {
            var p = plan.Clone();
            p.Price = Math.Max(config.MinPrice, Math.Min(config.MaxPrice, p.Price));
            p.Cups = Math.Max(config.MinCups, Math.Min(config.MaxCups, p.Cups));
            return p;
        }
    }
}
