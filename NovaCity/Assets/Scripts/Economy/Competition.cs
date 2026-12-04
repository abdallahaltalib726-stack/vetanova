using System;
using System.Collections.Generic;

namespace Vetanova.Economy
{
    public static class CompetitorIds
    {
        public const string Cheap = "cheap";
        public const string Premium = "premium";
        public const string Copycat = "copycat";
    }

    public enum CompetitorPersonality
    {
        /// <summary>Always undercuts: fair price minus 20% (at least 1), never below unit cost + 1. Matches you if you go lower.</summary>
        Cheap,
        /// <summary>Fair price × 1.5 (rounded up), high quality. Never changes.</summary>
        Premium,
        /// <summary>Copies your price and quality from your last open day (quality 0.1 lower).</summary>
        Copycat,
    }

    [Serializable]
    public sealed class CompetitorConfig
    {
        public string Id;
        public string NameKey;
        public CompetitorPersonality Personality;
        public float Quality = 0.5f;
        public float Reputation = 0.5f;
    }

    /// <summary>Which competitor shows up from which day, per age band.</summary>
    [Serializable]
    public sealed class CompetitorEntry
    {
        public string CompetitorId;
        public int FromDay;
    }

    /// <summary>A competitor's offer for one day: the same kind of shop near the player's.</summary>
    public struct CompetitorOffer
    {
        public string Id;
        public int Price;
        public float Quality;
        public float Reputation;
        /// <summary>Chance an interested customer also looks at this shop (age band setting).</summary>
        public float Presence;
    }

    public static class CompetitorRules
    {
        /// <summary>Competitors open today next to the player's business, with their prices.</summary>
        public static List<CompetitorOffer> OffersFor(EconomyConfig config, GameState state, BusinessConfig business)
        {
            var offers = new List<CompetitorOffer>();
            var band = config.GetBand(state.Band);
            var mine = state.GetBusiness(business.Id);
            foreach (var entry in band.Competitors)
            {
                if (state.Day < entry.FromDay) continue;
                var comp = config.GetCompetitor(entry.CompetitorId);
                if (comp == null) continue;
                // The copycat needs something to copy.
                if (comp.Personality == CompetitorPersonality.Copycat && mine.DaysOpen == 0) continue;
                offers.Add(new CompetitorOffer
                {
                    Id = comp.Id,
                    Price = PriceFor(comp, business, mine),
                    Quality = QualityFor(comp, mine),
                    Reputation = comp.Reputation,
                    Presence = band.CompetitorPresence,
                });
            }
            return offers;
        }

        public static int PriceFor(CompetitorConfig comp, BusinessConfig b, BusinessState mine)
        {
            int floor = b.UnitCost + 1;
            switch (comp.Personality)
            {
                case CompetitorPersonality.Cheap:
                {
                    int cut = Math.Max(1, Money.Round(0.2f * b.FairPrice));
                    int price = Money.Round(b.FairPrice) - cut;
                    if (mine.DaysOpen > 0 && mine.LastPrice > 0 && mine.LastPrice < price) price = mine.LastPrice;
                    return Math.Max(floor, price);
                }
                case CompetitorPersonality.Premium:
                    return Money.Up(b.FairPrice * 1.5f);
                default: // Copycat
                    return Math.Max(floor, mine.LastPrice > 0 ? mine.LastPrice : Money.Round(b.FairPrice));
            }
        }

        public static float QualityFor(CompetitorConfig comp, BusinessState mine)
        {
            if (comp.Personality == CompetitorPersonality.Copycat)
                return Math.Max(0.3f, mine.LastQuality - 0.1f);
            return comp.Quality;
        }
    }
}
