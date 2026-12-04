using System;
using System.Collections.Generic;

namespace Vetanova.Economy
{
    public enum LedgerCategory
    {
        StartingMoney,
        Setup,
        Stock,
        Sales,
        Rent,
        Marketing,
        Wages,
        Storage,
        Repairs,
        Fine,
        Tax,
        Upgrade,
        SavingsDeposit,
        SavingsWithdrawal,
        Installment,
        LeaseRent,
        PartnerCapital,
        PartnerShare,
        Charity,
        Zakat,
        FamilyLoan,
        BankLoan,
        OwnerPay,
    }

    [Serializable]
    public sealed class LedgerEntry
    {
        public int Day;
        public int Hour;
        public LedgerCategory Category;
        /// <summary>Positive is money in, negative is money out.</summary>
        public int Amount;
        public string Note;
    }

    /// <summary>
    /// The business account. Every coin in or out is written down, so the review
    /// screen (and the AI mentor later) can explain where money went.
    /// The personal wallet is kept apart in <see cref="GameState.Wallet"/>;
    /// savings at the bank live in <see cref="BankState"/>.
    /// </summary>
    [Serializable]
    public sealed class Ledger
    {
        public List<LedgerEntry> Entries = new List<LedgerEntry>();

        public int Balance
        {
            get
            {
                int sum = 0;
                foreach (var e in Entries) sum += e.Amount;
                return sum;
            }
        }

        public void Add(int day, int hour, LedgerCategory category, int amount, string note = null)
        {
            Entries.Add(new LedgerEntry { Day = day, Hour = hour, Category = category, Amount = amount, Note = note });
        }

        public int Total(int day, LedgerCategory category)
        {
            int sum = 0;
            foreach (var e in Entries)
                if (e.Day == day && e.Category == category) sum += e.Amount;
            return sum;
        }
    }
}
