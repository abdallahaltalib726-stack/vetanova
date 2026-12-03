using System;
using System.Collections.Generic;

namespace Vetanova.Economy
{
    /// <summary>The numbers behind the "Day complete!" screen.</summary>
    [Serializable]
    public sealed class DayResult
    {
        public int Day;
        public string LocationId;
        public string WeatherId;
        public int StartPrice;
        public int EndPrice;
        public int CupsMade;
        public int CupsSold;
        public int CupsSpoiled;

        public int Sales;          // coins in
        public int StockCost;      // coins out (cups made, including restocks)
        public int Rent;
        public int SetupCost;      // one-off, only on the first day
        public int MarketingCost;

        public int Passersby;
        public int Interested;
        public int HappyCustomers;
        public int OkayCustomers;
        public int TooPriceyCustomers;
        public int MissedSoldOut;
        /// <summary>Hour the stand ran out of cups, or -1.</summary>
        public int SoldOutHour = -1;
        public bool Promoted;
        public int Restocks;

        public float ReputationBefore;
        public float ReputationAfter;
        public List<ReviewMessage> Review = new List<ReviewMessage>();
        public List<string> NewBadges = new List<string>();

        /// <summary>Profit from running today (setup is shown separately as a one-off).</summary>
        public int OperatingProfit => Sales - StockCost - Rent - MarketingCost;
        public int CashChange => OperatingProfit - SetupCost;

        /// <summary>Share of thirsty visitors who left with a juice and a smile or a shrug, 0..100.</summary>
        public int HappyPercent
        {
            get
            {
                if (Interested <= 0) return 100;
                return (int)Math.Round(100.0 * (HappyCustomers + OkayCustomers) / Interested);
            }
        }

        public int MissedCustomers => MissedSoldOut + TooPriceyCustomers;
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
