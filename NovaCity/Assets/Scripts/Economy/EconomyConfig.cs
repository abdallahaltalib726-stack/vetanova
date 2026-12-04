using System;
using System.Collections.Generic;

namespace Vetanova.Economy
{
    /// <summary>
    /// Every tunable number of the economy lives here, as plain data. The plan asks
    /// for parameters "stored as data" so the game can be balanced without code
    /// changes; a server can load this from JSON instead of using
    /// <see cref="CreateDefault"/>. The readable rules (with every formula) are in
    /// the "Economy simulator rules" page in Notion; numbers here must match it.
    /// </summary>
    [Serializable]
    public sealed class EconomyConfig
    {
        // ---------- Money ----------
        /// <summary>Starting coins when no age band is given (Explorers).</summary>
        public int StartingCoins = 120;
        public int MinPrice = 1;
        public float PromoteTrafficBoost = 0.35f; // +35% passers-by for the rest of the day

        // ---------- Customers ----------
        /// <summary>Spread of customers' limits around the average (0.8 = up to ±80%).</summary>
        public float WillingnessSpread = 0.8f;
        /// <summary>A buyer whose price is at most this share of their limit is "happy"; otherwise "okay".</summary>
        public float HappyPriceRatio = 0.85f;
        /// <summary>Random swing of hourly traffic (0.3 = up to ±30%).</summary>
        public float TrafficNoise = 0.3f;

        // ---------- Time ----------
        // A day is split into hourly ticks, as in the plan's tick model.
        public int OpeningHour = 8;
        public int ClosingHour = 18;
        /// <summary>Bank, tax and partner settlements happen at the end of every Nth day.</summary>
        public int DaysPerWeek = 7;
        /// <summary>No random events in the first days, so new players learn the basics first.</summary>
        public int EventFreeDays = 3;

        // ---------- Reputation (0..1) ----------
        public float StartingReputation = 0.5f;
        public float ReputationTrafficEffect = 0.3f; // at reputation 1, +15%; at 0, -15%
        public float ReputationLearnRate = 0.35f;

        public List<WeatherConfig> Weather = new List<WeatherConfig>();
        public List<LocationConfig> Locations = new List<LocationConfig>();
        public List<BusinessConfig> Businesses = new List<BusinessConfig>();
        public List<CustomerPersona> Personas = new List<CustomerPersona>();
        public List<CompetitorConfig> Competitors = new List<CompetitorConfig>();
        public List<EventConfig> Events = new List<EventConfig>();
        public List<AgeBandConfig> AgeBands = new List<AgeBandConfig>();
        public ProgressionConfig Progression = new ProgressionConfig();
        public BankConfig Bank = new BankConfig();
        public TaxConfig Tax = new TaxConfig();

        public int HoursPerDay => ClosingHour - OpeningHour;

        // ---------- Juice stand shortcuts ----------
        // The prototype screens only know the juice stand; these read its numbers.
        public BusinessConfig Juice => GetBusiness(BusinessIds.JuiceStand);
        public int StandSetupCost => Juice.SetupCost;
        public int CostPerCup => Juice.UnitCost;
        public float FairPrice => Juice.FairPrice;
        public float AverageWillingness => Juice.AverageWillingness;
        public int MaxPrice => Juice.MaxPrice;
        public int DefaultPrice => Juice.DefaultPrice;
        public int MinCups => 0;
        public int MaxCups => Juice.MaxUnits;
        public int CupStep => Juice.UnitStep;
        public int DefaultCups => Juice.DefaultUnits;
        public int RestockCups => Juice.RestockUnits;
        public int PromoteCost => Juice.PromoteCost;

        public LocationConfig GetLocation(string id)
        {
            foreach (var l in Locations) if (l.Id == id) return l;
            throw new ArgumentException("Unknown location: " + id);
        }

        public BusinessConfig GetBusiness(string id)
        {
            foreach (var b in Businesses) if (b.Id == id) return b;
            throw new ArgumentException("Unknown business: " + id);
        }

        public AgeBandConfig GetBand(AgeBand band)
        {
            foreach (var b in AgeBands) if (b.Band == band) return b;
            throw new ArgumentException("Unknown age band: " + band);
        }

        public EventConfig GetEvent(string id)
        {
            foreach (var e in Events) if (e.Id == id) return e;
            return null;
        }

        public CompetitorConfig GetCompetitor(string id)
        {
            foreach (var c in Competitors) if (c.Id == id) return c;
            return null;
        }

        public static EconomyConfig CreateDefault()
        {
            var c = new EconomyConfig();
            AddLocations(c);
            AddWeather(c);
            AddBusinesses(c);
            AddPersonas(c);
            AddCompetitors(c);
            AddEvents(c);
            AddAgeBands(c);
            return c;
        }

        // Hourly traffic arrays cover 8:00 .. 17:00 (10 opening hours).
        private static void AddLocations(EconomyConfig c)
        {
            c.Locations.Add(new LocationConfig
            {
                Id = LocationIds.Park,
                NameKey = "location.park",
                HourlyTraffic = new[] { 3, 4, 5, 6, 7, 7, 8, 8, 7, 5 },   // busiest in the afternoon
                Rent = 2,
                PriceSensitivity = 1.0f,
                Need = Needs(juice: 0.60f, bakery: 0.30f, toys: 0.12f, carWash: 0.05f),
            });
            c.Locations.Add(new LocationConfig
            {
                Id = LocationIds.SchoolStreet,
                NameKey = "location.school",
                HourlyTraffic = new[] { 9, 4, 3, 3, 4, 4, 11, 8, 4, 2 },  // 8:00 and 14:00 rushes
                Rent = 2,
                PriceSensitivity = 1.25f, // students have less pocket money
                Need = Needs(juice: 0.55f, bakery: 0.40f, toys: 0.10f, carWash: 0.05f),
            });
            c.Locations.Add(new LocationConfig
            {
                Id = LocationIds.Market,
                NameKey = "location.market",
                HourlyTraffic = new[] { 6, 8, 10, 11, 12, 10, 9, 10, 12, 11 }, // the souq is busy all day
                Rent = 6,
                PriceSensitivity = 0.95f,
                Need = Needs(juice: 0.45f, bakery: 0.50f, toys: 0.20f, carWash: 0.12f),
            });
            c.Locations.Add(new LocationConfig
            {
                Id = LocationIds.Residential,
                NameKey = "location.residential",
                HourlyTraffic = new[] { 5, 3, 3, 4, 4, 4, 5, 6, 8, 9 },   // families come home in the evening
                Rent = 3,
                PriceSensitivity = 1.0f,
                Need = Needs(juice: 0.35f, bakery: 0.45f, toys: 0.10f, carWash: 0.30f),
            });
        }

        private static List<BusinessNeed> Needs(float juice, float bakery, float toys, float carWash) => new List<BusinessNeed>
        {
            new BusinessNeed { BusinessId = BusinessIds.JuiceStand, Share = juice },
            new BusinessNeed { BusinessId = BusinessIds.Bakery, Share = bakery },
            new BusinessNeed { BusinessId = BusinessIds.ToyShop, Share = toys },
            new BusinessNeed { BusinessId = BusinessIds.CarWash, Share = carWash },
        };

        private static void AddWeather(EconomyConfig c)
        {
            c.Weather.Add(new WeatherConfig { Id = WeatherIds.Sunny, NameKey = "weather.sunny", Chance = 0.5f, ThirstMultiplier = 1.15f, TrafficMultiplier = 1f });
            c.Weather.Add(new WeatherConfig { Id = WeatherIds.Cloudy, NameKey = "weather.cloudy", Chance = 0.3f, ThirstMultiplier = 0.9f, TrafficMultiplier = 1f });
            c.Weather.Add(new WeatherConfig { Id = WeatherIds.AfternoonRain, NameKey = "weather.rain", Chance = 0.2f, ThirstMultiplier = 0.9f, TrafficMultiplier = 1f, RainStartHour = 14, RainTrafficMultiplier = 0.35f });
        }

        private static void AddBusinesses(EconomyConfig c)
        {
            c.Businesses.Add(new BusinessConfig
            {
                Id = BusinessIds.JuiceStand, NameKey = "business.juice", UnitKey = "unit.cup",
                UnlockLevel = 1, Mode = StockMode.Prepared,
                SetupCost = 50, UnitCost = 1, PremiumUnitCost = 2,
                FairPrice = 3f, AverageWillingness = 3.7f, DefaultPrice = 3, MaxPrice = 10,
                DefaultUnits = 30, MaxUnits = 80, UnitStep = 5, RestockUnits = 10,
                CarryOverShare = 0f,                 // fresh juice spoils overnight
                ServeCapacityPerHour = 14, HelperWage = 6, HelperCapacity = 8,
                PromoteCost = 5, WeatherSensitivity = 1f,
                Upgrade = new UpgradeConfig { Id = "upgrade.juicer", Cost = 80, QualityBonus = 0.15f, CapacityBonus = 6 },
                DefaultLocation = LocationIds.Park,
            });
            c.Businesses.Add(new BusinessConfig
            {
                Id = BusinessIds.Bakery, NameKey = "business.bakery", UnitKey = "unit.bread",
                UnlockLevel = 2, Mode = StockMode.Prepared,
                SetupCost = 120, UnitCost = 2, PremiumUnitCost = 3,
                FairPrice = 5f, AverageWillingness = 6f, DefaultPrice = 5, MaxPrice = 15,
                DefaultUnits = 40, MaxUnits = 120, UnitStep = 5, RestockUnits = 10,
                CarryOverShare = 0.5f,               // half the leftovers sell as day-old bread
                ServeCapacityPerHour = 12, HelperWage = 10, HelperCapacity = 8,
                PromoteCost = 8, WeatherSensitivity = 0f,
                NeedsPower = true,
                Upgrade = new UpgradeConfig { Id = "upgrade.oven", Cost = 200, QualityBonus = 0.15f, MaxUnitsBonus = 30 },
                DefaultLocation = LocationIds.Market,
            });
            c.Businesses.Add(new BusinessConfig
            {
                Id = BusinessIds.ToyShop, NameKey = "business.toys", UnitKey = "unit.toy",
                UnlockLevel = 3, Mode = StockMode.Prepared,
                SetupCost = 250, UnitCost = 5, PremiumUnitCost = 8,
                FairPrice = 12f, AverageWillingness = 14f, DefaultPrice = 12, MaxPrice = 40,
                DefaultUnits = 25, MaxUnits = 80, UnitStep = 5, RestockUnits = 5,
                CarryOverShare = 1f,                 // toys keep, but tie up money
                StoragePerTenUnits = 1,              // 1 coin per 10 toys stored overnight
                ServeCapacityPerHour = 8, HelperWage = 10, HelperCapacity = 6,
                PromoteCost = 10, WeatherSensitivity = 0f,
                Upgrade = new UpgradeConfig { Id = "upgrade.shelves", Cost = 150, TrafficBonus = 0.15f },
                DefaultLocation = LocationIds.Market,
            });
            c.Businesses.Add(new BusinessConfig
            {
                Id = BusinessIds.CarWash, NameKey = "business.carwash", UnitKey = "unit.wash",
                UnlockLevel = 4, Mode = StockMode.Service,
                SetupCost = 180, UnitCost = 2, PremiumUnitCost = 3, // soap and water per wash
                FairPrice = 10f, AverageWillingness = 12f, DefaultPrice = 10, MaxPrice = 25,
                DefaultUnits = 0, MaxUnits = 0, UnitStep = 0, RestockUnits = 0,
                CarryOverShare = 0f,
                ServeCapacityPerHour = 3, HelperWage = 10, HelperCapacity = 2,
                PromoteCost = 8, WeatherSensitivity = 0f,
                NeedsPower = true, RainNeedMultiplier = 0.2f, AfterMessNeedMultiplier = 1.6f,
                Upgrade = new UpgradeConfig { Id = "upgrade.pressure", Cost = 160, QualityBonus = 0.1f, CapacityBonus = 2 },
                DefaultLocation = LocationIds.Residential,
            });
        }

        private static void AddPersonas(EconomyConfig c)
        {
            // Weighted average PriceMultiplier = 1.0, so the business's AverageWillingness stays the average.
            c.Personas.Add(new CustomerPersona { Id = PersonaIds.Bargain, Share = 0.30f, PriceMultiplier = 0.80f, QualityWeight = 0.3f });
            c.Personas.Add(new CustomerPersona { Id = PersonaIds.Regular, Share = 0.45f, PriceMultiplier = 1.00f, QualityWeight = 1.0f });
            c.Personas.Add(new CustomerPersona { Id = PersonaIds.Quality, Share = 0.15f, PriceMultiplier = 1.30f, QualityWeight = 2.0f });
            c.Personas.Add(new CustomerPersona { Id = PersonaIds.Loyal, Share = 0.10f, PriceMultiplier = 1.15f, QualityWeight = 1.0f, LoyaltyBonus = 0.10f });
        }

        private static void AddCompetitors(EconomyConfig c)
        {
            c.Competitors.Add(new CompetitorConfig { Id = CompetitorIds.Cheap, NameKey = "competitor.cheap", Personality = CompetitorPersonality.Cheap, Quality = 0.35f, Reputation = 0.5f });
            c.Competitors.Add(new CompetitorConfig { Id = CompetitorIds.Premium, NameKey = "competitor.premium", Personality = CompetitorPersonality.Premium, Quality = 0.8f, Reputation = 0.6f });
            c.Competitors.Add(new CompetitorConfig { Id = CompetitorIds.Copycat, NameKey = "competitor.copycat", Personality = CompetitorPersonality.Copycat, Quality = 0.5f, Reputation = 0.45f });
        }

        private static void AddEvents(EconomyConfig c)
        {
            c.Events.Add(new EventConfig { Id = EventIds.Heatwave, NameKey = "event.heatwave", Chance = 0.05f, Days = 2, TrafficMultiplier = 0.9f,
                NeedEffects = { new BusinessNeed { BusinessId = BusinessIds.JuiceStand, Share = 1.4f }, new BusinessNeed { BusinessId = BusinessIds.CarWash, Share = 0.9f } } });
            c.Events.Add(new EventConfig { Id = EventIds.Festival, NameKey = "event.festival", Chance = 0.04f, Days = 1, TrafficMultiplier = 1.6f });
            c.Events.Add(new EventConfig { Id = EventIds.SupplierHike, NameKey = "event.supplier", Chance = 0.04f, Days = 3, Negative = true, UnitCostMultiplier = 1.5f });
            c.Events.Add(new EventConfig { Id = EventIds.ViralReview, NameKey = "event.viral", Chance = 0.03f, Days = 1, ReputationChange = 0.08f });
            c.Events.Add(new EventConfig { Id = EventIds.Breakdown, NameKey = "event.breakdown", Chance = 0.03f, Days = 1, Negative = true, RepairShareOfSetup = 0.15f, ClosedFromHour = 8, ClosedToHour = 10 });
            c.Events.Add(new EventConfig { Id = EventIds.NewShop, NameKey = "event.newshop", Chance = 0.03f, Days = 3, Negative = true, TrafficMultiplier = 0.85f });
            c.Events.Add(new EventConfig { Id = EventIds.PowerCut, NameKey = "event.powercut", Chance = 0.03f, Days = 1, Negative = true, ClosedFromHour = 12, ClosedToHour = 15, OnlyIfNeedsPower = true });
            c.Events.Add(new EventConfig { Id = EventIds.Sandstorm, NameKey = "event.sandstorm", Chance = 0.03f, Days = 1, Negative = true, TrafficMultiplier = 0.4f });
            c.Events.Add(new EventConfig { Id = EventIds.Holiday, NameKey = "event.holiday", Chance = 0.04f, Days = 2, TrafficMultiplier = 1.2f,
                NeedEffects = { new BusinessNeed { BusinessId = BusinessIds.ToyShop, Share = 1.8f }, new BusinessNeed { BusinessId = BusinessIds.Bakery, Share = 1.2f } } });
            c.Events.Add(new EventConfig { Id = EventIds.Inspection, NameKey = "event.inspection", Chance = 0.04f, Days = 1, InspectionFine = 5, ReputationChange = 0.03f });
        }

        private static void AddAgeBands(EconomyConfig c)
        {
            c.AgeBands.Add(new AgeBandConfig
            {
                Band = AgeBand.Explorers, MinAge = 7, MaxAge = 10, StartingCoins = 120,
                EventChanceMultiplier = 0.5f, NegativeSeverity = 0.5f, CompetitorPresence = 0.2f,
                Competitors = { new CompetitorEntry { CompetitorId = CompetitorIds.Cheap, FromDay = 4 } },
                FinancingCap = 150, CanHireHelper = false, CanUseMusharakah = false, CanUseIjarah = false,
                CanSeeConventionalBank = false, PaysTax = false, ShowsFairPrice = false, CanRunSurvey = false,
            });
            c.AgeBands.Add(new AgeBandConfig
            {
                Band = AgeBand.Builders, MinAge = 11, MaxAge = 13, StartingCoins = 150,
                EventChanceMultiplier = 1f, NegativeSeverity = 1f, CompetitorPresence = 0.3f,
                Competitors = { new CompetitorEntry { CompetitorId = CompetitorIds.Cheap, FromDay = 3 }, new CompetitorEntry { CompetitorId = CompetitorIds.Premium, FromDay = 6 } },
                FinancingCap = 400, CanHireHelper = true, CanUseMusharakah = true, CanUseIjarah = true,
                CanSeeConventionalBank = false, PaysTax = false, ShowsFairPrice = true, CanRunSurvey = true,
            });
            c.AgeBands.Add(new AgeBandConfig
            {
                Band = AgeBand.Founders, MinAge = 14, MaxAge = 17, StartingCoins = 200,
                EventChanceMultiplier = 1.25f, NegativeSeverity = 1f, CompetitorPresence = 0.4f,
                Competitors = { new CompetitorEntry { CompetitorId = CompetitorIds.Cheap, FromDay = 3 }, new CompetitorEntry { CompetitorId = CompetitorIds.Copycat, FromDay = 5 }, new CompetitorEntry { CompetitorId = CompetitorIds.Premium, FromDay = 6 } },
                FinancingCap = 1000, CanHireHelper = true, CanUseMusharakah = true, CanUseIjarah = true,
                CanSeeConventionalBank = true, PaysTax = true, ShowsFairPrice = true, CanRunSurvey = true,
            });
        }
    }

    public static class LocationIds
    {
        public const string Park = "park";
        public const string SchoolStreet = "school";
        public const string Market = "market";
        public const string Residential = "residential";
    }

    public static class WeatherIds
    {
        public const string Sunny = "sunny";
        public const string Cloudy = "cloudy";
        public const string AfternoonRain = "rain";
    }

    [Serializable]
    public sealed class LocationConfig
    {
        public string Id;
        public string NameKey;
        /// <summary>Average passers-by for each opening hour. Must have <see cref="EconomyConfig.HoursPerDay"/> entries.</summary>
        public int[] HourlyTraffic;
        /// <summary>Coins per day the business is open here.</summary>
        public int Rent = 2;
        /// <summary>Above 1, customers here accept lower prices.</summary>
        public float PriceSensitivity = 1f;
        /// <summary>For each business: chance a passer-by wants what it sells (before weather and events).</summary>
        public List<BusinessNeed> Need = new List<BusinessNeed>();

        public float NeedFor(string businessId)
        {
            foreach (var n in Need) if (n.BusinessId == businessId) return n.Share;
            return 0f;
        }
    }

    [Serializable]
    public sealed class BusinessNeed
    {
        public string BusinessId;
        /// <summary>A share (0..1) in a location, or a multiplier in an event.</summary>
        public float Share;
    }

    [Serializable]
    public sealed class WeatherConfig
    {
        public string Id;
        public string NameKey;
        public float Chance;
        /// <summary>Need multiplier for weather-sensitive businesses (the juice stand).</summary>
        public float ThirstMultiplier = 1f;
        public float TrafficMultiplier = 1f;
        /// <summary>-1 for no rain. Otherwise the hour rain begins.</summary>
        public int RainStartHour = -1;
        public float RainTrafficMultiplier = 1f;

        public bool HasRain => RainStartHour >= 0;
    }
}
