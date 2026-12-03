using System;
using System.Collections.Generic;

namespace Vetanova.Economy
{
    /// <summary>
    /// Every tunable number of the juice stand economy lives here, as plain data.
    /// The plan asks for parameters "stored as data" so the game can be balanced
    /// without code changes; step 3 can load this from JSON or a server instead of
    /// using <see cref="CreateDefault"/>.
    /// </summary>
    [Serializable]
    public sealed class EconomyConfig
    {
        // Money
        public int StartingCoins = 120;
        public int StandSetupCost = 50;      // one-off, paid the first time the stand opens
        public int CostPerCup = 1;           // lemons, sugar, cup
        public int RentPerDay = 2;
        public int PromoteCost = 5;
        public float PromoteTrafficBoost = 0.35f; // +35% passers-by for the rest of the day
        public int RestockCups = 10;           // cups made by one "Restock" tap

        // Price limits shown on the Plan screen
        public int MinPrice = 1;
        public int MaxPrice = 10;
        public int DefaultPrice = 3;

        // Cup limits shown on the Plan screen
        public int MinCups = 0;
        public int MaxCups = 80;
        public int CupStep = 5;
        public int DefaultCups = 30;

        // Customers
        /// <summary>The price most customers call "fair", in coins. Drives the Plan screen hint.</summary>
        public float FairPrice = 3f;
        /// <summary>The most an average customer would pay, in coins. Each customer's limit varies around it.</summary>
        public float AverageWillingness = 3.7f;
        /// <summary>Spread of customers' limits around the average (0.8 = up to ±80%).</summary>
        public float WillingnessSpread = 0.8f;
        /// <summary>A buyer whose price is at most this share of their limit is "happy"; otherwise "okay".</summary>
        public float HappyPriceRatio = 0.85f;

        // Time: a day is split into hourly ticks, as in the plan's tick model.
        public int OpeningHour = 8;
        public int ClosingHour = 18;

        // Reputation (0..1) nudges tomorrow's traffic up or down.
        public float StartingReputation = 0.5f;
        public float ReputationTrafficEffect = 0.3f; // at reputation 1, +15%; at 0, -15%
        public float ReputationLearnRate = 0.35f;

        // Weather
        public List<WeatherConfig> Weather = new List<WeatherConfig>();

        // Places the stand can be put
        public List<LocationConfig> Locations = new List<LocationConfig>();

        public int HoursPerDay => ClosingHour - OpeningHour;

        public LocationConfig GetLocation(string id)
        {
            foreach (var l in Locations) if (l.Id == id) return l;
            throw new ArgumentException("Unknown location: " + id);
        }

        public static EconomyConfig CreateDefault()
        {
            var c = new EconomyConfig();

            c.Locations.Add(new LocationConfig
            {
                Id = LocationIds.Park,
                NameKey = "location.park",
                // Passers-by per hour from 8:00 to 17:00. Park is busiest in the afternoon.
                HourlyTraffic = new[] { 3, 4, 5, 6, 7, 7, 8, 8, 7, 5 },
                Thirst = 0.60f,
                PriceSensitivity = 1.0f,
            });
            c.Locations.Add(new LocationConfig
            {
                Id = LocationIds.SchoolStreet,
                NameKey = "location.school",
                // Peaks in the morning and when school lets out at 14:00.
                HourlyTraffic = new[] { 9, 4, 3, 3, 4, 4, 11, 8, 4, 2 },
                Thirst = 0.55f,
                PriceSensitivity = 1.25f, // students have less pocket money
            });

            c.Weather.Add(new WeatherConfig { Id = WeatherIds.Sunny, NameKey = "weather.sunny", Chance = 0.5f, ThirstMultiplier = 1.15f, TrafficMultiplier = 1f });
            c.Weather.Add(new WeatherConfig { Id = WeatherIds.Cloudy, NameKey = "weather.cloudy", Chance = 0.3f, ThirstMultiplier = 0.9f, TrafficMultiplier = 1f });
            c.Weather.Add(new WeatherConfig { Id = WeatherIds.AfternoonRain, NameKey = "weather.rain", Chance = 0.2f, ThirstMultiplier = 0.9f, TrafficMultiplier = 1f, RainStartHour = 14, RainTrafficMultiplier = 0.35f });
            return c;
        }
    }

    public static class LocationIds
    {
        public const string Park = "park";
        public const string SchoolStreet = "school";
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
        /// <summary>Chance a passer-by wants a juice at all (before weather).</summary>
        public float Thirst;
        /// <summary>Above 1, customers here accept lower prices.</summary>
        public float PriceSensitivity = 1f;
    }

    [Serializable]
    public sealed class WeatherConfig
    {
        public string Id;
        public string NameKey;
        public float Chance;
        public float ThirstMultiplier = 1f;
        public float TrafficMultiplier = 1f;
        /// <summary>-1 for no rain. Otherwise the hour rain begins.</summary>
        public int RainStartHour = -1;
        public float RainTrafficMultiplier = 1f;

        public bool HasRain => RainStartHour >= 0;
    }
}
