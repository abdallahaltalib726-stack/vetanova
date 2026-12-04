using System;
using System.Collections.Generic;

namespace Vetanova.Economy
{
    /// <summary>
    /// Bank numbers. Time is game-scaled: one bank "week" is 7 game days and one
    /// zakat year (hawl) is 28 game days, so a child sees the whole cycle in a few
    /// weeks of play. Rates are scaled up the same way so the effects are visible.
    /// To be reviewed by a Sharia advisor (plan, Phase 0).
    /// </summary>
    [Serializable]
    public sealed class BankConfig
    {
        public int StartingTrust = 50;
        public int TrustOnTime = 2;
        public int TrustMissed = 10;

        // Mudarabah savings (profit-sharing deposit)
        public int MinDeposit = 20;
        /// <summary>The bank's weekly result: mean + swing × noise, noise in [-1, 1]. Same for every player.</summary>
        public float BankReturnMean = 0.04f;
        public float BankReturnSwing = 0.06f;
        /// <summary>Depositor's share of the profit, agreed upfront. The bank keeps the rest for its work.</summary>
        public float DepositorProfitShare = 0.6f;

        // Murabaha (cost-plus sale in instalments)
        /// <summary>Mark-up per week of the term, fixed when the contract is signed: 4 weeks = 8%, 8 weeks = 16%.</summary>
        public float MurabahaMarkupPerWeek = 0.02f;
        /// <summary>Fixed late fee paid to charity, never kept by the bank, never growing with time.</summary>
        public int LateCharityFee = 2;

        // Ijarah (lease)
        /// <summary>Plain lease: weekly rent = ceil(asset cost × this).</summary>
        public float IjarahWeeklyRentRate = 0.05f;
        /// <summary>Lease ending in ownership: total = cost + ceil(cost × this × weeks).</summary>
        public float IjarahToOwnRatePerWeek = 0.015f;
        /// <summary>Missed rents in a row before the bank takes its equipment back.</summary>
        public int IjarahRepossessAfterMissed = 2;

        // Musharakah (partnership)
        /// <summary>The player must bring at least this share of the capital.</summary>
        public float MusharakahMinPlayerShare = 0.3f;
        /// <summary>Bank's profit ratio = this × bank's capital share (the player also does the work).</summary>
        public float MusharakahBankProfitFactor = 0.8f;

        // Qard hasan (interest-free goodwill loan from family)
        public int QardHasanMax = 50;

        // Zakat
        /// <summary>Game nisab. Real nisab is the value of 85 g of gold; the game uses a fixed coin amount.</summary>
        public int Nisab = 500;
        public int HawlDays = 28;
        public float ZakatRate = 0.025f;

        // Conventional bank (Founders comparison only)
        public float SavingsInterestPerWeek = 0.015f;
        public float LoanInterestPerWeek = 0.03f;
        /// <summary>Extra interest on a missed payment.</summary>
        public float LateInterestRate = 0.05f;

        public int[] AllowedTerms = { 4, 8 };
    }

    [Serializable]
    public sealed class TaxConfig
    {
        /// <summary>Founders only: share of each day's sales.</summary>
        public float SalesTaxRate = 0.05f;
        /// <summary>Founders only: share of a positive week's operating profit.</summary>
        public float ProfitTaxRate = 0.10f;
    }

    public enum ContractKind
    {
        Murabaha,
        Ijarah,
        IjarahToOwn,
        Musharakah,
        QardHasan,
        ConventionalLoan,
    }

    public enum FinanceTarget
    {
        /// <summary>The business's equipment upgrade.</summary>
        Upgrade,
        /// <summary>The business's setup (opening a new business).</summary>
        Setup,
    }

    [Serializable]
    public sealed class FinanceContract
    {
        public int Id;
        public ContractKind Kind;
        public string BusinessId;
        public FinanceTarget Target;
        public int StartDay;
        public bool Active = true;
        public int Weeks;
        /// <summary>What the asset cost the bank (murabaha, ijarah) or the money lent.</summary>
        public int AssetCost;
        /// <summary>Total the player pays over the term. Fixed at signing for murabaha.</summary>
        public int TotalPrice;
        public int WeeklyPayment;
        public int PaymentsMade;
        public int AmountPaid;
        /// <summary>Unpaid instalments carried forward.</summary>
        public int Overdue;
        public int MissedInRow;
        public int LateFeesOwed;

        // Musharakah
        public int PlayerCapital;
        public int BankCapitalStart;
        public int BankCapital;
        public float BankProfitRatio;

        // Conventional loan
        public int PrincipalLeft;

        public int Remaining => Math.Max(0, TotalPrice - AmountPaid);
    }

    [Serializable]
    public sealed class BankState
    {
        public int Trust = 50;
        /// <summary>Mudarabah savings balance.</summary>
        public int Savings;
        /// <summary>Lowest savings balance this week; profit is paid on it.</summary>
        public int SavingsMinThisWeek;
        public int ConventionalSavings;
        public int ConventionalMinThisWeek;
        public List<FinanceContract> Contracts = new List<FinanceContract>();
        public int NextContractId = 1;

        /// <summary>Day the current zakat year started, or -1 when wealth is under the nisab.</summary>
        public int HawlStartDay = -1;
        public int ZakatDue;
        public int ZakatPaidTotal;
    }

    public readonly struct FinanceQuote
    {
        public readonly int AssetCost;
        public readonly int Weeks;
        public readonly int TotalPrice;
        public readonly int WeeklyPayment;
        public readonly int LastPayment;
        public int ExtraCost => TotalPrice - AssetCost;

        public FinanceQuote(int assetCost, int weeks, int total, int weekly, int last)
        {
            AssetCost = assetCost; Weeks = weeks; TotalPrice = total; WeeklyPayment = weekly; LastPayment = last;
        }
    }

    /// <summary>
    /// Islamic bank products (default in Jordan and the Gulf) and the conventional
    /// bank shown to Founders for comparison. No product ever charges interest on
    /// money: murabaha is a sale at a fixed price, ijarah is rent for something the
    /// bank owns, mudarabah and musharakah share real profit and loss.
    /// </summary>
    public static class IslamicBank
    {
        // ---------- Limits and trust ----------

        /// <summary>Financing limit = round(band cap × (0.5 + trust ÷ 100)): trust 50 gives the cap, 100 gives 1.5×.</summary>
        public static int FinancingLimit(EconomyConfig c, GameState s) =>
            Money.Round(c.GetBand(s.Band).FinancingCap * (0.5 + s.Bank.Trust / 100.0));

        public static int OutstandingFinancing(GameState s)
        {
            int sum = 0;
            foreach (var k in s.Bank.Contracts)
            {
                if (!k.Active) continue;
                if (k.Kind == ContractKind.Musharakah) sum += k.BankCapital;
                else if (k.Kind == ContractKind.Ijarah) sum += k.AssetCost;
                else if (k.Kind != ContractKind.QardHasan) sum += k.Remaining;
            }
            return sum;
        }

        public static bool HasOverdue(GameState s)
        {
            foreach (var k in s.Bank.Contracts) if (k.Active && k.Overdue > 0) return true;
            return false;
        }

        public static bool CanFinance(EconomyConfig c, GameState s, int amount) =>
            amount > 0 && !HasOverdue(s) && OutstandingFinancing(s) + amount <= FinancingLimit(c, s);

        private static bool ValidTerm(EconomyConfig c, int weeks) => Array.IndexOf(c.Bank.AllowedTerms, weeks) >= 0;

        private static int AssetCost(BusinessConfig b, FinanceTarget target) =>
            target == FinanceTarget.Setup ? b.SetupCost : (b.Upgrade != null ? b.Upgrade.Cost : 0);

        private static FinanceContract NewContract(GameState s, ContractKind kind, string businessId)
        {
            var k = new FinanceContract { Id = s.Bank.NextContractId++, Kind = kind, BusinessId = businessId, StartDay = s.Day };
            s.Bank.Contracts.Add(k);
            return k;
        }

        /// <summary>Equal weekly payments, rounded up; the last one is whatever is left.</summary>
        public static FinanceQuote Instalments(int assetCost, int total, int weeks)
        {
            int weekly = Money.Up((double)total / weeks);
            int last = total - weekly * (weeks - 1);
            return new FinanceQuote(assetCost, weeks, total, weekly, last);
        }

        // ---------- Mudarabah savings ----------

        public static bool Deposit(EconomyConfig c, GameState s, int amount)
        {
            if (!Progression.CanUseSavings(c, s) || amount <= 0 || amount > s.Coins) return false;
            if (s.Bank.Savings == 0 && amount < c.Bank.MinDeposit) return false;
            s.Ledger.Add(s.Day, 0, LedgerCategory.SavingsDeposit, -amount, "mudarabah deposit");
            s.Bank.Savings += amount;
            // Money added mid-week starts earning next week (profit uses the week's lowest balance).
            return true;
        }

        public static bool Withdraw(GameState s, int amount)
        {
            if (amount <= 0 || amount > s.Bank.Savings) return false;
            s.Bank.Savings -= amount;
            s.Bank.SavingsMinThisWeek = Math.Min(s.Bank.SavingsMinThisWeek, s.Bank.Savings);
            s.Ledger.Add(s.Day, 0, LedgerCategory.SavingsWithdrawal, amount, "mudarabah withdrawal");
            return true;
        }

        /// <summary>The bank's real result for a week, e.g. 0.04 = 4%. Seeded by the week only, so every player sees the same bank.</summary>
        public static float BankReturn(EconomyConfig c, int week)
        {
            var rng = new SeededRandom(unchecked(week * 7919 + 0xBA4C));
            return c.Bank.BankReturnMean + c.Bank.BankReturnSwing * rng.NextCentered();
        }

        /// <summary>
        /// Mudarabah profit on balance B (the week's lowest) when the bank made r:
        ///   r ≥ 0: floor(B × r × depositor share)    (profit is shared as agreed)
        ///   r &lt; 0: −round(B × |r|)                 (the capital provider carries a loss; the bank loses its work)
        /// </summary>
        public static int MudarabahProfit(EconomyConfig c, int balance, float bankReturn)
        {
            if (balance <= 0) return 0;
            if (bankReturn >= 0) return Money.Down(balance * bankReturn * c.Bank.DepositorProfitShare);
            return -Money.Round(balance * -bankReturn);
        }

        // ---------- Murabaha ----------

        /// <summary>Sale price = cost + ceil(cost × 2% × weeks). Fixed at signing; it never grows, even if a payment is late.</summary>
        public static FinanceQuote MurabahaQuote(EconomyConfig c, int assetCost, int weeks)
        {
            int total = assetCost + Money.Up(assetCost * c.Bank.MurabahaMarkupPerWeek * weeks);
            return Instalments(assetCost, total, weeks);
        }

        /// <summary>The bank buys the asset and sells it to the player at the quoted price, paid weekly.</summary>
        public static FinanceContract BuyWithMurabaha(EconomyConfig c, GameState s, string businessId, FinanceTarget target, int weeks)
        {
            if (!Progression.CanUseMurabaha(c, s) || !ValidTerm(c, weeks)) return null;
            var b = c.GetBusiness(businessId);
            var mine = s.GetBusiness(businessId);
            if (target == FinanceTarget.Upgrade && (b.Upgrade == null || mine.HasUpgrade)) return null;
            if (target == FinanceTarget.Setup && (mine.Built || !Progression.IsBusinessUnlocked(c, s, businessId))) return null;
            int cost = AssetCost(b, target);
            var q = MurabahaQuote(c, cost, weeks);
            if (!CanFinance(c, s, q.TotalPrice)) return null;

            var k = NewContract(s, ContractKind.Murabaha, businessId);
            k.Target = target; k.Weeks = weeks; k.AssetCost = cost; k.TotalPrice = q.TotalPrice; k.WeeklyPayment = q.WeeklyPayment;
            if (target == FinanceTarget.Upgrade) mine.HasUpgrade = true; else mine.Built = true;
            return k;
        }

        // ---------- Ijarah ----------

        public static FinanceQuote IjarahQuote(EconomyConfig c, int assetCost, int weeks, bool toOwn)
        {
            if (!toOwn)
            {
                int rent = Money.Up(assetCost * c.Bank.IjarahWeeklyRentRate);
                return new FinanceQuote(assetCost, weeks, rent * weeks, rent, rent);
            }
            int total = assetCost + Money.Up(assetCost * c.Bank.IjarahToOwnRatePerWeek * weeks);
            return Instalments(assetCost, total, weeks);
        }

        /// <summary>Lease the business's upgrade. The bank stays the owner (and pays its repairs) until the end.</summary>
        public static FinanceContract Lease(EconomyConfig c, GameState s, string businessId, int weeks, bool toOwn)
        {
            if (!Progression.CanUseIjarah(c, s) || !ValidTerm(c, weeks)) return null;
            var b = c.GetBusiness(businessId);
            var mine = s.GetBusiness(businessId);
            if (b.Upgrade == null || mine.HasUpgrade) return null;
            var q = IjarahQuote(c, b.Upgrade.Cost, weeks, toOwn);
            if (!CanFinance(c, s, toOwn ? q.TotalPrice : b.Upgrade.Cost)) return null;

            var k = NewContract(s, toOwn ? ContractKind.IjarahToOwn : ContractKind.Ijarah, businessId);
            k.Target = FinanceTarget.Upgrade; k.Weeks = weeks; k.AssetCost = b.Upgrade.Cost; k.TotalPrice = q.TotalPrice; k.WeeklyPayment = q.WeeklyPayment;
            mine.HasUpgrade = true;
            mine.UpgradeLeased = true;
            return k;
        }

        /// <summary>Hand a plain lease back after it has run at least half its term. Nothing more is owed except overdue rent.</summary>
        public static bool ReturnLease(GameState s, FinanceContract k)
        {
            if (k == null || !k.Active || k.Kind != ContractKind.Ijarah || k.PaymentsMade * 2 < k.Weeks || k.Overdue > 0) return false;
            EndLease(s, k);
            return true;
        }

        private static void EndLease(GameState s, FinanceContract k)
        {
            k.Active = false;
            var mine = s.GetBusiness(k.BusinessId);
            mine.HasUpgrade = false;
            mine.UpgradeLeased = false;
        }

        // ---------- Musharakah ----------

        /// <summary>
        /// The bank becomes a partner in opening a business. Capital T = setup cost;
        /// the bank brings K (at most 70% of T), the player the rest.
        /// Bank's profit ratio = 0.8 × K ÷ T (fixed); losses are shared by capital: K ÷ T.
        /// The bank's money is paid into the business account now.
        /// </summary>
        public static FinanceContract StartMusharakah(EconomyConfig c, GameState s, string businessId, int bankCapital)
        {
            if (!Progression.CanUseMusharakah(c, s)) return null;
            var b = c.GetBusiness(businessId);
            var mine = s.GetBusiness(businessId);
            if (mine.Built || !Progression.IsBusinessUnlocked(c, s, businessId)) return null;
            int total = b.SetupCost;
            int maxBank = Money.Down(total * (1 - c.Bank.MusharakahMinPlayerShare));
            if (bankCapital <= 0 || bankCapital > maxBank) return null;
            int playerCapital = total - bankCapital;
            if (s.Coins < playerCapital || !CanFinance(c, s, bankCapital)) return null;

            var k = NewContract(s, ContractKind.Musharakah, businessId);
            k.Target = FinanceTarget.Setup;
            k.PlayerCapital = playerCapital;
            k.BankCapitalStart = k.BankCapital = bankCapital;
            k.BankProfitRatio = (float)Math.Round(c.Bank.MusharakahBankProfitFactor * bankCapital / total, 3);
            s.Ledger.Add(s.Day, 0, LedgerCategory.PartnerCapital, bankCapital, "musharakah capital");
            return k;
        }

        /// <summary>Bank's capital share now: K ÷ (player capital + K). Shrinks as the player buys the bank out.</summary>
        public static float BankShare(FinanceContract k) =>
            k.BankCapital <= 0 ? 0f : (float)k.BankCapital / (k.PlayerCapital + k.BankCapitalStart);

        /// <summary>
        /// Weekly settlement on the partnership's profit P for the week:
        ///   P &gt; 0: player pays round(P × profit ratio × K ÷ K_start)
        ///   P &lt; 0: bank pays back round(−P × K ÷ T)
        /// Returns the amount paid to the bank (negative when the bank pays).
        /// </summary>
        public static int MusharakahSettlement(FinanceContract k, int weekProfit)
        {
            if (!k.Active || k.BankCapital <= 0 || weekProfit == 0) return 0;
            if (weekProfit > 0)
                return Money.Round(weekProfit * k.BankProfitRatio * k.BankCapital / (double)k.BankCapitalStart);
            return -Money.Round(-weekProfit * (double)BankShare(k));
        }

        /// <summary>Diminishing musharakah: buy part of the bank's share at its original value.</summary>
        public static bool BuyBankShare(GameState s, FinanceContract k, int amount)
        {
            if (k == null || !k.Active || k.Kind != ContractKind.Musharakah) return false;
            amount = Math.Min(amount, k.BankCapital);
            if (amount <= 0 || amount > s.Coins) return false;
            s.Ledger.Add(s.Day, 0, LedgerCategory.PartnerCapital, -amount, "bought bank share");
            k.BankCapital -= amount;
            k.AmountPaid += amount;
            if (k.BankCapital == 0) k.Active = false;
            return true;
        }

        // ---------- Qard hasan ----------

        /// <summary>Interest-free loan from a family character. Repay exactly what you borrowed, when you can.</summary>
        public static FinanceContract BorrowFromFamily(EconomyConfig c, GameState s, int amount)
        {
            int owed = 0;
            foreach (var k in s.Bank.Contracts) if (k.Active && k.Kind == ContractKind.QardHasan) owed += k.Remaining;
            if (amount <= 0 || owed + amount > c.Bank.QardHasanMax) return null;
            var q = NewContract(s, ContractKind.QardHasan, null);
            q.AssetCost = q.TotalPrice = amount;
            s.Ledger.Add(s.Day, 0, LedgerCategory.FamilyLoan, amount, "qard hasan");
            return q;
        }

        public static bool RepayFamily(GameState s, FinanceContract k, int amount)
        {
            if (k == null || !k.Active || k.Kind != ContractKind.QardHasan) return false;
            amount = Math.Min(amount, k.Remaining);
            if (amount <= 0 || amount > s.Coins) return false;
            s.Ledger.Add(s.Day, 0, LedgerCategory.FamilyLoan, -amount, "qard hasan repaid");
            k.AmountPaid += amount;
            if (k.Remaining == 0) k.Active = false;
            return true;
        }

        // ---------- Weekly settlement ----------

        /// <summary>Runs at the end of every 7th day: savings profit, instalments, partner share, profit tax.</summary>
        public static WeekResult EndOfWeek(EconomyConfig c, GameState s, int day, IList<DayResult> history)
        {
            int week = day / Math.Max(1, c.DaysPerWeek);
            var w = new WeekResult { Week = week };
            var bank = s.Bank;
            int closing = c.ClosingHour;

            // 1. Mudarabah savings.
            float r = BankReturn(c, week);
            w.BankReturnPercent = (float)Math.Round(r * 100f, 1);
            w.SavingsProfit = MudarabahProfit(c, bank.SavingsMinThisWeek, r);
            bank.Savings = Math.Max(0, bank.Savings + w.SavingsProfit);

            // 2. Conventional savings (Founders comparison).
            w.ConventionalInterest = ConventionalBank.WeeklyInterest(c, bank.ConventionalMinThisWeek);
            bank.ConventionalSavings += w.ConventionalInterest;

            // Week's operating profit, per business and in total.
            int first = day - c.DaysPerWeek + 1;
            var profitByBusiness = new Dictionary<string, int>();
            foreach (var h in history)
            {
                if (h.Day < first || h.Day > day) continue;
                w.WeekOperatingProfit += h.OperatingProfit;
                profitByBusiness.TryGetValue(h.BusinessId ?? "", out int p);
                profitByBusiness[h.BusinessId ?? ""] = p + h.OperatingProfit;
            }

            // 3. Contracts.
            foreach (var k in bank.Contracts)
            {
                if (!k.Active) continue;
                switch (k.Kind)
                {
                    case ContractKind.Musharakah:
                    {
                        profitByBusiness.TryGetValue(k.BusinessId, out int p);
                        int share = MusharakahSettlement(k, p);
                        if (share != 0)
                        {
                            s.Ledger.Add(day, closing, LedgerCategory.PartnerShare, -share, share > 0 ? "bank's profit share" : "bank's loss share");
                            w.PartnerShare += share;
                        }
                        break;
                    }
                    case ContractKind.Murabaha:
                    case ContractKind.Ijarah:
                    case ContractKind.IjarahToOwn:
                    case ContractKind.ConventionalLoan:
                        CollectPayment(c, s, k, day, w);
                        break;
                }
            }

            // 4. Profit tax (Founders).
            if (c.GetBand(s.Band).PaysTax && w.WeekOperatingProfit > 0)
            {
                w.ProfitTax = Money.Round(w.WeekOperatingProfit * c.Tax.ProfitTaxRate);
                s.Ledger.Add(day, closing, LedgerCategory.Tax, -w.ProfitTax, "profit tax");
            }

            // New week: profit counts from the balance held at the start.
            bank.SavingsMinThisWeek = bank.Savings;
            bank.ConventionalMinThisWeek = bank.ConventionalSavings;
            return w;
        }

        private static int PaymentDue(FinanceContract k)
        {
            if (k.Kind == ContractKind.Ijarah) return k.WeeklyPayment;
            return Math.Max(0, Math.Min(k.WeeklyPayment, k.Remaining - k.Overdue));
        }

        private static void CollectPayment(EconomyConfig c, GameState s, FinanceContract k, int day, WeekResult w)
        {
            if (k.Kind == ContractKind.ConventionalLoan)
            {
                ConventionalBank.CollectPayment(c, s, k, day, w);
                return;
            }
            int closing = c.ClosingHour;
            int thisWeek = PaymentDue(k);
            int due = thisWeek + k.Overdue;
            var category = k.Kind == ContractKind.Murabaha ? LedgerCategory.Installment : LedgerCategory.LeaseRent;

            if (due > 0 && s.Coins >= due + k.LateFeesOwed)
            {
                s.Ledger.Add(day, closing, category, -due, k.Kind.ToString());
                k.AmountPaid += due;
                k.PaymentsMade += 1 + k.MissedInRow;
                if (k.LateFeesOwed > 0)
                {
                    s.Ledger.Add(day, closing, LedgerCategory.Charity, -k.LateFeesOwed, "late fee to charity");
                    w.CharityPaid += k.LateFeesOwed;
                    k.LateFeesOwed = 0;
                }
                if (k.Overdue == 0) s.Bank.Trust = Math.Min(100, s.Bank.Trust + c.Bank.TrustOnTime);
                k.Overdue = 0;
                k.MissedInRow = 0;
                w.InstallmentsPaid += due;
            }
            else if (due > 0)
            {
                // Missed: the amount waits for next week. The price never grows; a fixed fee goes to charity.
                k.Overdue += thisWeek;
                k.MissedInRow++;
                k.LateFeesOwed += c.Bank.LateCharityFee;
                s.Bank.Trust = Math.Max(0, s.Bank.Trust - c.Bank.TrustMissed);
                w.InstallmentsMissed++;
                if (k.Kind != ContractKind.Murabaha && k.MissedInRow >= c.Bank.IjarahRepossessAfterMissed)
                {
                    // The bank owns leased equipment, so it takes it back. Rent already paid is not returned.
                    EndLease(s, k);
                    k.Overdue = 0;
                    k.LateFeesOwed = 0;
                    w.Repossessed.Add(k.BusinessId);
                    return;
                }
            }

            bool finished = k.Kind == ContractKind.Ijarah ? k.PaymentsMade >= k.Weeks : k.Remaining <= 0;
            if (!finished) return;
            k.Active = false;
            w.Completed.Add(k.BusinessId);
            var mine = s.GetBusiness(k.BusinessId);
            if (k.Kind == ContractKind.Ijarah) { mine.HasUpgrade = false; mine.UpgradeLeased = false; }
            if (k.Kind == ContractKind.IjarahToOwn) mine.UpgradeLeased = false; // ownership passes to the player as a gift
        }

        // ---------- Zakat ----------

        /// <summary>
        /// Zakatable wealth = business cash + wallet + savings (both banks) + stock on hand at what it cost
        ///   − debts due within the next zakat year (instalments, overdue amounts, family loans).
        /// Equipment and the business's setup are not counted. Never below 0.
        /// </summary>
        public static int ZakatableWealth(EconomyConfig c, GameState s)
        {
            long w = s.Coins + s.Wallet + s.Bank.Savings + s.Bank.ConventionalSavings;
            foreach (var b in s.Businesses) w += Math.Max(0, b.StockValue);
            int weeks = c.Bank.HawlDays / Math.Max(1, c.DaysPerWeek);
            foreach (var k in s.Bank.Contracts)
            {
                if (!k.Active) continue;
                switch (k.Kind)
                {
                    case ContractKind.QardHasan: w -= k.Remaining; break;
                    case ContractKind.Musharakah: break;
                    case ContractKind.Ijarah: w -= k.Overdue + k.WeeklyPayment * Math.Min(weeks, k.Weeks - k.PaymentsMade); break;
                    case ContractKind.ConventionalLoan: w -= k.PrincipalLeft; break;
                    default: w -= Math.Min(k.Remaining, k.Overdue + k.WeeklyPayment * weeks); break;
                }
            }
            return (int)Math.Max(0, w);
        }

        /// <summary>Zakat on wealth W: ceil(W × 2.5%) if W is at least the nisab, otherwise 0.</summary>
        public static int ZakatOn(EconomyConfig c, int wealth) => wealth >= c.Bank.Nisab ? Money.Up(wealth * c.Bank.ZakatRate) : 0;

        /// <summary>
        /// Daily check. The zakat year starts the day wealth reaches the nisab. When it
        /// has run <see cref="BankConfig.HawlDays"/> days, zakat becomes due if wealth is
        /// still at least the nisab, and a new year starts; if wealth fell under, the year resets.
        /// Returns zakat that became due today (0 most days).
        /// </summary>
        public static int UpdateZakat(EconomyConfig c, GameState s, int day)
        {
            if (!Progression.CanUseZakat(c, s)) return 0;
            int wealth = ZakatableWealth(c, s);
            var bank = s.Bank;
            if (bank.HawlStartDay < 0)
            {
                if (wealth >= c.Bank.Nisab) bank.HawlStartDay = day;
                return 0;
            }
            if (day - bank.HawlStartDay < c.Bank.HawlDays) return 0;
            int due = ZakatOn(c, wealth);
            bank.ZakatDue += due;
            bank.HawlStartDay = due > 0 ? day : -1;
            return due;
        }

        /// <summary>Pays zakat that is due from the business account (as much as it holds).</summary>
        public static int PayZakat(GameState s)
        {
            int pay = Math.Min(s.Bank.ZakatDue, Math.Max(0, s.Coins));
            if (pay <= 0) return 0;
            s.Ledger.Add(s.Day, 0, LedgerCategory.Zakat, -pay, "zakat");
            s.Bank.ZakatDue -= pay;
            s.Bank.ZakatPaidTotal += pay;
            return pay;
        }
    }

    /// <summary>
    /// Interest-based bank, shown only to Founders (14 to 17) side by side with the
    /// Islamic bank, and only when the parent allows it.
    /// </summary>
    public static class ConventionalBank
    {
        public static bool Deposit(EconomyConfig c, GameState s, int amount)
        {
            if (!Progression.CanSeeConventionalBank(c, s) || amount <= 0 || amount > s.Coins) return false;
            s.Ledger.Add(s.Day, 0, LedgerCategory.SavingsDeposit, -amount, "interest savings");
            s.Bank.ConventionalSavings += amount;
            return true;
        }

        public static bool Withdraw(GameState s, int amount)
        {
            if (amount <= 0 || amount > s.Bank.ConventionalSavings) return false;
            s.Bank.ConventionalSavings -= amount;
            s.Bank.ConventionalMinThisWeek = Math.Min(s.Bank.ConventionalMinThisWeek, s.Bank.ConventionalSavings);
            s.Ledger.Add(s.Day, 0, LedgerCategory.SavingsWithdrawal, amount, "interest savings");
            return true;
        }

        /// <summary>Guaranteed interest: floor(balance × 1.5%) a week, whatever the bank's results.</summary>
        public static int WeeklyInterest(EconomyConfig c, int balance) => balance <= 0 ? 0 : Money.Down(balance * c.Bank.SavingsInterestPerWeek);

        /// <summary>
        /// Loan with weekly interest i = 3%. Each week interest round(balance × i) is added,
        /// then the fixed payment ceil(P × i ÷ (1 − (1 + i)^−n)) is due (the last one clears the balance).
        /// </summary>
        public static FinanceQuote LoanQuote(EconomyConfig c, int principal, int weeks)
        {
            double i = c.Bank.LoanInterestPerWeek;
            int payment = Money.Up(principal * i / (1 - Math.Pow(1 + i, -weeks)));
            int left = principal, total = 0;
            for (int n = 0; n < weeks; n++)
            {
                left += Money.Round(left * i);
                int pay = n == weeks - 1 ? left : Math.Min(payment, left);
                left -= pay;
                total += pay;
            }
            return new FinanceQuote(principal, weeks, total, payment, total - payment * (weeks - 1));
        }

        public static FinanceContract Borrow(EconomyConfig c, GameState s, int principal, int weeks)
        {
            if (!Progression.CanSeeConventionalBank(c, s) || Array.IndexOf(c.Bank.AllowedTerms, weeks) < 0) return null;
            var q = LoanQuote(c, principal, weeks);
            if (!IslamicBank.CanFinance(c, s, q.TotalPrice)) return null;
            var k = new FinanceContract
            {
                Id = s.Bank.NextContractId++, Kind = ContractKind.ConventionalLoan, StartDay = s.Day, Weeks = weeks,
                AssetCost = principal, PrincipalLeft = principal, WeeklyPayment = q.WeeklyPayment, TotalPrice = q.TotalPrice,
            };
            s.Bank.Contracts.Add(k);
            s.Ledger.Add(s.Day, 0, LedgerCategory.BankLoan, principal, "loan");
            return k;
        }

        /// <summary>A missed payment adds late interest: ceil(missed × 5%) on top of the normal interest.</summary>
        public static int LateInterest(EconomyConfig c, int missed) => Money.Up(missed * c.Bank.LateInterestRate);

        /// <summary>Weekly loan step. PrincipalLeft is the balance owed, interest included.</summary>
        public static void CollectPayment(EconomyConfig c, GameState s, FinanceContract k, int day, WeekResult w)
        {
            k.PrincipalLeft += Money.Round(k.PrincipalLeft * c.Bank.LoanInterestPerWeek);
            k.PaymentsMade++;
            int due = k.PaymentsMade >= k.Weeks ? k.PrincipalLeft : Math.Min(k.WeeklyPayment, k.PrincipalLeft);
            if (due <= 0) { k.Active = false; return; }
            if (s.Coins >= due)
            {
                s.Ledger.Add(day, c.ClosingHour, LedgerCategory.BankLoan, -due, "loan payment");
                k.PrincipalLeft -= due;
                k.AmountPaid += due;
                if (k.MissedInRow == 0) s.Bank.Trust = Math.Min(100, s.Bank.Trust + c.Bank.TrustOnTime);
                k.MissedInRow = 0;
                k.Overdue = 0;
                w.InstallmentsPaid += due;
            }
            else
            {
                k.PrincipalLeft += LateInterest(c, due);
                k.MissedInRow++;
                k.Overdue = due;
                s.Bank.Trust = Math.Max(0, s.Bank.Trust - c.Bank.TrustMissed);
                w.InstallmentsMissed++;
            }
            k.TotalPrice = k.AmountPaid + k.PrincipalLeft;
            if (k.PrincipalLeft <= 0) { k.Active = false; w.Completed.Add(k.Kind.ToString()); }
        }

        /// <summary>Side-by-side for the Founders comparison card.</summary>
        public static (FinanceQuote murabaha, FinanceQuote loan) Compare(EconomyConfig c, int amount, int weeks) =>
            (IslamicBank.MurabahaQuote(c, amount, weeks), LoanQuote(c, amount, weeks));
    }
}
