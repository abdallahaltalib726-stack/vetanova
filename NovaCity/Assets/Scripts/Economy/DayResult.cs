using System;
using System.Collections.Generic;

namespace Vetanova.Economy
{
    /// <summary>The numbers behind the "Day complete!" screen.</summary>
    [Serializable]
    public sealed class DayResult
    {
        public int Day;
        public string BusinessId = BusinessIds.JuiceStand;
        public string LocationId;
        public string WeatherId;
        public List<string> EventIds = new List<string>();
        public int StartPrice;
        public int EndPrice;
        public float Quality = 0.5f;
        public bool HadHelper;

        /// <summary>Units made or bought today (including restocks).</summary>
        public int CupsMade;
        /// <summary>Units carried in from yesterday.</summary>
        public int CarriedIn;
        public int CupsSold;
        public int CupsSpoiled;
        /// <summary>Units kept for tomorrow.</summary>
        public int CarriedOver;

        public int Sales;          // coins in
        public int StockCost;      // cash spent on units made (including restocks), or supplies per wash
        /// <summary>Cost of the units sold or spoiled today: stock cost + value carried in − value carried over.</summary>
        public int CostOfGoodsSold;
        public int CarriedInValue;
        public int CarriedOverValue;
        public int Rent;
        public int SetupCost;      // one-off, only on the first day
        public int MarketingCost;
        public int Wages;
        public int StorageCost;
        public int Repairs;
        /// <summary>Repairs the bank paid because it owns the leased (ijarah) equipment.</summary>
        public int RepairsPaidByBank;
        public int Fines;
        public int SalesTax;

        public int Passersby;
        public int Interested;
        public int HappyCustomers;
        public int OkayCustomers;
        public int TooPriceyCustomers;
        public int MissedSoldOut;
        public int LostToCompetitor;
        public int TooBusy;
        public List<CompetitorDay> Competitors = new List<CompetitorDay>();
        /// <summary>Hour the business ran out of stock, or -1.</summary>
        public int SoldOutHour = -1;
        public bool Promoted;
        public int Restocks;

        public float ReputationBefore;
        public float ReputationAfter;
        public int XpEarned;
        /// <summary>New level reached today, or 0.</summary>
        public int LevelUp;
        /// <summary>Zakat that became due at the end of today (a zakat year completed).</summary>
        public int ZakatBecameDue;
        public bool HasWeek;
        public WeekResult Week = new WeekResult();
        public List<ReviewMessage> Review = new List<ReviewMessage>();
        public List<string> NewBadges = new List<string>();

        /// <summary>
        /// Profit from running today (setup is shown separately as a one-off). Uses the cost
        /// of what was sold or spoiled, so toys still on the shelf are not counted as lost.
        /// </summary>
        public int OperatingProfit => Sales - CostOfGoodsSold - Rent - MarketingCost - Wages - StorageCost - Repairs - Fines - SalesTax;
        /// <summary>Change in the business account today.</summary>
        public int CashChange => Sales - StockCost - Rent - MarketingCost - Wages - StorageCost - Repairs - Fines - SalesTax - SetupCost;
        /// <summary>Money now sitting on the shelf as stock (positive when stock grew).</summary>
        public int StockChange => CarriedOverValue - CarriedInValue;

        /// <summary>Customers who dealt with the player's shop (not those who went to a competitor).</summary>
        public int ServedOrTurnedAway => Interested - LostToCompetitor;

        /// <summary>Share of the player's customers who left with something and a smile or a shrug, 0..100.</summary>
        public int HappyPercent
        {
            get
            {
                int n = ServedOrTurnedAway;
                if (n <= 0) return 100;
                return (int)Math.Round(100.0 * (HappyCustomers + OkayCustomers) / n);
            }
        }

        public int MissedCustomers => MissedSoldOut + TooPriceyCustomers + TooBusy + LostToCompetitor;
    }

    [Serializable]
    public sealed class CompetitorDay
    {
        public string CompetitorId;
        public int Price;
        public float Quality;
        public int CustomersTaken;
    }

    /// <summary>End-of-week settlement (every <see cref="EconomyConfig.DaysPerWeek"/> days).</summary>
    [Serializable]
    public sealed class WeekResult
    {
        public int Week;
        /// <summary>The bank's real return this week, in percent (same for every player).</summary>
        public float BankReturnPercent;
        /// <summary>Mudarabah profit added to savings (negative if the bank lost money).</summary>
        public int SavingsProfit;
        public int ConventionalInterest;
        public int InstallmentsPaid;
        public int InstallmentsMissed;
        public int CharityPaid;
        /// <summary>Musharakah: positive = paid to the bank, negative = the bank covered part of a loss.</summary>
        public int PartnerShare;
        public int ProfitTax;
        public int WeekOperatingProfit;
        public List<string> Repossessed = new List<string>();
        public List<string> Completed = new List<string>();
    }

    /// <summary>
    /// One scripted explanation line, kept language-free: a localisation key and
    /// arguments. The Unity layer turns it into English or Arabic.
    /// </summary>
    [Serializable]
    public sealed class ReviewMessage
    {
        public string Key;
        public List<string> Args = new List<string>();

        public ReviewMessage() { }

        public ReviewMessage(string key, params object[] args)
        {
            Key = key;
            foreach (var a in args) Args.Add(Convert.ToString(a, System.Globalization.CultureInfo.InvariantCulture));
        }
    }
}
