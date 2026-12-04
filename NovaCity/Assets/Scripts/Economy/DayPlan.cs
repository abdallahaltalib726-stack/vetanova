using System;
using System.Collections.Generic;

namespace Vetanova.Economy
{
    /// <summary>What the player chose on the "Plan your day" screen.</summary>
    [Serializable]
    public sealed class DayPlan
    {
        public string BusinessId = BusinessIds.JuiceStand;
        public string LocationId = LocationIds.Park;
        public int Price = 3;
        /// <summary>New units to make or buy this morning (cups, loaves, toys). Ignored by the car wash.</summary>
        public int Cups = 30;
        public QualityTier Quality = QualityTier.Standard;
        public bool HireHelper;

        public DayPlan Clone() => new DayPlan
        {
            BusinessId = BusinessId, LocationId = LocationId, Price = Price, Cups = Cups, Quality = Quality, HireHelper = HireHelper,
        };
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
        /// <summary>Paid at closing, shown so the player is not surprised.</summary>
        public readonly int Rent;
        public readonly int Wages;
        public readonly int UnitCost;

        public PlanCosts(int coinsNow, int setupCost, int stockCost, int profitPerCup)
            : this(coinsNow, setupCost, stockCost, profitPerCup, 0, 0, 0) { }

        public PlanCosts(int coinsNow, int setupCost, int stockCost, int profitPerCup, int rent, int wages, int unitCost)
        {
            CoinsNow = coinsNow;
            SetupCost = setupCost;
            StockCost = stockCost;
            CoinsAfterOpening = coinsNow - setupCost - stockCost;
            ProfitPerCup = profitPerCup;
            Affordable = CoinsAfterOpening >= 0;
            Rent = rent;
            Wages = wages;
            UnitCost = unitCost;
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
        /// <summary>
        /// Unit cost today = ceil(base unit cost for the quality tier × event multiplier).
        /// A supplier price hike makes 1-coin cups cost 2.
        /// </summary>
        public static int UnitCostToday(EconomyConfig config, GameState state, BusinessConfig b, QualityTier tier)
        {
            var events = EventRules.Today(config, state);
            float m = EventRules.UnitCostMultiplier(events, EventRules.Severity(config, state));
            return Money.Up(b.UnitCostFor(tier) * m);
        }

        public static PlanCosts Preview(EconomyConfig config, GameState state, DayPlan plan)
        {
            var b = config.GetBusiness(plan.BusinessId);
            var mine = state.GetBusiness(b.Id);
            var location = config.GetLocation(plan.LocationId);
            int unitCost = UnitCostToday(config, state, b, plan.Quality);
            int setup = mine.Built ? 0 : b.SetupCost;
            int stock = b.Mode == StockMode.Prepared ? plan.Cups * unitCost : 0;
            int wages = plan.HireHelper ? b.HelperWage : 0;
            return new PlanCosts(state.Coins, setup, stock, plan.Price - unitCost, location.Rent, wages, unitCost);
        }

        public static PriceFeeling FeelingFor(EconomyConfig config, int price) => FeelingFor(config.Juice, price);

        /// <summary>Price feeling around the fair price F: under F−0.5 very cheap; up to F+0.5 fair; up to F+1.5 (or +15%) a bit pricey; above, too pricey.</summary>
        public static PriceFeeling FeelingFor(BusinessConfig b, int price)
        {
            float fair = b.FairPrice;
            float band = Math.Max(0.5f, fair * 0.05f);
            float pricey = Math.Max(1.5f, fair * 0.15f);
            if (price < fair - band) return PriceFeeling.VeryCheap;
            if (price <= fair + band) return PriceFeeling.Fair;
            if (price <= fair + pricey) return PriceFeeling.BitPricey;
            return PriceFeeling.TooPricey;
        }

        public static int MaxUnits(BusinessConfig b, BusinessState mine) =>
            b.MaxUnits + (mine.HasUpgrade && b.Upgrade != null ? b.Upgrade.MaxUnitsBonus : 0);

        /// <summary>Most cups the player can afford right now (juice stand).</summary>
        public static int MaxAffordableCups(EconomyConfig config, GameState state) =>
            MaxAffordableUnits(config, state, state.LastPlan ?? new DayPlan());

        public static int MaxAffordableUnits(EconomyConfig config, GameState state, DayPlan plan)
        {
            var b = config.GetBusiness(plan.BusinessId);
            if (b.Mode == StockMode.Service) return 0;
            var mine = state.GetBusiness(b.Id);
            int setup = mine.Built ? 0 : b.SetupCost;
            int money = state.Coins - setup;
            int unit = UnitCostToday(config, state, b, plan.Quality);
            if (money <= 0 || unit <= 0) return 0;
            return Math.Min(MaxUnits(b, mine), money / unit);
        }

        public static DayPlan Clamp(EconomyConfig config, DayPlan plan) => Clamp(config, null, plan);

        public static DayPlan Clamp(EconomyConfig config, GameState state, DayPlan plan)
        {
            var p = plan.Clone();
            var b = config.GetBusiness(p.BusinessId);
            int maxUnits = state != null ? MaxUnits(b, state.GetBusiness(b.Id)) : b.MaxUnits;
            p.Price = Math.Max(config.MinPrice, Math.Min(b.MaxPrice, p.Price));
            p.Cups = b.Mode == StockMode.Service ? 0 : Math.Max(0, Math.Min(maxUnits, p.Cups));
            if (state != null && p.HireHelper && !Progression.CanHireHelper(config, state)) p.HireHelper = false;
            return p;
        }

        /// <summary>
        /// Builders and Founders can survey 50 customers before opening: the share
        /// (0..100) that would buy at each price, at standard quality and no competitors.
        /// Uses a fixed seed so the same question always gets the same answer.
        /// </summary>
        public static List<int> Survey(EconomyConfig config, string businessId, string locationId, IList<int> prices, int people = 50)
        {
            var b = config.GetBusiness(businessId);
            var loc = config.GetLocation(locationId);
            var rng = new SeededRandom(0x5A11 + businessId.Length * 131 + locationId.Length);
            var limits = new List<float>();
            for (int i = 0; i < people; i++)
            {
                var persona = Customers.PickPersona(config, rng.NextFloat());
                limits.Add(Customers.BaseWillingness(config, b, loc, persona, rng.NextCentered()));
            }
            var shares = new List<int>();
            foreach (int price in prices)
            {
                int yes = 0;
                foreach (float l in limits) if (l >= price) yes++;
                shares.Add(Money.Round(100.0 * yes / people));
            }
            return shares;
        }
    }
}
