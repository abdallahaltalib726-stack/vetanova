using System;
using System.Collections.Generic;

namespace Vetanova.Economy
{
    /// <summary>
    /// Runs one trading day for the juice stand, one in-game hour (tick) at a time.
    /// Pure logic, no Unity: the scene calls <see cref="Tick"/> on a timer and
    /// animates the returned visits; tests call <see cref="RunToEnd"/>.
    ///
    /// Customer model (deliberately simple, step 3 will refine it):
    ///   passers-by per hour = location traffic x weather x reputation x promotion (randomised ±30%)
    ///   each passer-by is thirsty with chance (location thirst x weather)
    ///   each thirsty customer has a price limit around AverageWillingness
    ///   price above limit -> walks away; no cups -> missed sale; otherwise buys.
    /// </summary>
    public sealed class DaySimulation
    {
        private readonly EconomyConfig _config;
        private readonly GameState _state;
        private readonly LocationConfig _location;
        private readonly SeededRandom _rng;
        private readonly DayResult _result;
        private readonly List<CustomerVisit> _visits = new List<CustomerVisit>();
        private readonly List<CustomerVisit> _pending = new List<CustomerVisit>();
        private int _nextVisitId = 1;

        private int _hourIndex;     // 0 .. HoursPerDay
        private float _promotion;   // extra traffic share
        private bool _finished;

        public WeatherConfig Weather { get; }
        public int Price { get; private set; }
        public int CupsLeft { get; private set; }
        public int Day => _result.Day;
        public DayResult Result => _result;
        /// <summary>Customers served so far, in the order they were served.</summary>
        public IReadOnlyList<CustomerVisit> Visits => _visits;
        public bool IsFinished => _finished;
        /// <summary>True while there are hours left to generate customers for.</summary>
        public bool IsOpen => !_finished && _hourIndex < _config.HoursPerDay;
        /// <summary>The clock hour the next tick will simulate (e.g. 8 for 8:00 to 9:00).</summary>
        public int CurrentHour => _config.OpeningHour + _hourIndex;
        public float DayProgress => (float)_hourIndex / _config.HoursPerDay;
        public bool IsRainingAt(int hour) => Weather.HasRain && hour >= Weather.RainStartHour;
        public int CoinsNow => _state.Coins;

        /// <summary>
        /// Opens the stand: pays setup (first day only) and the stock for the planned cups.
        /// Throws if the plan is not affordable; check <see cref="PlanRules.Preview"/> first.
        /// </summary>
        public DaySimulation(EconomyConfig config, GameState state, DayPlan plan)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _state = state ?? throw new ArgumentNullException(nameof(state));
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            plan = PlanRules.Clamp(config, plan);

            var costs = PlanRules.Preview(config, state, plan);
            if (!costs.Affordable)
                throw new InvalidOperationException("Not enough coins for this plan.");

            _location = config.GetLocation(plan.LocationId);
            _rng = new SeededRandom(state.SeedForDay(state.Day));
            Weather = PickWeather(config, _rng);

            Price = plan.Price;
            CupsLeft = plan.Cups;
            _result = new DayResult
            {
                Day = state.Day,
                LocationId = plan.LocationId,
                WeatherId = Weather.Id,
                StartPrice = plan.Price,
                EndPrice = plan.Price,
                CupsMade = plan.Cups,
                StockCost = costs.StockCost,
                SetupCost = costs.SetupCost,
                ReputationBefore = state.Reputation,
            };

            int hour = config.OpeningHour;
            if (costs.SetupCost > 0)
            {
                state.Ledger.Add(state.Day, hour, LedgerCategory.Setup, -costs.SetupCost, "stand setup");
                state.StandBuilt = true;
            }
            if (costs.StockCost > 0)
                state.Ledger.Add(state.Day, hour, LedgerCategory.Stock, -costs.StockCost, plan.Cups + " cups");

            state.LastPlan = plan.Clone();
        }

        /// <summary>Weather is decided from the day's seed, so the Plan screen can show a forecast.</summary>
        public static WeatherConfig ForecastFor(EconomyConfig config, GameState state)
        {
            return PickWeather(config, new SeededRandom(state.SeedForDay(state.Day)));
        }

        private static WeatherConfig PickWeather(EconomyConfig config, SeededRandom rng)
        {
            float roll = rng.NextFloat();
            float acc = 0f;
            foreach (var w in config.Weather)
            {
                acc += w.Chance;
                if (roll < acc) return w;
            }
            return config.Weather.Count > 0 ? config.Weather[config.Weather.Count - 1] : new WeatherConfig { Id = WeatherIds.Sunny, NameKey = "weather.sunny" };
        }

        // ---------- Player actions during the day ----------

        public void SetPrice(int price)
        {
            if (_finished) return;
            Price = Math.Max(_config.MinPrice, Math.Min(_config.MaxPrice, price));
            _result.EndPrice = Price;
        }

        public bool CanRestock => !_finished && _state.Coins >= _config.RestockCups * _config.CostPerCup;

        /// <summary>Make more cups now. Returns false if the player cannot afford it.</summary>
        public bool Restock()
        {
            if (!CanRestock) return false;
            int cost = _config.RestockCups * _config.CostPerCup;
            _state.Ledger.Add(_result.Day, CurrentHour, LedgerCategory.Stock, -cost, "restock");
            CupsLeft += _config.RestockCups;
            _result.CupsMade += _config.RestockCups;
            _result.StockCost += cost;
            _result.Restocks++;
            return true;
        }

        public bool CanPromote => !_finished && !_result.Promoted && _state.Coins >= _config.PromoteCost;

        /// <summary>Put up posters: more passers-by for the rest of the day. Once per day.</summary>
        public bool Promote()
        {
            if (!CanPromote) return false;
            _state.Ledger.Add(_result.Day, CurrentHour, LedgerCategory.Marketing, -_config.PromoteCost, "posters");
            _result.MarketingCost += _config.PromoteCost;
            _result.Promoted = true;
            _promotion = _config.PromoteTrafficBoost;
            return true;
        }

        // ---------- Simulation ----------

        /// <summary>
        /// Simulates the next hour in one go: generates the thirsty customers and
        /// serves them all at once. Used by tests, balancing tools and a future server.
        /// </summary>
        public List<CustomerVisit> Tick()
        {
            var arrivals = GenerateArrivals();
            for (int i = 0; i < arrivals.Count; i++) arrivals[i] = Serve(arrivals[i]);
            return arrivals;
        }

        /// <summary>
        /// Decides who comes to the stand in the next hour, without serving them yet.
        /// The scene calls this a little ahead of time, walks each customer to the
        /// counter, then calls <see cref="Serve"/> so price changes and restocks made
        /// meanwhile count. Visits come back sorted by arrival time.
        /// </summary>
        public List<CustomerVisit> GenerateArrivals()
        {
            var arrivals = new List<CustomerVisit>();
            if (!IsOpen) return arrivals;

            int hour = CurrentHour;
            int baseTraffic = _location.HourlyTraffic != null && _hourIndex < _location.HourlyTraffic.Length
                ? _location.HourlyTraffic[_hourIndex]
                : 0;

            float traffic = baseTraffic * Weather.TrafficMultiplier;
            if (Weather.HasRain && hour >= Weather.RainStartHour) traffic *= Weather.RainTrafficMultiplier;
            traffic *= 1f + (_state.Reputation - 0.5f) * _config.ReputationTrafficEffect;
            traffic *= 1f + _promotion;
            traffic *= 1f + 0.3f * _rng.NextCentered();
            int passersby = Math.Max(0, (int)Math.Round(traffic));
            _result.Passersby += passersby;
            LastHourPassersby = passersby;

            float thirst = Clamp01(_location.Thirst * Weather.ThirstMultiplier);
            for (int i = 0; i < passersby; i++)
            {
                float arrival = _rng.NextFloat();
                bool thirsty = _rng.NextFloat() < thirst;
                float limit = (_config.AverageWillingness / _location.PriceSensitivity)
                              * (1f + _config.WillingnessSpread * _rng.NextCentered());
                if (!thirsty) continue;
                arrivals.Add(new CustomerVisit { Hour = hour, ArrivalInHour = arrival, MaxPrice = limit, Outcome = CustomerOutcome.Waiting });
            }

            arrivals.Sort((a, b) => a.ArrivalInHour.CompareTo(b.ArrivalInHour));
            for (int i = 0; i < arrivals.Count; i++)
            {
                var v = arrivals[i];
                v.Id = _nextVisitId++;
                arrivals[i] = v;
                _pending.Add(v);
            }
            _hourIndex++;
            return arrivals;
        }

        /// <summary>Passers-by (thirsty or not) generated for the most recent hour. The view shows the others walking past.</summary>
        public int LastHourPassersby { get; private set; }

        public bool HasWaitingCustomers => _pending.Count > 0;

        /// <summary>
        /// Serves one customer who has reached the counter: they buy if the current
        /// price is within their limit and there is juice left. Returns the visit
        /// with its outcome. Serving the same visit twice does nothing.
        /// </summary>
        public CustomerVisit Serve(CustomerVisit visit)
        {
            int index = _pending.FindIndex(v => v.Id == visit.Id);
            if (index < 0 || _finished) return visit;
            _pending.RemoveAt(index);
            _result.Interested++;

            if (Price > visit.MaxPrice)
            {
                visit.Outcome = CustomerOutcome.TooPricey;
                _result.TooPriceyCustomers++;
            }
            else if (CupsLeft <= 0)
            {
                visit.Outcome = CustomerOutcome.SoldOut;
                _result.MissedSoldOut++;
            }
            else
            {
                CupsLeft--;
                visit.PricePaid = Price;
                _result.CupsSold++;
                _result.Sales += Price;
                AddSale(visit.Hour, Price);
                if (Price <= visit.MaxPrice * _config.HappyPriceRatio)
                {
                    visit.Outcome = CustomerOutcome.BoughtHappy;
                    _result.HappyCustomers++;
                }
                else
                {
                    visit.Outcome = CustomerOutcome.BoughtOkay;
                    _result.OkayCustomers++;
                }
                if (CupsLeft == 0 && _result.SoldOutHour < 0) _result.SoldOutHour = visit.Hour;
            }

            _visits.Add(visit);
            return visit;
        }

        // One ledger line per hour of sales, not one per cup.
        private void AddSale(int hour, int amount)
        {
            var entries = _state.Ledger.Entries;
            var last = entries.Count > 0 ? entries[entries.Count - 1] : null;
            if (last != null && last.Category == LedgerCategory.Sales && last.Day == _result.Day && last.Hour == hour)
                last.Amount += amount;
            else
                _state.Ledger.Add(_result.Day, hour, LedgerCategory.Sales, amount, "juice");
        }

        /// <summary>Simulates every remaining hour, then closes the day.</summary>
        public DayResult RunToEnd()
        {
            while (IsOpen) Tick();
            return Finish();
        }

        /// <summary>
        /// Closes the stand: pays rent, throws away unsold juice, updates reputation,
        /// awards badges, writes the review and moves the game to the next day.
        /// Calling it twice returns the same result.
        /// </summary>
        public DayResult Finish()
        {
            if (_finished) return _result;
            while (IsOpen) GenerateArrivals();
            // Anyone still walking to the counter is served before closing.
            foreach (var waiting in _pending.ToArray()) Serve(waiting);
            _finished = true;

            int closing = _config.ClosingHour;
            if (_config.RentPerDay > 0)
            {
                _state.Ledger.Add(_result.Day, closing, LedgerCategory.Rent, -_config.RentPerDay, "rent");
                _result.Rent = _config.RentPerDay;
            }

            _result.CupsSpoiled = CupsLeft; // fresh juice spoils after one day
            CupsLeft = 0;

            // Reputation moves toward today's happiness.
            float todayScore = _result.HappyPercent / 100f;
            if (_result.Interested > 0)
                _state.Reputation = Clamp01(_state.Reputation + (todayScore - _state.Reputation) * _config.ReputationLearnRate);
            _result.ReputationAfter = _state.Reputation;

            _state.TotalCupsSold += _result.CupsSold;
            _result.NewBadges.AddRange(Badges.Award(_state, _result));
            _result.Review.AddRange(DayReview.Explain(_config, _result));

            _state.History.Add(_result);
            _state.Day++;
            return _result;
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }
}
