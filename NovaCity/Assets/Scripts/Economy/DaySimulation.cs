using System;
using System.Collections.Generic;

namespace Vetanova.Economy
{
    /// <summary>
    /// Runs one trading day for one business, one in-game hour (tick) at a time.
    /// Pure logic, no Unity: the scene calls <see cref="GenerateArrivals"/> and
    /// <see cref="Serve"/> on a timer and animates the visits; tests call <see cref="RunToEnd"/>.
    /// The formulas are written out in the "Economy simulator rules" page.
    ///
    ///   passers-by(h) = traffic(location, h) × weather × rain × reputation × promotion × event × upgrade × (1 ± 30%)
    ///   need          = location need for this business × weather × event × rain × after-rain
    ///   each interested customer has a limit W (persona, location) and compares the player
    ///   with the competitors they notice; they pick the best deal (limit − price), the player wins ties.
    /// </summary>
    public sealed class DaySimulation
    {
        private readonly EconomyConfig _config;
        private readonly GameState _state;
        private readonly BusinessConfig _business;
        private readonly BusinessState _mine;
        private readonly LocationConfig _location;
        private readonly SeededRandom _rng;
        private readonly DayResult _result;
        private readonly List<EventConfig> _events;
        private readonly float _severity;
        private readonly List<CompetitorOffer> _competitors;
        private readonly List<CustomerVisit> _visits = new List<CustomerVisit>();
        private readonly List<CustomerVisit> _pending = new List<CustomerVisit>();
        private readonly int[] _servedInHour;
        private readonly int _unitCost;
        private readonly int _capacity;
        private readonly bool _afterMess;
        private int _nextVisitId = 1;

        private int _hourIndex;     // 0 .. HoursPerDay
        private float _promotion;   // extra traffic share
        private bool _finished;

        public WeatherConfig Weather { get; }
        public BusinessConfig Business => _business;
        public IReadOnlyList<EventConfig> Events => _events;
        public IReadOnlyList<CompetitorOffer> Competitors => _competitors;
        public int Price { get; private set; }
        /// <summary>Units left to sell (cups, loaves, toys). Always 0 for the car wash.</summary>
        public int CupsLeft { get; private set; }
        public float Quality { get; }
        public int CapacityPerHour => _capacity;
        public int UnitCost => _unitCost;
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
        public bool IsClosedAt(int hour) => EventRules.IsClosed(_events, _business, hour);
        public int CoinsNow => _state.Coins;

        /// <summary>
        /// Opens the business: pays setup (first day only) and the stock for the planned units.
        /// Throws if the plan is not affordable or the business is locked; check <see cref="PlanRules.Preview"/> first.
        /// </summary>
        public DaySimulation(EconomyConfig config, GameState state, DayPlan plan)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _state = state ?? throw new ArgumentNullException(nameof(state));
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            plan = PlanRules.Clamp(config, state, plan);

            _business = config.GetBusiness(plan.BusinessId);
            _mine = state.GetBusiness(_business.Id);
            if (!_mine.Built && !Progression.IsBusinessUnlocked(config, state, _business.Id))
                throw new InvalidOperationException("This business unlocks at level " + _business.UnlockLevel + ".");

            var costs = PlanRules.Preview(config, state, plan);
            if (!costs.Affordable)
                throw new InvalidOperationException("Not enough coins for this plan.");

            _location = config.GetLocation(plan.LocationId);
            _rng = new SeededRandom(state.SeedForDay(state.Day));
            Weather = PickWeather(config, _rng);
            _events = EventRules.Commit(config, state);
            _severity = EventRules.Severity(config, state);
            _competitors = CompetitorRules.OffersFor(config, state, _business);
            _servedInHour = new int[Math.Max(1, config.HoursPerDay)];
            _unitCost = costs.UnitCost;

            var up = _mine.HasUpgrade ? _business.Upgrade : null;
            Quality = Clamp01(BusinessConfig.QualityOf(plan.Quality) + (up != null ? up.QualityBonus : 0f));
            _capacity = _business.ServeCapacityPerHour + (plan.HireHelper ? _business.HelperCapacity : 0) + (up != null ? up.CapacityBonus : 0);
            _afterMess = YesterdayWasMessy(state);

            Price = plan.Price;
            CupsLeft = _business.Mode == StockMode.Prepared ? _mine.StockOnHand + plan.Cups : 0;
            _result = new DayResult
            {
                Day = state.Day,
                BusinessId = _business.Id,
                LocationId = plan.LocationId,
                WeatherId = Weather.Id,
                StartPrice = plan.Price,
                EndPrice = plan.Price,
                Quality = Quality,
                HadHelper = plan.HireHelper,
                CupsMade = _business.Mode == StockMode.Prepared ? plan.Cups : 0,
                CarriedIn = _business.Mode == StockMode.Prepared ? _mine.StockOnHand : 0,
                CarriedInValue = _business.Mode == StockMode.Prepared ? _mine.StockValue : 0,
                StockCost = costs.StockCost,
                SetupCost = costs.SetupCost,
                ReputationBefore = _mine.Reputation,
            };
            foreach (var e in _events) _result.EventIds.Add(e.Id);
            foreach (var c in _competitors) _result.Competitors.Add(new CompetitorDay { CompetitorId = c.Id, Price = c.Price, Quality = c.Quality });
            _mine.StockOnHand = 0;
            _mine.StockValue = 0;

            int hour = config.OpeningHour;
            if (costs.SetupCost > 0)
            {
                state.Ledger.Add(state.Day, hour, LedgerCategory.Setup, -costs.SetupCost, _business.Id + " setup");
                _mine.Built = true;
            }
            if (costs.StockCost > 0)
                state.Ledger.Add(state.Day, hour, LedgerCategory.Stock, -costs.StockCost, plan.Cups + " units");

            // A viral review lifts reputation from the morning on.
            foreach (var e in _events)
                if (e.Id == EventIds.ViralReview) _mine.Reputation = Clamp01(_mine.Reputation + e.ReputationChange);

            state.LastPlan = plan.Clone();
        }

        /// <summary>Weather is decided from the day's seed, so the Plan screen can show a forecast.</summary>
        public static WeatherConfig ForecastFor(EconomyConfig config, GameState state)
        {
            return PickWeather(config, new SeededRandom(state.SeedForDay(state.Day)));
        }

        /// <summary>Events are announced in the morning too (none in the first days).</summary>
        public static List<EventConfig> EventsFor(EconomyConfig config, GameState state) => EventRules.Today(config, state);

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

        private static bool YesterdayWasMessy(GameState state)
        {
            if (state.History.Count == 0) return false;
            var y = state.History[state.History.Count - 1];
            if (y.Day != state.Day - 1) return false;
            return y.WeatherId == WeatherIds.AfternoonRain || y.EventIds.Contains(EventIds.Sandstorm);
        }

        // ---------- Player actions during the day ----------

        public void SetPrice(int price)
        {
            if (_finished) return;
            Price = Math.Max(_config.MinPrice, Math.Min(_business.MaxPrice, price));
            _result.EndPrice = Price;
        }

        public bool CanRestock => !_finished && _business.Mode == StockMode.Prepared && _business.RestockUnits > 0
                                  && _state.Coins >= _business.RestockUnits * _unitCost;

        /// <summary>Make more units now. Returns false if the player cannot afford it.</summary>
        public bool Restock()
        {
            if (!CanRestock) return false;
            int cost = _business.RestockUnits * _unitCost;
            _state.Ledger.Add(_result.Day, CurrentHour, LedgerCategory.Stock, -cost, "restock");
            CupsLeft += _business.RestockUnits;
            _result.CupsMade += _business.RestockUnits;
            _result.StockCost += cost;
            _result.Restocks++;
            return true;
        }

        public bool CanPromote => !_finished && !_result.Promoted && _state.Coins >= _business.PromoteCost;

        /// <summary>Put up posters: more passers-by for the rest of the day. Once per day.</summary>
        public bool Promote()
        {
            if (!CanPromote) return false;
            _state.Ledger.Add(_result.Day, CurrentHour, LedgerCategory.Marketing, -_business.PromoteCost, "posters");
            _result.MarketingCost += _business.PromoteCost;
            _result.Promoted = true;
            _promotion = _config.PromoteTrafficBoost;
            return true;
        }

        // ---------- Simulation ----------

        /// <summary>
        /// Simulates the next hour in one go: generates the customers and
        /// serves them all at once. Used by tests, balancing tools and a future server.
        /// </summary>
        public List<CustomerVisit> Tick()
        {
            var arrivals = GenerateArrivals();
            for (int i = 0; i < arrivals.Count; i++) arrivals[i] = Serve(arrivals[i]);
            return arrivals;
        }

        /// <summary>Passers-by expected this hour before the random swing.</summary>
        public float ExpectedTraffic(int hourIndex)
        {
            int hour = _config.OpeningHour + hourIndex;
            int baseTraffic = _location.HourlyTraffic != null && hourIndex < _location.HourlyTraffic.Length ? _location.HourlyTraffic[hourIndex] : 0;
            float t = baseTraffic * Weather.TrafficMultiplier;
            if (IsRainingAt(hour)) t *= Weather.RainTrafficMultiplier;
            t *= 1f + (_mine.Reputation - 0.5f) * _config.ReputationTrafficEffect;
            t *= 1f + _promotion;
            t *= EventRules.TrafficMultiplier(_events, _severity);
            if (_mine.HasUpgrade && _business.Upgrade != null) t *= 1f + _business.Upgrade.TrafficBonus;
            return t;
        }

        /// <summary>Chance a passer-by wants what this business sells in the given hour.</summary>
        public float NeedAt(int hour)
        {
            float need = _location.NeedFor(_business.Id);
            need *= 1f + _business.WeatherSensitivity * (Weather.ThirstMultiplier - 1f);
            need *= EventRules.NeedMultiplier(_events, _business.Id, _severity);
            if (IsRainingAt(hour)) need *= _business.RainNeedMultiplier;
            if (_afterMess) need *= _business.AfterMessNeedMultiplier;
            return Clamp01(need);
        }

        /// <summary>
        /// Decides who comes to the business in the next hour, without serving them yet.
        /// The scene calls this a little ahead of time, walks each customer to the
        /// counter, then calls <see cref="Serve"/> so price changes and restocks made
        /// meanwhile count. Visits come back sorted by arrival time.
        /// </summary>
        public List<CustomerVisit> GenerateArrivals()
        {
            var arrivals = new List<CustomerVisit>();
            if (!IsOpen) return arrivals;

            int hour = CurrentHour;
            float traffic = ExpectedTraffic(_hourIndex) * (1f + _config.TrafficNoise * _rng.NextCentered());
            int passersby = Math.Max(0, (int)Math.Round(traffic));
            _result.Passersby += passersby;
            LastHourPassersby = passersby;

            bool closed = IsClosedAt(hour);
            float need = NeedAt(hour);
            for (int i = 0; i < passersby; i++)
            {
                // Always draw the same numbers per passer-by, so changes elsewhere don't reshuffle the day.
                float arrival = _rng.NextFloat();
                bool interested = _rng.NextFloat() < need;
                float noise = _rng.NextCentered();
                int personaIndex = Customers.PickPersonaIndex(_config, _rng.NextFloat());
                int mask = 0;
                for (int c = 0; c < _competitors.Count; c++)
                    if (_rng.NextFloat() < _competitors[c].Presence) mask |= 1 << c;
                if (!interested || closed) continue;

                var persona = _config.Personas[personaIndex];
                float w = Customers.BaseWillingness(_config, _business, _location, persona, noise);
                arrivals.Add(new CustomerVisit
                {
                    Hour = hour,
                    ArrivalInHour = arrival,
                    BaseWillingness = w,
                    MaxPrice = Customers.LimitAtPlayer(w, persona, Quality, _mine.Reputation),
                    PersonaIndex = personaIndex,
                    CompetitorMask = mask,
                    CompetitorIndex = -1,
                    Outcome = CustomerOutcome.Waiting,
                });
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

        /// <summary>Passers-by (interested or not) generated for the most recent hour. The view shows the others walking past.</summary>
        public int LastHourPassersby { get; private set; }

        public bool HasWaitingCustomers => _pending.Count > 0;

        /// <summary>
        /// Serves one customer who has reached the counter. In order:
        ///  1. a competitor they noticed gives a better deal (limit − price) → they go there;
        ///  2. the player's price is above their limit → too pricey;
        ///  3. nothing left → sold out;  4. hour already at capacity → too busy;
        ///  5. otherwise they buy (happy if price ≤ 85% of their limit).
        /// Serving the same visit twice does nothing.
        /// </summary>
        public CustomerVisit Serve(CustomerVisit visit)
        {
            int index = _pending.FindIndex(v => v.Id == visit.Id);
            if (index < 0 || _finished) return visit;
            _pending.RemoveAt(index);
            _result.Interested++;

            float mySurplus = visit.MaxPrice - Price;
            int bestComp = -1;
            float bestSurplus = 0f;
            var persona = _config.Personas[Math.Max(0, Math.Min(_config.Personas.Count - 1, visit.PersonaIndex))];
            for (int c = 0; c < _competitors.Count; c++)
            {
                if ((visit.CompetitorMask & (1 << c)) == 0) continue;
                var comp = _competitors[c];
                float s = Customers.LimitAt(visit.BaseWillingness, persona, comp.Quality, comp.Reputation) - comp.Price;
                if (s >= 0f && s > mySurplus && (bestComp < 0 || s > bestSurplus)) { bestComp = c; bestSurplus = s; }
            }

            int slot = Math.Max(0, Math.Min(_servedInHour.Length - 1, visit.Hour - _config.OpeningHour));
            bool prepared = _business.Mode == StockMode.Prepared;

            if (bestComp >= 0)
            {
                visit.Outcome = CustomerOutcome.WentToCompetitor;
                visit.CompetitorIndex = bestComp;
                _result.LostToCompetitor++;
                _result.Competitors[bestComp].CustomersTaken++;
            }
            else if (mySurplus < 0f)
            {
                visit.Outcome = CustomerOutcome.TooPricey;
                _result.TooPriceyCustomers++;
            }
            else if (prepared && CupsLeft <= 0)
            {
                visit.Outcome = CustomerOutcome.SoldOut;
                _result.MissedSoldOut++;
            }
            else if (_servedInHour[slot] >= _capacity)
            {
                visit.Outcome = CustomerOutcome.TooBusy;
                _result.TooBusy++;
            }
            else
            {
                _servedInHour[slot]++;
                visit.PricePaid = Price;
                _result.CupsSold++;
                _result.Sales += Price;
                AddHourly(LedgerCategory.Sales, visit.Hour, Price, "sales");
                if (prepared)
                {
                    CupsLeft--;
                    if (CupsLeft == 0 && _result.SoldOutHour < 0) _result.SoldOutHour = visit.Hour;
                }
                else
                {
                    // Service businesses pay their supplies per customer.
                    _result.StockCost += _unitCost;
                    AddHourly(LedgerCategory.Stock, visit.Hour, -_unitCost, "supplies");
                }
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
            }

            _visits.Add(visit);
            return visit;
        }

        // One ledger line per hour and category, not one per customer.
        private void AddHourly(LedgerCategory category, int hour, int amount, string note)
        {
            var entries = _state.Ledger.Entries;
            for (int i = entries.Count - 1; i >= 0 && i >= entries.Count - 3; i--)
            {
                var e = entries[i];
                if (e.Category == category && e.Day == _result.Day && e.Hour == hour) { e.Amount += amount; return; }
            }
            _state.Ledger.Add(_result.Day, hour, category, amount, note);
        }

        /// <summary>Simulates every remaining hour, then closes the day.</summary>
        public DayResult RunToEnd()
        {
            while (IsOpen) Tick();
            return Finish();
        }

        /// <summary>
        /// Closes the business: pays rent, wages, storage, repairs, fines and sales tax;
        /// spoils or keeps leftovers; updates reputation, XP, badges and the review;
        /// runs the weekly bank settlement and the zakat check; moves the game to the next day.
        /// Calling it twice returns the same result.
        /// </summary>
        public DayResult Finish()
        {
            if (_finished) return _result;
            while (IsOpen) GenerateArrivals();
            // Anyone still walking to the counter is served before closing.
            foreach (var waiting in _pending.ToArray()) Serve(waiting);
            _finished = true;

            var r = _result;
            int day = r.Day;
            int closing = _config.ClosingHour;
            var ledger = _state.Ledger;

            if (_location.Rent > 0)
            {
                r.Rent = _location.Rent;
                ledger.Add(day, closing, LedgerCategory.Rent, -r.Rent, "rent");
            }
            if (r.HadHelper && _business.HelperWage > 0)
            {
                r.Wages = _business.HelperWage;
                ledger.Add(day, closing, LedgerCategory.Wages, -r.Wages, "helper");
            }

            // Leftovers: keep floor(left × carry-over share), the rest spoils.
            int left = CupsLeft;
            r.CarriedOver = (int)Math.Floor(left * _business.CarryOverShare + 1e-6);
            r.CupsSpoiled = left - r.CarriedOver;
            _mine.StockOnHand = r.CarriedOver;
            int unitsAvailable = r.CarriedIn + r.CupsMade;
            if (_business.Mode == StockMode.Prepared && unitsAvailable > 0)
                r.CarriedOverValue = Money.Round((double)(r.CarriedInValue + r.StockCost) * r.CarriedOver / unitsAvailable);
            _mine.StockValue = r.CarriedOverValue;
            r.CostOfGoodsSold = r.StockCost + r.CarriedInValue - r.CarriedOverValue;
            CupsLeft = 0;
            if (r.CarriedOver > 0 && _business.StoragePerTenUnits > 0)
            {
                r.StorageCost = (r.CarriedOver + 9) / 10 * _business.StoragePerTenUnits;
                ledger.Add(day, closing, LedgerCategory.Storage, -r.StorageCost, "storage");
            }

            foreach (var e in _events)
            {
                if (e.RepairShareOfSetup > 0f)
                {
                    int bill = Money.Round(_business.SetupCost * e.RepairShareOfSetup * _severity);
                    if (_mine.UpgradeLeased) r.RepairsPaidByBank = bill; // the owner of leased equipment pays its repairs
                    else if (bill > 0)
                    {
                        r.Repairs = bill;
                        ledger.Add(day, closing, LedgerCategory.Repairs, -bill, "repair");
                    }
                }
                if (e.Id == EventIds.Inspection)
                {
                    if (_mine.Reputation >= 0.5f) _mine.Reputation = Clamp01(_mine.Reputation + e.ReputationChange);
                    else
                    {
                        r.Fines = Money.Round(e.InspectionFine * _severity);
                        _mine.Reputation = Clamp01(_mine.Reputation - e.ReputationChange);
                        if (r.Fines > 0) ledger.Add(day, closing, LedgerCategory.Fine, -r.Fines, "inspection");
                    }
                }
            }

            if (_config.GetBand(_state.Band).PaysTax && r.Sales > 0)
            {
                r.SalesTax = Money.Round(r.Sales * _config.Tax.SalesTaxRate);
                ledger.Add(day, closing, LedgerCategory.Tax, -r.SalesTax, "sales tax");
            }

            // Reputation moves toward today's happiness: R += (happy share − R) × 0.35.
            float todayScore = r.HappyPercent / 100f;
            if (r.ServedOrTurnedAway > 0)
                _mine.Reputation = Clamp01(_mine.Reputation + (todayScore - _mine.Reputation) * _config.ReputationLearnRate);
            r.ReputationAfter = _mine.Reputation;

            _mine.DaysOpen++;
            _mine.LastPrice = r.EndPrice;
            _mine.LastQuality = Quality;
            _state.TotalCupsSold += r.CupsSold;

            r.LevelUp = Progression.AddXp(_config, _state, r);
            _state.History.Add(r);

            if (_config.DaysPerWeek > 0 && day % _config.DaysPerWeek == 0)
            {
                r.HasWeek = true;
                r.Week = IslamicBank.EndOfWeek(_config, _state, day, _state.History);
            }
            r.ZakatBecameDue = IslamicBank.UpdateZakat(_config, _state, day);

            r.NewBadges.AddRange(Badges.Award(_state, r));
            r.Review.AddRange(DayReview.Explain(_config, r));

            _state.Day++;
            return r;
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }
}
