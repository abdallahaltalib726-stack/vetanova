using System.Linq;
using NUnit.Framework;
using Vetanova.Economy;

namespace Vetanova.Tests
{
    /// <summary>Checks the numbers in the "Economy simulator rules" spec.</summary>
    public class EconomyRulesTests
    {
        private static EconomyConfig Config() => EconomyConfig.CreateDefault();

        private static GameState State(EconomyConfig c, AgeBand band = AgeBand.Explorers, int level = 1, int day = 1, int seed = 1, int extraCoins = 0)
        {
            var s = GameState.CreateNew(c, seed, band);
            s.Level = level;
            s.Day = day;
            if (extraCoins != 0) s.Ledger.Add(0, 0, LedgerCategory.StartingMoney, extraCoins);
            return s;
        }

        /// <summary>Marks an event as running today (or blocks random events with an unknown id).</summary>
        private static void Force(GameState s, string eventId) =>
            s.ActiveEvents.Add(new ActiveEvent { EventId = eventId, StartDay = s.Day, EndDay = s.Day });

        private static DayPlan Plan(string business, int price, int units, string location = null, bool helper = false, QualityTier q = QualityTier.Standard) =>
            new DayPlan { BusinessId = business, LocationId = location ?? Config().GetBusiness(business).DefaultLocation, Price = price, Cups = units, HireHelper = helper, Quality = q };

        // ---------- Money and age bands ----------

        [Test]
        public void Money_RoundingRules()
        {
            Assert.AreEqual(3, Money.Round(2.5));
            Assert.AreEqual(2, Money.Round(2.49));
            Assert.AreEqual(3, Money.Up(2.01));
            Assert.AreEqual(2, Money.Up(2.0));
            Assert.AreEqual(2, Money.Down(2.99));
        }

        [TestCase(7, AgeBand.Explorers)]
        [TestCase(10, AgeBand.Explorers)]
        [TestCase(11, AgeBand.Builders)]
        [TestCase(13, AgeBand.Builders)]
        [TestCase(14, AgeBand.Founders)]
        [TestCase(17, AgeBand.Founders)]
        public void AgeBand_FromAge(int age, AgeBand band) => Assert.AreEqual(band, AgeBands.FromAge(age));

        [TestCase(AgeBand.Explorers, 120)]
        [TestCase(AgeBand.Builders, 150)]
        [TestCase(AgeBand.Founders, 200)]
        public void StartingCoins_ByBand(AgeBand band, int coins) => Assert.AreEqual(coins, GameState.CreateNew(Config(), 1, band).Coins);

        [Test]
        public void Personas_SharesAddUp_AndAverageMultiplierIsOne()
        {
            var c = Config();
            Assert.AreEqual(1f, c.Personas.Sum(p => p.Share), 1e-4);
            Assert.AreEqual(1f, c.Personas.Sum(p => p.Share * p.PriceMultiplier), 1e-4);
        }

        [Test]
        public void FourMvpBusinesses_WithSpecNumbers()
        {
            var c = Config();
            Assert.AreEqual(4, c.Businesses.Count);
            Assert.AreEqual(new[] { 50, 120, 250, 180 }, c.Businesses.Select(b => b.SetupCost).ToArray());
            Assert.AreEqual(new[] { 1, 2, 5, 2 }, c.Businesses.Select(b => b.UnitCost).ToArray());
            Assert.AreEqual(new[] { 1, 2, 3, 4 }, c.Businesses.Select(b => b.UnlockLevel).ToArray());
            foreach (var l in c.Locations) Assert.AreEqual(c.HoursPerDay, l.HourlyTraffic.Length, l.Id);
        }

        [TestCase(BusinessIds.Bakery, 4, PriceFeeling.VeryCheap)]
        [TestCase(BusinessIds.Bakery, 5, PriceFeeling.Fair)]
        [TestCase(BusinessIds.Bakery, 6, PriceFeeling.BitPricey)]
        [TestCase(BusinessIds.Bakery, 7, PriceFeeling.TooPricey)]
        [TestCase(BusinessIds.ToyShop, 11, PriceFeeling.VeryCheap)]
        [TestCase(BusinessIds.ToyShop, 13, PriceFeeling.BitPricey)]
        [TestCase(BusinessIds.ToyShop, 14, PriceFeeling.TooPricey)]
        public void PriceFeeling_PerBusiness(string business, int price, PriceFeeling feeling) =>
            Assert.AreEqual(feeling, PlanRules.FeelingFor(Config().GetBusiness(business), price));

        // ---------- Plan and costs ----------

        [Test]
        public void LockedBusiness_Throws_UnlockedOpens()
        {
            var c = Config();
            Assert.Throws<System.InvalidOperationException>(() => new DaySimulation(c, State(c), Plan(BusinessIds.Bakery, 5, 20)));
            var r = new DaySimulation(c, State(c, level: 2, extraCoins: 100), Plan(BusinessIds.Bakery, 5, 20)).RunToEnd();
            Assert.AreEqual(120, r.SetupCost);
            Assert.AreEqual(40, r.StockCost);
            Assert.AreEqual(6, r.Rent); // market rent
        }

        [Test]
        public void Explorers_CannotHireHelper()
        {
            var c = Config();
            Assert.IsFalse(PlanRules.Clamp(c, State(c, level: 8), Plan(BusinessIds.JuiceStand, 3, 30, helper: true)).HireHelper);
            Assert.IsTrue(PlanRules.Clamp(c, State(c, AgeBand.Builders, level: 4), Plan(BusinessIds.JuiceStand, 3, 30, helper: true)).HireHelper);
        }

        [Test]
        public void PremiumQuality_CostsMore_AndSellsMoreAtTheSamePrice()
        {
            var c = Config();
            Assert.AreEqual(2, PlanRules.Preview(c, State(c), Plan(BusinessIds.JuiceStand, 3, 1, q: QualityTier.Premium)).UnitCost);
            int standard = 0, premium = 0;
            for (int seed = 1; seed <= 40; seed++)
            {
                standard += new DaySimulation(c, State(c, seed: seed), Plan(BusinessIds.JuiceStand, 4, 60)).RunToEnd().CupsSold;
                premium += new DaySimulation(c, State(c, seed: seed), Plan(BusinessIds.JuiceStand, 4, 30, q: QualityTier.Premium)).RunToEnd().CupsSold;
            }
            Assert.Greater(premium, standard);
        }

        [Test]
        public void Survey_FewerBuyersAtHigherPrices()
        {
            var shares = PlanRules.Survey(Config(), BusinessIds.Bakery, LocationIds.Market, new[] { 3, 5, 7, 9 });
            for (int i = 1; i < shares.Count; i++) Assert.LessOrEqual(shares[i], shares[i - 1]);
            Assert.Greater(shares[0], 70);
            Assert.Less(shares[3], 30);
        }

        // ---------- Stock ----------

        [Test]
        public void Toys_AreKept_WithStorageFee_AndNotCountedAsLoss()
        {
            var c = Config();
            var s = State(c, level: 3, extraCoins: 500);
            Force(s, "none");
            var r = new DaySimulation(c, s, Plan(BusinessIds.ToyShop, 12, 40)).RunToEnd();
            Assert.Greater(r.CarriedOver, 0);
            Assert.AreEqual(0, r.CupsSpoiled);
            Assert.AreEqual((r.CarriedOver + 9) / 10, r.StorageCost);
            Assert.AreEqual(r.CarriedOver * 5, r.CarriedOverValue);
            Assert.AreEqual(r.CupsSold * 5, r.CostOfGoodsSold);
            Assert.AreEqual(r.CarriedOver, s.GetBusiness(BusinessIds.ToyShop).StockOnHand);

            var r2 = new DaySimulation(c, s, Plan(BusinessIds.ToyShop, 12, 0)).RunToEnd();
            Assert.AreEqual(r.CarriedOver, r2.CarriedIn);
            Assert.AreEqual(r2.CarriedIn, r2.CupsSold + r2.CarriedOver);
        }

        [Test]
        public void Bakery_KeepsHalfTheLeftovers()
        {
            var c = Config();
            var s = State(c, level: 2, extraCoins: 500);
            var r = new DaySimulation(c, s, Plan(BusinessIds.Bakery, 9, 60)).RunToEnd();
            int left = r.CupsMade - r.CupsSold;
            Assert.AreEqual(left / 2, r.CarriedOver);
            Assert.AreEqual(left - left / 2, r.CupsSpoiled);
        }

        [Test]
        public void CarWash_PaysPerWash_AndIsLimitedByCapacity()
        {
            var c = Config();
            for (int seed = 1; seed <= 20; seed++)
            {
                var s = State(c, AgeBand.Builders, level: 4, seed: seed, extraCoins: 500);
                var r = new DaySimulation(c, s, Plan(BusinessIds.CarWash, 1, 0, LocationIds.Market)).RunToEnd();
                Assert.AreEqual(0, r.CupsMade);
                Assert.AreEqual(r.CupsSold * 2, r.StockCost);
                Assert.LessOrEqual(r.CupsSold, 3 * c.HoursPerDay);

                var withHelper = new DaySimulation(c, State(c, AgeBand.Builders, level: 4, seed: seed, extraCoins: 500),
                    Plan(BusinessIds.CarWash, 1, 0, LocationIds.Market, helper: true));
                Assert.AreEqual(5, withHelper.CapacityPerHour);
                Assert.AreEqual(10, withHelper.RunToEnd().Wages);
            }
        }

        [Test]
        public void CarWash_RainHurts_DayAfterRainHelps()
        {
            var c = Config();
            var s = State(c, level: 4, extraCoins: 500, day: 2);
            s.History.Add(new DayResult { Day = 1, WeatherId = WeatherIds.AfternoonRain });
            Force(s, "none");
            var sim = new DaySimulation(c, s, Plan(BusinessIds.CarWash, 10, 0));
            float baseNeed = c.GetLocation(LocationIds.Residential).NeedFor(BusinessIds.CarWash);
            Assert.AreEqual(baseNeed * 1.6f, sim.NeedAt(9), 1e-4);
            if (sim.Weather.HasRain) Assert.AreEqual(baseNeed * 1.6f * 0.2f, sim.NeedAt(15), 1e-4);
        }

        // ---------- Competition ----------

        [TestCase(BusinessIds.JuiceStand, 2, 5)]
        [TestCase(BusinessIds.Bakery, 4, 8)]
        [TestCase(BusinessIds.ToyShop, 10, 18)]
        [TestCase(BusinessIds.CarWash, 8, 15)]
        public void CompetitorPrices(string business, int cheap, int premium)
        {
            var c = Config();
            var b = c.GetBusiness(business);
            var mine = new BusinessState { BusinessId = business };
            Assert.AreEqual(cheap, CompetitorRules.PriceFor(c.GetCompetitor(CompetitorIds.Cheap), b, mine));
            Assert.AreEqual(premium, CompetitorRules.PriceFor(c.GetCompetitor(CompetitorIds.Premium), b, mine));
        }

        [Test]
        public void CheapCompetitor_MatchesLowerPrice_ButNotBelowCostPlusOne()
        {
            var c = Config();
            var b = c.GetBusiness(BusinessIds.Bakery);
            var cheap = c.GetCompetitor(CompetitorIds.Cheap);
            Assert.AreEqual(3, CompetitorRules.PriceFor(cheap, b, new BusinessState { DaysOpen = 2, LastPrice = 3 }));
            Assert.AreEqual(3, CompetitorRules.PriceFor(cheap, b, new BusinessState { DaysOpen = 2, LastPrice = 1 }));
        }

        [Test]
        public void Competitors_ArriveByBandAndDay()
        {
            var c = Config();
            var juice = c.Juice;
            Assert.AreEqual(0, CompetitorRules.OffersFor(c, State(c, day: 3), juice).Count);
            Assert.AreEqual(1, CompetitorRules.OffersFor(c, State(c, day: 4), juice).Count);
            Assert.AreEqual(2, CompetitorRules.OffersFor(c, State(c, AgeBand.Builders, day: 6), juice).Count);
            var founders = State(c, AgeBand.Founders, day: 6);
            Assert.AreEqual(2, CompetitorRules.OffersFor(c, founders, juice).Count); // no copycat before you have opened
            founders.GetBusiness(BusinessIds.JuiceStand).DaysOpen = 3;
            founders.GetBusiness(BusinessIds.JuiceStand).LastPrice = 4;
            var offers = CompetitorRules.OffersFor(c, founders, juice);
            Assert.AreEqual(3, offers.Count);
            Assert.AreEqual(4, offers.First(o => o.Id == CompetitorIds.Copycat).Price);
        }

        [Test]
        public void Competitors_TakeCustomers_UnlessYouAreCheaper()
        {
            var c = Config();
            int lostFair = 0, lostCheap = 0;
            for (int seed = 1; seed <= 30; seed++)
            {
                var a = State(c, AgeBand.Builders, day: 8, seed: seed); Force(a, "none");
                a.StandBuilt = true;
                var ra = new DaySimulation(c, a, Plan(BusinessIds.JuiceStand, 3, 60)).RunToEnd();
                lostFair += ra.LostToCompetitor;
                Assert.AreEqual(ra.LostToCompetitor, ra.Competitors.Sum(x => x.CustomersTaken));

                var b = State(c, AgeBand.Builders, day: 8, seed: seed); Force(b, "none");
                b.StandBuilt = true;
                lostCheap += new DaySimulation(c, b, Plan(BusinessIds.JuiceStand, 1, 60)).RunToEnd().LostToCompetitor;
            }
            Assert.Greater(lostFair, 30);
            Assert.Less(lostCheap, lostFair / 4);
        }

        // ---------- Events ----------

        [Test]
        public void NoEvents_InTheFirstThreeDays()
        {
            var c = Config();
            for (int seed = 1; seed <= 200; seed++)
                for (int day = 1; day <= 3; day++)
                    Assert.IsEmpty(EventRules.Today(c, State(c, AgeBand.Founders, day: day, seed: seed)));
        }

        [Test]
        public void EventChance_ScalesWithBand_AndGentleMode()
        {
            var c = Config();
            int Count(AgeBand band, bool gentle)
            {
                int n = 0;
                for (int seed = 1; seed <= 4000; seed++)
                {
                    var s = State(c, band, day: 10, seed: seed);
                    s.Parent.GentleMode = gentle;
                    if (EventRules.Roll(c, s) != null) n++;
                }
                return n;
            }
            // Base chances add up to 36% a day.
            Assert.AreEqual(0.36f, c.Events.Sum(e => e.Chance), 1e-4);
            Assert.AreEqual(0.18, Count(AgeBand.Explorers, false) / 4000.0, 0.03);
            Assert.AreEqual(0.36, Count(AgeBand.Builders, false) / 4000.0, 0.03);
            Assert.AreEqual(0.45, Count(AgeBand.Founders, false) / 4000.0, 0.03);
            Assert.Less(Count(AgeBand.Builders, true), Count(AgeBand.Builders, false));
        }

        [Test]
        public void SupplierHike_RaisesUnitCost_SoftenedForExplorers()
        {
            var c = Config();
            var builders = State(c, AgeBand.Builders, level: 2, day: 5); Force(builders, EventIds.SupplierHike);
            var explorers = State(c, AgeBand.Explorers, level: 2, day: 5); Force(explorers, EventIds.SupplierHike);
            Assert.AreEqual(3, PlanRules.UnitCostToday(c, builders, c.GetBusiness(BusinessIds.Bakery), QualityTier.Standard));  // 2 × 1.5
            Assert.AreEqual(3, PlanRules.UnitCostToday(c, explorers, c.GetBusiness(BusinessIds.Bakery), QualityTier.Standard)); // ceil(2 × 1.25)
            Assert.AreEqual(2, PlanRules.UnitCostToday(c, explorers, c.Juice, QualityTier.Standard));                            // ceil(1 × 1.25)
        }

        [Test]
        public void MultiDayEvent_KeepsRunning()
        {
            var c = Config();
            var s = State(c, AgeBand.Builders, day: 5);
            s.ActiveEvents.Add(new ActiveEvent { EventId = EventIds.Heatwave, StartDay = 5, EndDay = 6 });
            s.StandBuilt = true;
            var r = new DaySimulation(c, s, Plan(BusinessIds.JuiceStand, 3, 30)).RunToEnd();
            Assert.Contains(EventIds.Heatwave, r.EventIds);
            Assert.AreEqual(DayReview.EventPrefix + EventIds.Heatwave, r.Review[0].Key);
            Assert.AreEqual(EventIds.Heatwave, EventRules.Today(c, s).Single().Id); // day 6
        }

        [Test]
        public void Breakdown_RepairBill_ScaledByBand_PaidByBankWhenLeased()
        {
            var c = Config();
            DayResult Run(AgeBand band, bool leased)
            {
                var s = State(c, band, day: 5); Force(s, EventIds.Breakdown);
                s.StandBuilt = true;
                var mine = s.GetBusiness(BusinessIds.JuiceStand);
                mine.HasUpgrade = mine.UpgradeLeased = leased;
                return new DaySimulation(c, s, Plan(BusinessIds.JuiceStand, 3, 30)).RunToEnd();
            }
            Assert.AreEqual(8, Run(AgeBand.Builders, false).Repairs);  // round(50 × 15%)
            Assert.AreEqual(4, Run(AgeBand.Explorers, false).Repairs); // round(50 × 15% × 0.5)
            var leased = Run(AgeBand.Builders, true);
            Assert.AreEqual(0, leased.Repairs);
            Assert.AreEqual(8, leased.RepairsPaidByBank);
        }

        [Test]
        public void PowerCut_ClosesBakery_NotJuice()
        {
            var c = Config();
            var s = State(c, level: 2, day: 5, extraCoins: 300); Force(s, EventIds.PowerCut);
            var sim = new DaySimulation(c, s, Plan(BusinessIds.Bakery, 5, 40));
            Assert.IsTrue(sim.IsClosedAt(12));
            Assert.IsTrue(sim.IsClosedAt(14));
            Assert.IsFalse(sim.IsClosedAt(15));
            sim.RunToEnd();
            Assert.IsFalse(sim.Visits.Any(v => v.Hour >= 12 && v.Hour < 15));

            var j = State(c, day: 5); Force(j, EventIds.PowerCut);
            Assert.IsFalse(new DaySimulation(c, j, Plan(BusinessIds.JuiceStand, 3, 30)).IsClosedAt(12));
        }

        [Test]
        public void Inspection_RewardsGoodReputation_FinesBadOne()
        {
            var c = Config();
            var good = State(c, AgeBand.Builders, day: 5); Force(good, EventIds.Inspection);
            good.StandBuilt = true; good.Reputation = 0.8f;
            Assert.AreEqual(0, new DaySimulation(c, good, Plan(BusinessIds.JuiceStand, 3, 30)).RunToEnd().Fines);
            var bad = State(c, AgeBand.Builders, day: 5); Force(bad, EventIds.Inspection);
            bad.StandBuilt = true; bad.Reputation = 0.3f;
            Assert.AreEqual(5, new DaySimulation(c, bad, Plan(BusinessIds.JuiceStand, 3, 30)).RunToEnd().Fines);
        }

        // ---------- Progression and tax ----------

        [Test]
        public void Xp_AndLevels()
        {
            var p = Config().Progression;
            var r = new DayResult { HappyCustomers = 20, OkayCustomers = 5, Sales = 40 };
            Assert.AreEqual(10 + 20 + 2 + 20, Progression.XpForDay(p, r)); // opened + happy + okay/2 + profit/2
            Assert.AreEqual(1, Progression.LevelFor(p, 59));
            Assert.AreEqual(2, Progression.LevelFor(p, 60));
            Assert.AreEqual(5, Progression.LevelFor(p, 750));
            Assert.AreEqual(8, Progression.LevelFor(p, 99999));
        }

        [Test]
        public void FirstDays_LevelUpAndUnlockBakery()
        {
            var c = Config();
            var s = State(c, seed: 4);
            for (int i = 0; i < 4; i++) new DaySimulation(c, s, Plan(BusinessIds.JuiceStand, 3, 30)).RunToEnd();
            Assert.GreaterOrEqual(s.Level, 2);
            Assert.IsTrue(Progression.IsBusinessUnlocked(c, s, BusinessIds.Bakery));
        }

        [Test]
        public void Founders_PaySalesTax()
        {
            var c = Config();
            var s = State(c, AgeBand.Founders);
            var r = new DaySimulation(c, s, Plan(BusinessIds.JuiceStand, 3, 30)).RunToEnd();
            Assert.AreEqual(Money.Round(r.Sales * 0.05), r.SalesTax);
            Assert.AreEqual(0, new DaySimulation(c, State(c), Plan(BusinessIds.JuiceStand, 3, 30)).RunToEnd().SalesTax);
        }

        [Test]
        public void PayYourself_MovesMoneyToWallet()
        {
            var c = Config();
            var s = State(c);
            Assert.IsTrue(Accounts.PayYourself(s, 20));
            Assert.AreEqual(100, s.Coins);
            Assert.AreEqual(20, s.Wallet);
            Assert.IsFalse(Accounts.PayYourself(s, 500));
        }

        [Test]
        public void LongRun_LedgerMatchesResults()
        {
            // 21 days of Founders play with every rule on: the business account always equals
            // the starting money plus every day's cash change plus weekly settlements.
            var c = Config();
            var s = State(c, AgeBand.Founders, seed: 99);
            int expected = s.Coins;
            for (int d = 0; d < 21; d++)
            {
                var b = s.Level >= 2 ? BusinessIds.Bakery : BusinessIds.JuiceStand;
                var plan = Plan(b, b == BusinessIds.Bakery ? 5 : 3, b == BusinessIds.Bakery ? 30 : 25);
                if (!PlanRules.Preview(c, s, plan).Affordable) plan = Plan(BusinessIds.JuiceStand, 3, 10);
                var r = new DaySimulation(c, s, plan).RunToEnd();
                expected += r.CashChange;
                if (r.HasWeek) expected -= r.Week.InstallmentsPaid + r.Week.CharityPaid + r.Week.PartnerShare + r.Week.ProfitTax;
                Assert.AreEqual(expected, s.Coins, "day " + r.Day);
            }
        }
    }
}
