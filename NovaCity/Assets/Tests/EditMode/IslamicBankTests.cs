using System.Collections.Generic;
using NUnit.Framework;
using Vetanova.Economy;

namespace Vetanova.Tests
{
    /// <summary>Mudarabah, murabaha, ijarah, musharakah, qard hasan, zakat and the conventional comparison.</summary>
    public class IslamicBankTests
    {
        private static EconomyConfig Config() => EconomyConfig.CreateDefault();

        private static GameState State(EconomyConfig c, AgeBand band = AgeBand.Explorers, int level = 8, int coins = 0, int day = 1)
        {
            var s = GameState.CreateNew(c, 1, band);
            s.Level = level;
            s.Day = day;
            int diff = coins - s.Coins;
            if (coins > 0 && diff != 0) s.Ledger.Add(0, 0, LedgerCategory.StartingMoney, diff);
            return s;
        }

        private static WeekResult Week(EconomyConfig c, GameState s, int day = 7) =>
            IslamicBank.EndOfWeek(c, s, day, new List<DayResult>());

        private static void Spend(GameState s, int amount) => s.Ledger.Add(s.Day, 0, LedgerCategory.Stock, -amount);

        // ---------- Mudarabah ----------

        [TestCase(200, 0.04f, 4)]    // floor(200 × 4% × 60%) = floor(4.8)
        [TestCase(500, 0.10f, 30)]
        [TestCase(200, -0.02f, -4)]  // the depositor carries the loss
        [TestCase(0, 0.08f, 0)]
        public void MudarabahProfit_SharesRealResults(int balance, float bankReturn, int expected) =>
            Assert.AreEqual(expected, IslamicBank.MudarabahProfit(Config(), balance, bankReturn));

        [Test]
        public void BankReturn_IsTheSameForEveryone_AndStaysInRange()
        {
            var c = Config();
            for (int week = 1; week < 300; week++)
            {
                float r = IslamicBank.BankReturn(c, week);
                Assert.That(r, Is.InRange(-0.02f, 0.10f));
                Assert.AreEqual(r, IslamicBank.BankReturn(c, week));
            }
        }

        [Test]
        public void Savings_NeedLevel2_AndMinimumFirstDeposit()
        {
            var c = Config();
            Assert.IsFalse(IslamicBank.Deposit(c, State(c, level: 1), 50));
            var s = State(c, level: 2);
            Assert.IsFalse(IslamicBank.Deposit(c, s, 10));
            Assert.IsTrue(IslamicBank.Deposit(c, s, 50));
            Assert.AreEqual(70, s.Coins);
            Assert.IsTrue(IslamicBank.Deposit(c, s, 5)); // top-ups can be small
        }

        [Test]
        public void Savings_EarnFromTheWeekAfterDepositing()
        {
            var c = Config();
            var s = State(c, coins: 1000);
            IslamicBank.Deposit(c, s, 500);
            var w1 = Week(c, s, 7);
            Assert.AreEqual(0, w1.SavingsProfit);
            var w2 = Week(c, s, 14);
            Assert.AreEqual(IslamicBank.MudarabahProfit(c, 500, IslamicBank.BankReturn(c, 2)), w2.SavingsProfit);
            Assert.AreEqual(500 + w2.SavingsProfit, s.Bank.Savings);
        }

        [Test]
        public void Savings_WithdrawingLowersThisWeeksProfitBase()
        {
            var c = Config();
            var s = State(c, coins: 1000);
            IslamicBank.Deposit(c, s, 500);
            Week(c, s, 7);
            IslamicBank.Withdraw(s, 400);
            Assert.AreEqual(100, s.Bank.SavingsMinThisWeek);
        }

        // ---------- Murabaha ----------

        [TestCase(80, 4, 87, 22, 21)]    // 80 + ceil(80 × 2% × 4 = 6.4)
        [TestCase(200, 8, 232, 29, 29)]  // 200 + 200 × 2% × 8
        [TestCase(150, 4, 162, 41, 39)]
        public void MurabahaQuote(int cost, int weeks, int total, int weekly, int last)
        {
            var q = IslamicBank.MurabahaQuote(Config(), cost, weeks);
            Assert.AreEqual(total, q.TotalPrice);
            Assert.AreEqual(weekly, q.WeeklyPayment);
            Assert.AreEqual(last, q.LastPayment);
            Assert.AreEqual(total, weekly * (weeks - 1) + last);
        }

        [Test]
        public void Murabaha_NeedsLevel3_AndRespectsTheFinancingLimit()
        {
            var c = Config();
            Assert.IsNull(IslamicBank.BuyWithMurabaha(c, State(c, level: 2), BusinessIds.JuiceStand, FinanceTarget.Upgrade, 4));
            var s = State(c, level: 3);
            Assert.AreEqual(150, IslamicBank.FinancingLimit(c, s)); // Explorers cap at trust 50
            Assert.IsNull(IslamicBank.BuyWithMurabaha(c, s, BusinessIds.Bakery, FinanceTarget.Upgrade, 4)); // oven 200 > 150
            Assert.IsNull(IslamicBank.BuyWithMurabaha(c, s, BusinessIds.JuiceStand, FinanceTarget.Upgrade, 6)); // only 4 or 8 weeks
            var k = IslamicBank.BuyWithMurabaha(c, s, BusinessIds.JuiceStand, FinanceTarget.Upgrade, 4);
            Assert.IsNotNull(k);
            Assert.IsTrue(s.GetBusiness(BusinessIds.JuiceStand).HasUpgrade);
            Assert.AreEqual(120, s.Coins); // nothing paid at signing
        }

        [Test]
        public void Murabaha_PaysWeekly_AndLatePaymentNeverRaisesThePrice()
        {
            var c = Config();
            var s = State(c, level: 3, coins: 120);
            var k = IslamicBank.BuyWithMurabaha(c, s, BusinessIds.JuiceStand, FinanceTarget.Upgrade, 4);

            var w1 = Week(c, s, 7);
            Assert.AreEqual(22, w1.InstallmentsPaid);
            Assert.AreEqual(98, s.Coins);
            Assert.AreEqual(52, s.Bank.Trust);

            Spend(s, 98); // broke
            var w2 = Week(c, s, 14);
            Assert.AreEqual(1, w2.InstallmentsMissed);
            Assert.AreEqual(22, k.Overdue);
            Assert.AreEqual(42, s.Bank.Trust);
            Assert.AreEqual(87, k.TotalPrice);
            Assert.IsFalse(IslamicBank.CanFinance(c, s, 10)); // no new financing while overdue

            s.Ledger.Add(15, 0, LedgerCategory.Sales, 100);
            var w3 = Week(c, s, 21);
            Assert.AreEqual(44, w3.InstallmentsPaid);  // this week + last week, no extra profit
            Assert.AreEqual(2, w3.CharityPaid);        // fixed late fee, goes to charity
            Assert.AreEqual(87, k.TotalPrice);
            Assert.AreEqual(21, k.Remaining);

            var w4 = Week(c, s, 28);
            Assert.AreEqual(21, w4.InstallmentsPaid);
            Assert.IsFalse(k.Active);
            Assert.AreEqual(87 + 2, k.AmountPaid + w3.CharityPaid);
        }

        [Test]
        public void Murabaha_CanFundASetup()
        {
            var c = Config();
            var s = State(c, AgeBand.Builders, level: 3);
            var k = IslamicBank.BuyWithMurabaha(c, s, BusinessIds.Bakery, FinanceTarget.Setup, 8);
            Assert.IsNotNull(k);
            Assert.AreEqual(120 + Money.Up(120 * 0.16), k.TotalPrice);
            Assert.IsTrue(s.GetBusiness(BusinessIds.Bakery).Built);
            var costs = PlanRules.Preview(c, s, new DayPlan { BusinessId = BusinessIds.Bakery, LocationId = LocationIds.Market, Price = 5, Cups = 20 });
            Assert.AreEqual(0, costs.SetupCost);
        }

        [Test]
        public void Trust_RaisesTheLimit()
        {
            var c = Config();
            var s = State(c, AgeBand.Builders);
            Assert.AreEqual(400, IslamicBank.FinancingLimit(c, s));
            s.Bank.Trust = 100;
            Assert.AreEqual(600, IslamicBank.FinancingLimit(c, s));
            s.Bank.Trust = 0;
            Assert.AreEqual(200, IslamicBank.FinancingLimit(c, s));
        }

        // ---------- Ijarah ----------

        [Test]
        public void IjarahQuotes()
        {
            var c = Config();
            var plain = IslamicBank.IjarahQuote(c, 200, 4, false);
            Assert.AreEqual(10, plain.WeeklyPayment);   // ceil(200 × 5%)
            Assert.AreEqual(40, plain.TotalPrice);
            var own = IslamicBank.IjarahQuote(c, 200, 8, true);
            Assert.AreEqual(224, own.TotalPrice);       // 200 + ceil(200 × 1.5% × 8)
            Assert.AreEqual(28, own.WeeklyPayment);
        }

        [Test]
        public void Ijarah_OnlyForBuildersAndUp()
        {
            var c = Config();
            Assert.IsNull(IslamicBank.Lease(c, State(c, AgeBand.Explorers), BusinessIds.Bakery, 4, false));
            Assert.IsNull(IslamicBank.Lease(c, State(c, AgeBand.Builders, level: 3), BusinessIds.Bakery, 4, false));
            Assert.IsNotNull(IslamicBank.Lease(c, State(c, AgeBand.Builders, level: 4), BusinessIds.Bakery, 4, false));
        }

        [Test]
        public void Ijarah_PlainLease_EndsAndEquipmentGoesBack()
        {
            var c = Config();
            var s = State(c, AgeBand.Builders, coins: 500);
            var k = IslamicBank.Lease(c, s, BusinessIds.Bakery, 4, false);
            var mine = s.GetBusiness(BusinessIds.Bakery);
            Assert.IsTrue(mine.HasUpgrade && mine.UpgradeLeased);
            for (int w = 1; w <= 4; w++) Week(c, s, 7 * w);
            Assert.IsFalse(k.Active);
            Assert.IsFalse(mine.HasUpgrade);
            Assert.AreEqual(460, s.Coins);
        }

        [Test]
        public void Ijarah_ToOwn_TransfersOwnership()
        {
            var c = Config();
            var s = State(c, AgeBand.Builders, coins: 500);
            var k = IslamicBank.Lease(c, s, BusinessIds.Bakery, 8, true);
            for (int w = 1; w <= 8; w++) Week(c, s, 7 * w);
            var mine = s.GetBusiness(BusinessIds.Bakery);
            Assert.IsFalse(k.Active);
            Assert.IsTrue(mine.HasUpgrade);
            Assert.IsFalse(mine.UpgradeLeased);
            Assert.AreEqual(500 - 224, s.Coins);
        }

        [Test]
        public void Ijarah_TwoMissedRents_BankTakesEquipmentBack()
        {
            var c = Config();
            var s = State(c, AgeBand.Builders, coins: 150);
            IslamicBank.Lease(c, s, BusinessIds.Bakery, 4, false);
            Spend(s, 150);
            Week(c, s, 7);
            var w2 = Week(c, s, 14);
            Assert.Contains(BusinessIds.Bakery, w2.Repossessed);
            Assert.IsFalse(s.GetBusiness(BusinessIds.Bakery).HasUpgrade);
            Assert.AreEqual(30, s.Bank.Trust);
        }

        [Test]
        public void Ijarah_PlainLease_CanBeReturnedAfterHalfTheTerm()
        {
            var c = Config();
            var s = State(c, AgeBand.Builders, coins: 500);
            var k = IslamicBank.Lease(c, s, BusinessIds.Bakery, 4, false);
            Week(c, s, 7);
            Assert.IsFalse(IslamicBank.ReturnLease(s, k));
            Week(c, s, 14);
            Assert.IsTrue(IslamicBank.ReturnLease(s, k));
            Assert.IsFalse(s.GetBusiness(BusinessIds.Bakery).HasUpgrade);
        }

        // ---------- Musharakah ----------

        [Test]
        public void Musharakah_SharesProfitByRatio_AndLossByCapital()
        {
            var c = Config();
            var s = State(c, AgeBand.Builders, level: 5, coins: 150);
            Assert.IsNull(IslamicBank.StartMusharakah(c, s, BusinessIds.ToyShop, 200)); // bank may bring at most 70% (175)
            var k = IslamicBank.StartMusharakah(c, s, BusinessIds.ToyShop, 150);
            Assert.IsNotNull(k);
            Assert.AreEqual(100, k.PlayerCapital);
            Assert.AreEqual(0.48f, k.BankProfitRatio, 1e-4); // 0.8 × 150 / 250
            Assert.AreEqual(300, s.Coins);                    // the bank's 150 is paid in

            Assert.AreEqual(48, IslamicBank.MusharakahSettlement(k, 100));
            Assert.AreEqual(-60, IslamicBank.MusharakahSettlement(k, -100)); // bank carries 60% of a loss

            Assert.IsTrue(IslamicBank.BuyBankShare(s, k, 75));
            Assert.AreEqual(24, IslamicBank.MusharakahSettlement(k, 100));
            Assert.AreEqual(-30, IslamicBank.MusharakahSettlement(k, -100));
            Assert.IsTrue(IslamicBank.BuyBankShare(s, k, 999));
            Assert.IsFalse(k.Active);
        }

        [Test]
        public void Musharakah_NotForExplorers()
        {
            var c = Config();
            Assert.IsNull(IslamicBank.StartMusharakah(c, State(c, AgeBand.Explorers, coins: 500), BusinessIds.ToyShop, 100));
        }

        [Test]
        public void Musharakah_WeeklySettlementUsesThatBusinessesWeek()
        {
            var c = Config();
            var s = State(c, AgeBand.Builders, level: 5, coins: 150);
            IslamicBank.StartMusharakah(c, s, BusinessIds.ToyShop, 150);
            var history = new List<DayResult>
            {
                new DayResult { Day = 6, BusinessId = BusinessIds.ToyShop, Sales = 80 },
                new DayResult { Day = 7, BusinessId = BusinessIds.ToyShop, Sales = 20 },
                new DayResult { Day = 7, BusinessId = BusinessIds.JuiceStand, Sales = 500 },
            };
            var w = IslamicBank.EndOfWeek(c, s, 7, history);
            Assert.AreEqual(48, w.PartnerShare);
        }

        // ---------- Qard hasan ----------

        [Test]
        public void QardHasan_RepayExactlyWhatYouBorrowed()
        {
            var c = Config();
            var s = State(c);
            Assert.IsNull(IslamicBank.BorrowFromFamily(c, s, 60));
            var k = IslamicBank.BorrowFromFamily(c, s, 40);
            Assert.AreEqual(160, s.Coins);
            Assert.IsNull(IslamicBank.BorrowFromFamily(c, s, 20)); // 40 + 20 > 50
            Assert.IsTrue(IslamicBank.RepayFamily(s, k, 100));    // capped at what is owed
            Assert.AreEqual(120, s.Coins);
            Assert.IsFalse(k.Active);
        }

        // ---------- Zakat ----------

        [TestCase(499, 0)]
        [TestCase(500, 13)]  // ceil(12.5)
        [TestCase(1000, 25)]
        [TestCase(1234, 31)] // ceil(30.85)
        public void ZakatOn(int wealth, int zakat) => Assert.AreEqual(zakat, IslamicBank.ZakatOn(Config(), wealth));

        [Test]
        public void ZakatableWealth_CountsCashSavingsStock_MinusDebtsDue()
        {
            var c = Config();
            var s = State(c, coins: 600);
            IslamicBank.Deposit(c, s, 100);
            s.Wallet = 30;
            s.GetBusiness(BusinessIds.ToyShop).StockValue = 50;
            s.GetBusiness(BusinessIds.JuiceStand).HasUpgrade = true; // equipment is not counted
            Assert.AreEqual(500 + 100 + 30 + 50, IslamicBank.ZakatableWealth(c, s));
            IslamicBank.BorrowFromFamily(c, s, 40);                  // cash +40, debt −40
            Assert.AreEqual(680, IslamicBank.ZakatableWealth(c, s));
            var k = IslamicBank.BuyWithMurabaha(c, s, BusinessIds.Bakery, FinanceTarget.Setup, 4);
            Assert.IsNotNull(k);
            Assert.AreEqual(680 - k.TotalPrice, IslamicBank.ZakatableWealth(c, s)); // all 4 instalments fall in the zakat year
        }

        [Test]
        public void Zakat_DueAfterAFullYearAboveNisab()
        {
            var c = Config();
            var s = State(c, coins: 600);
            Assert.AreEqual(0, IslamicBank.UpdateZakat(c, s, 10));
            Assert.AreEqual(10, s.Bank.HawlStartDay);
            Assert.AreEqual(0, IslamicBank.UpdateZakat(c, s, 37));
            Assert.AreEqual(15, IslamicBank.UpdateZakat(c, s, 38)); // 600 × 2.5%
            Assert.AreEqual(38, s.Bank.HawlStartDay);             // next year starts
            Assert.AreEqual(15, IslamicBank.PayZakat(s));
            Assert.AreEqual(585, s.Coins);
            Assert.AreEqual(0, s.Bank.ZakatDue);
        }

        [Test]
        public void Zakat_YearResets_IfWealthFallsUnderNisab()
        {
            var c = Config();
            var s = State(c, coins: 600);
            IslamicBank.UpdateZakat(c, s, 1);
            Spend(s, 200);
            Assert.AreEqual(0, IslamicBank.UpdateZakat(c, s, 29));
            Assert.AreEqual(-1, s.Bank.HawlStartDay);
        }

        [Test]
        public void Zakat_NotBeforeLevel3()
        {
            var c = Config();
            var s = State(c, level: 2, coins: 900);
            IslamicBank.UpdateZakat(c, s, 1);
            Assert.AreEqual(-1, s.Bank.HawlStartDay);
        }

        // ---------- Conventional comparison ----------

        [Test]
        public void ConventionalBank_OnlyFoundersWithParentPermission()
        {
            var c = Config();
            Assert.IsFalse(Progression.CanSeeConventionalBank(c, State(c, AgeBand.Builders)));
            Assert.IsTrue(Progression.CanSeeConventionalBank(c, State(c, AgeBand.Founders)));
            var off = State(c, AgeBand.Founders);
            off.Parent.AllowConventionalBank = false;
            Assert.IsFalse(Progression.CanSeeConventionalBank(c, off));
            Assert.IsNull(ConventionalBank.Borrow(c, off, 100, 4));
            Assert.IsFalse(ConventionalBank.Deposit(c, off, 50));
        }

        [Test]
        public void ConventionalLoan_Quote_AndComparison()
        {
            var c = Config();
            var q = ConventionalBank.LoanQuote(c, 200, 8);
            Assert.AreEqual(29, q.WeeklyPayment); // ceil(200 × 0.03 ÷ (1 − 1.03^−8)) = ceil(28.49)
            Assert.AreEqual(228, q.TotalPrice);
            var (murabaha, loan) = ConventionalBank.Compare(c, 200, 8);
            Assert.AreEqual(232, murabaha.TotalPrice);
            Assert.AreEqual(q.TotalPrice, loan.TotalPrice);
        }

        [Test]
        public void ConventionalLoan_GrowsWhenLate_MurabahaDoesNot()
        {
            var c = Config();
            var s = State(c, AgeBand.Founders, coins: 200);
            var loan = ConventionalBank.Borrow(c, s, 200, 8);
            var murabaha = IslamicBank.BuyWithMurabaha(c, s, BusinessIds.Bakery, FinanceTarget.Setup, 8);
            Spend(s, s.Coins);
            Week(c, s, 7);
            Assert.AreEqual(200 + 6 + 2, loan.PrincipalLeft); // interest 6 + late interest ceil(29 × 5%), nothing paid yet
            Assert.AreEqual(120 + 20, murabaha.TotalPrice);   // 120 + ceil(120 × 16%): unchanged
            Assert.AreEqual(140, murabaha.Remaining);
        }

        [Test]
        public void ConventionalSavings_GuaranteedInterest()
        {
            var c = Config();
            var s = State(c, AgeBand.Founders, coins: 500);
            Assert.IsTrue(ConventionalBank.Deposit(c, s, 400));
            Week(c, s, 7);
            var w = Week(c, s, 14);
            Assert.AreEqual(6, w.ConventionalInterest); // floor(400 × 1.5%)
        }

        [Test]
        public void WeeklySettlement_RunsAtTheEndOfDay7()
        {
            var c = Config();
            var s = GameState.CreateNew(c, 5);
            DayResult last = null;
            for (int d = 0; d < 7; d++)
                last = new DaySimulation(c, s, new DayPlan { Price = 3, Cups = 30 }).RunToEnd();
            Assert.IsTrue(last.HasWeek);
            Assert.AreEqual(1, last.Week.Week);
            Assert.IsFalse(s.History[5].HasWeek);
        }
    }
}
