using System;
using System.Collections.Generic;

namespace Vetanova.Economy
{
    public static class EventIds
    {
        public const string Heatwave = "heatwave";
        public const string Festival = "festival";
        public const string SupplierHike = "supplier";
        public const string ViralReview = "viral";
        public const string Breakdown = "breakdown";
        public const string NewShop = "newshop";
        public const string PowerCut = "powercut";
        public const string Sandstorm = "sandstorm";
        public const string Holiday = "holiday";
        public const string Inspection = "inspection";
    }

    /// <summary>One random event. Multipliers of 1 and changes of 0 mean "no effect".</summary>
    [Serializable]
    public sealed class EventConfig
    {
        public string Id;
        public string NameKey;
        /// <summary>Base chance per day (before the age band multiplier).</summary>
        public float Chance;
        /// <summary>How many days it lasts, counting the first.</summary>
        public int Days = 1;
        /// <summary>Bad events are softened by the age band's severity and gentle mode.</summary>
        public bool Negative;
        public float TrafficMultiplier = 1f;
        /// <summary>Need multiplier per business (Share is the multiplier here).</summary>
        public List<BusinessNeed> NeedEffects = new List<BusinessNeed>();
        public float UnitCostMultiplier = 1f;
        /// <summary>Added to reputation at the start of the day (viral review) or after an inspection.</summary>
        public float ReputationChange;
        /// <summary>Repair bill as a share of the business's setup cost.</summary>
        public float RepairShareOfSetup;
        /// <summary>Closed hours [from, to). -1 = never closed.</summary>
        public int ClosedFromHour = -1;
        public int ClosedToHour = -1;
        /// <summary>Only businesses that need power close (bakery, car wash).</summary>
        public bool OnlyIfNeedsPower;
        /// <summary>Inspection: fine if reputation is under 0.5.</summary>
        public int InspectionFine;
    }

    /// <summary>An event that started on StartDay and lasts until EndDay (inclusive). Saved with the game.</summary>
    [Serializable]
    public sealed class ActiveEvent
    {
        public string EventId;
        public int StartDay;
        public int EndDay;
    }

    /// <summary>
    /// At most one event runs at a time. When none is running, each day after
    /// <see cref="EconomyConfig.EventFreeDays"/> rolls once:
    ///   chance(e) = e.Chance × band.EventChanceMultiplier × (e.Negative and gentle mode ? 0.5 : 1)
    /// The roll uses its own seed, so it never changes the weather or the customers.
    /// Events are announced in the morning, like the weather forecast.
    /// </summary>
    public static class EventRules
    {
        private const int Salt = 0x5EED0E7;

        public static List<EventConfig> Today(EconomyConfig config, GameState state)
        {
            var list = new List<EventConfig>();
            bool running = false;
            foreach (var a in state.ActiveEvents)
            {
                if (a.StartDay <= state.Day && state.Day <= a.EndDay)
                {
                    running = true;
                    var e = config.GetEvent(a.EventId);
                    if (e != null) list.Add(e);
                }
            }
            if (running) return list;
            var rolled = Roll(config, state);
            if (rolled != null) list.Add(rolled);
            return list;
        }

        public static EventConfig Roll(EconomyConfig config, GameState state)
        {
            if (state.Day <= config.EventFreeDays) return null;
            var band = config.GetBand(state.Band);
            var rng = new SeededRandom(state.SeedForDay(state.Day) ^ Salt);
            float roll = rng.NextFloat();
            float acc = 0f;
            foreach (var e in config.Events)
            {
                float chance = e.Chance * band.EventChanceMultiplier;
                if (e.Negative && state.Parent.GentleMode) chance *= 0.5f;
                acc += chance;
                if (roll < acc) return e;
            }
            return null;
        }

        /// <summary>Records today's newly rolled event so it keeps running on the next days.</summary>
        public static List<EventConfig> Commit(EconomyConfig config, GameState state)
        {
            var today = Today(config, state);
            foreach (var e in today)
            {
                bool known = false;
                foreach (var a in state.ActiveEvents)
                    if (a.EventId == e.Id && a.StartDay <= state.Day && state.Day <= a.EndDay) known = true;
                if (!known) state.ActiveEvents.Add(new ActiveEvent { EventId = e.Id, StartDay = state.Day, EndDay = state.Day + Math.Max(1, e.Days) - 1 });
            }
            state.ActiveEvents.RemoveAll(a => a.EndDay < state.Day);
            return today;
        }

        /// <summary>1 for full strength; Explorers 0.5; gentle mode halves it again.</summary>
        public static float Severity(EconomyConfig config, GameState state)
        {
            float s = config.GetBand(state.Band).NegativeSeverity;
            if (state.Parent.GentleMode) s *= 0.5f;
            return s;
        }

        /// <summary>A bad event's multiplier moved toward 1 by the severity: 1 + (m − 1) × severity.</summary>
        public static float Scaled(EventConfig e, float multiplier, float severity) =>
            e.Negative ? 1f + (multiplier - 1f) * severity : multiplier;

        public static float TrafficMultiplier(List<EventConfig> events, float severity)
        {
            float m = 1f;
            foreach (var e in events) m *= Scaled(e, e.TrafficMultiplier, severity);
            return m;
        }

        public static float NeedMultiplier(List<EventConfig> events, string businessId, float severity)
        {
            float m = 1f;
            foreach (var e in events)
                foreach (var n in e.NeedEffects)
                    if (n.BusinessId == businessId) m *= Scaled(e, n.Share, severity);
            return m;
        }

        public static float UnitCostMultiplier(List<EventConfig> events, float severity)
        {
            float m = 1f;
            foreach (var e in events) m *= Scaled(e, e.UnitCostMultiplier, severity);
            return m;
        }

        public static bool IsClosed(List<EventConfig> events, BusinessConfig b, int hour)
        {
            foreach (var e in events)
            {
                if (e.ClosedFromHour < 0) continue;
                if (e.OnlyIfNeedsPower && !b.NeedsPower) continue;
                if (hour >= e.ClosedFromHour && hour < e.ClosedToHour) return true;
            }
            return false;
        }

        public static bool Has(List<EventConfig> events, string id)
        {
            foreach (var e in events) if (e.Id == id) return true;
            return false;
        }
    }
}
