using System.Linq;
using NUnit.Framework;
using Vetanova.Economy;

namespace Vetanova.Tests
{
    public class EconomyTests
    {
        private static EconomyConfig Config() => EconomyConfig.CreateDefault();

        private static DayPlan Plan(string location = LocationIds.Park, int price = 3, int cups = 30) =>
            new DayPlan { LocationId = location, Price = price, Cups = cups };

        [Test]
        public void NewGame_StartsWithStartingCoins()
        {
            var config = Config();
            var state = GameState.CreateNew(config, 42);
            Assert.AreEqual(config.StartingCoins, state.Coins);
            Assert.AreEqual(1, state.Day);
            Assert.IsFalse(state.StandBuilt);
        }

        [Test]
        public void PlanPreview_MatchesDesignExample()
        {
            // Figma "Plan your stand": 120 coins, setup -50, 30 cups x 1 = -30, 40 left.
            var config = Config();
            var state = GameState.CreateNew(config, 1);
            var costs = PlanRules.Preview(config, state, Plan());
            Assert.AreEqual(120, costs.CoinsNow);
            Assert.AreEqual(50, costs.SetupCost);
            Assert.AreEqual(30, costs.StockCost);
            Assert.AreEqual(40, costs.CoinsAfterOpening);
            Assert.AreEqual(2, costs.ProfitPerCup);
            Assert.IsTrue(costs.Affordable);
        }

        [Test]
        public void SetupIsPaidOnlyOnce()
        {
            var config = Config();
            var state = GameState.CreateNew(config, 7);
            new DaySimulation(config, state, Plan()).RunToEnd();
            Assert.IsTrue(state.StandBuilt);
            var day2 = PlanRules.Preview(config, state, Plan());
            Assert.AreEqual(0, day2.SetupCost);
        }

        [Test]
        public void UnaffordablePlan_Throws()
        {
            var config = Config();
            var state = GameState.CreateNew(config, 7);
            Assert.Throws<System.InvalidOperationException>(() => new DaySimulation(config, state, Plan(cups: 80 * 2)));
            // 160 is clamped to MaxCups (80): 50 + 80 = 130 > 120
        }

        [Test]
        public void SameSeed_SameDay()
        {
            var config = Config();
            var a = new DaySimulation(config, GameState.CreateNew(config, 123), Plan()).RunToEnd();
            var b = new DaySimulation(config, GameState.CreateNew(config, 123), Plan()).RunToEnd();
            Assert.AreEqual(a.CupsSold, b.CupsSold);
            Assert.AreEqual(a.Passersby, b.Passersby);
            Assert.AreEqual(a.WeatherId, b.WeatherId);
            Assert.AreEqual(a.HappyPercent, b.HappyPercent);
        }

        [Test]
        public void LedgerBalance_MatchesResult()
        {
            var config = Config();
            var state = GameState.CreateNew(config, 5);
            var r = new DaySimulation(config, state, Plan()).RunToEnd();
            Assert.AreEqual(config.StartingCoins + r.CashChange, state.Coins);
            Assert.AreEqual(r.CupsSold * r.EndPrice, r.Sales); // price not changed during the day
            Assert.AreEqual(r.CupsMade, r.CupsSold + r.CupsSpoiled);
            Assert.AreEqual(r.Interested, r.HappyCustomers + r.OkayCustomers + r.TooPriceyCustomers + r.MissedSoldOut + r.TooBusy + r.LostToCompetitor);
        }

        [Test]
        public void ZeroCups_EveryThirstyBuyerIsMissed()
        {
            var config = Config();
            var state = GameState.CreateNew(config, 9);
            var r = new DaySimulation(config, state, Plan(price: 1, cups: 0)).RunToEnd();
            Assert.AreEqual(0, r.CupsSold);
            Assert.AreEqual(r.Interested, r.MissedSoldOut + r.TooPriceyCustomers + r.LostToCompetitor);
        }

        [Test]
        public void HigherPrice_SellsFewerCups_OnAverage()
        {
            var config = Config();
            int cheap = 0, pricey = 0;
            for (int seed = 1; seed <= 40; seed++)
            {
                cheap += new DaySimulation(config, GameState.CreateNew(config, seed), Plan(price: 2, cups: 60)).RunToEnd().CupsSold;
                pricey += new DaySimulation(config, GameState.CreateNew(config, seed), Plan(price: 6, cups: 60)).RunToEnd().CupsSold;
            }
            Assert.Greater(cheap, pricey * 2);
        }

        [Test]
        public void DefaultPlan_IsProfitableOnAverage()
        {
            // The design's starter plan (price 3, 30 cups) should usually make money from day 2 on.
            var config = Config();
            int total = 0;
            for (int seed = 1; seed <= 40; seed++)
            {
                var state = GameState.CreateNew(config, seed);
                new DaySimulation(config, state, Plan()).RunToEnd();
                total += new DaySimulation(config, state, Plan()).RunToEnd().OperatingProfit;
            }
            Assert.Greater(total / 40, 20);
        }

        [Test]
        public void Restock_AddsCupsAndCosts()
        {
            var config = Config();
            var state = GameState.CreateNew(config, 3);
            var sim = new DaySimulation(config, state, Plan(cups: 10));
            int before = state.Coins;
            Assert.IsTrue(sim.Restock());
            Assert.AreEqual(20, sim.CupsLeft);
            Assert.AreEqual(before - config.RestockCups * config.CostPerCup, state.Coins);
            var r = sim.RunToEnd();
            Assert.AreEqual(1, r.Restocks);
            Assert.AreEqual(20, r.CupsMade);
        }

        [Test]
        public void Promote_OncePerDay()
        {
            var config = Config();
            var state = GameState.CreateNew(config, 3);
            var sim = new DaySimulation(config, state, Plan());
            Assert.IsTrue(sim.Promote());
            Assert.IsFalse(sim.Promote());
            Assert.AreEqual(config.PromoteCost, sim.RunToEnd().MarketingCost);
        }

        [Test]
        public void SoldOut_ProducesSoldOutTip()
        {
            var config = Config();
            var state = GameState.CreateNew(config, 11);
            var r = new DaySimulation(config, state, Plan(price: 2, cups: 5)).RunToEnd();
            Assert.GreaterOrEqual(r.SoldOutHour, config.OpeningHour);
            Assert.AreEqual(DayReview.SoldOut, r.Review[0].Key);
            Assert.AreEqual(0, r.CupsSpoiled);
        }

        [Test]
        public void TooExpensive_ProducesPriceTip()
        {
            var config = Config();
            var state = GameState.CreateNew(config, 11);
            var r = new DaySimulation(config, state, Plan(price: 9, cups: 20)).RunToEnd();
            Assert.IsTrue(r.Review.Any(m => m.Key == DayReview.TooPricey));
        }

        [Test]
        public void FirstDay_ExplainsSetupAndAdvancesDay()
        {
            var config = Config();
            var state = GameState.CreateNew(config, 11);
            var r = new DaySimulation(config, state, Plan()).RunToEnd();
            Assert.IsTrue(r.Review.Any(m => m.Key == DayReview.Setup));
            Assert.AreEqual(2, state.Day);
            Assert.AreEqual(1, state.History.Count);
        }

        [Test]
        public void Badges_AreAwardedOnce()
        {
            var config = Config();
            var state = GameState.CreateNew(config, 2);
            var r1 = new DaySimulation(config, state, Plan()).RunToEnd();
            Assert.Contains(Badges.FirstSale, r1.NewBadges);
            var r2 = new DaySimulation(config, state, Plan()).RunToEnd();
            Assert.IsFalse(r2.NewBadges.Contains(Badges.FirstSale));
        }

        [Test]
        public void PriceFeeling_Thresholds()
        {
            var config = Config();
            Assert.AreEqual(PriceFeeling.VeryCheap, PlanRules.FeelingFor(config, 2));
            Assert.AreEqual(PriceFeeling.Fair, PlanRules.FeelingFor(config, 3));
            Assert.AreEqual(PriceFeeling.BitPricey, PlanRules.FeelingFor(config, 4));
            Assert.AreEqual(PriceFeeling.TooPricey, PlanRules.FeelingFor(config, 6));
        }

        [Test]
        public void Serve_UsesPriceAtTheMomentOfServing()
        {
            var config = Config();
            var state = GameState.CreateNew(config, 21);
            var sim = new DaySimulation(config, state, Plan(price: 1, cups: 60));
            System.Collections.Generic.List<CustomerVisit> arrivals;
            do { arrivals = sim.GenerateArrivals(); } while (arrivals.Count == 0 && sim.IsOpen);
            Assert.IsNotEmpty(arrivals);
            sim.SetPrice(config.MaxPrice); // raise the price while they walk over
            var served = sim.Serve(arrivals[0]);
            Assert.AreEqual(CustomerOutcome.TooPricey, served.Outcome);
            // Serving the same customer again changes nothing.
            int interested = sim.Result.Interested;
            sim.Serve(arrivals[0]);
            Assert.AreEqual(interested, sim.Result.Interested);
        }

        [Test]
        public void Finish_ServesCustomersStillWalking()
        {
            var config = Config();
            var state = GameState.CreateNew(config, 22);
            var sim = new DaySimulation(config, state, Plan());
            int generated = 0;
            while (sim.IsOpen) generated += sim.GenerateArrivals().Count;
            var r = sim.Finish();
            Assert.AreEqual(generated, r.Interested);
            Assert.IsFalse(sim.HasWaitingCustomers);
        }

        [Test]
        public void Forecast_MatchesSimulatedWeather()
        {
            var config = Config();
            for (int seed = 1; seed < 20; seed++)
            {
                var state = GameState.CreateNew(config, seed);
                var forecast = DaySimulation.ForecastFor(config, state);
                var sim = new DaySimulation(config, state, Plan());
                Assert.AreEqual(forecast.Id, sim.Weather.Id);
            }
        }
    }
}
