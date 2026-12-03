using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Vetanova.Economy;
using Vetanova.Game.Screens;
using Vetanova.Game.UI;
using Vetanova.Game.World;

namespace Vetanova.Game
{
    /// <summary>
    /// Runs the prototype: builds the city, the UI and moves between screens
    /// (Welcome → City → Plan → Run day → Results → Plan ...).
    /// All money rules live in Vetanova.Economy; this class only connects them to
    /// the scene: it asks the simulation who comes, walks them to the stand,
    /// and serves them when they arrive.
    /// </summary>
    public sealed class GameController : MonoBehaviour
    {
        // ---- Tunables for how the day looks (not economy rules) ----
        [Tooltip("Real seconds one in-game hour lasts at 1x speed.")]
        public float SecondsPerHour = 6f;

        public EconomyConfig Config { get; private set; }
        public GameState State { get; private set; }
        public DaySimulation Day { get; private set; }
        public DayResult LastResult { get; private set; }
        public DayPlan Plan { get; private set; }

        public CameraRig Rig { get; private set; }
        public CityBuilder City { get; private set; }
        public JuiceStand Stand { get; private set; }
        public Ambience Ambience { get; private set; }
        public Canvas Canvas { get; private set; }
        public RectTransform Column { get; private set; }

        public int Speed { get; private set; } = 1;
        /// <summary>Game-seconds since opening (negative while setting up).</summary>
        public float DayClockSeconds { get; private set; }
        public float ClockHour => Config.OpeningHour + Mathf.Max(0f, DayClockSeconds) / SecondsPerHour;
        public bool DayRunning => _screenKind == ScreenKind.Run && Day != null && !Day.IsFinished;

        /// <summary>Called whenever a customer is served, so the run screen can refresh.</summary>
        public event Action<CustomerVisit, Vector3> CustomerServed;

        private enum ScreenKind { Welcome, City, Plan, Run, Results }
        private ScreenKind _screenKind;
        private GameScreen _screen;
        private RectTransform _screenRoot;

        private readonly List<Scheduled> _schedule = new List<Scheduled>();
        private readonly HashSet<Walker> _customersWalking = new HashSet<Walker>();
        private Transform _walkersRoot;
        private System.Random _visualRng = new System.Random(1);
        private float _endWait;

        private struct Scheduled
        {
            public float SpawnAt;      // game-seconds
            public float ArriveAt;     // game-seconds at the counter (customers)
            public bool IsCustomer;
            public CustomerVisit Visit;
        }

        // ---------------------------------------------------------------------

        private void Awake()
        {
            Application.targetFrameRate = 60;
            Config = EconomyConfig.CreateDefault();
            State = SaveSystem.Load();

            Rig = CameraRig.Create();
            Rig.transform.SetParent(transform, false);
            City = new CityBuilder();
            City.Build(transform);
            Stand = JuiceStand.Build(transform);
            Ambience = Ambience.Create(Rig.Cam, City);
            Ambience.transform.SetParent(transform, false);
            _walkersRoot = new GameObject("People").transform;
            _walkersRoot.SetParent(transform, false);

            BuildCanvas();
            Localization.Changed += Rebuild;

            Plan = State != null ? State.LastPlan.Clone() : new DayPlan { Price = Config.DefaultPrice, Cups = Config.DefaultCups };
            Stand.PlaceAt(City.PlotFor(Plan.LocationId));
            Stand.ResetForPlanning();
            ShowWelcome();
        }

        private void OnDestroy()
        {
            Localization.Changed -= Rebuild;
        }

        private void BuildCanvas()
        {
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                es.transform.SetParent(transform, false);
            }

            var canvasGo = new GameObject("UI", typeof(RectTransform));
            canvasGo.layer = 5;
            canvasGo.transform.SetParent(transform, false);
            Canvas = canvasGo.AddComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(390, 844); // the Figma phone frame
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            canvasGo.AddComponent<GraphicRaycaster>();

            // A phone-width column in the middle; on wide screens the city shows on both sides.
            Column = UiKit.Rect("Column", canvasGo.transform);
            Column.anchorMin = new Vector2(0.5f, 0);
            Column.anchorMax = new Vector2(0.5f, 1);
            Column.pivot = new Vector2(0.5f, 0.5f);
            Column.sizeDelta = new Vector2(390, 0);
        }

        private void UpdateColumnWidth()
        {
            var canvasRect = (RectTransform)Canvas.transform;
            float w = Mathf.Min(canvasRect.rect.width, 440f);
            if (Mathf.Abs(Column.sizeDelta.x - w) > 0.5f) Column.sizeDelta = new Vector2(w, 0);
        }

        // ---------------- Screens ----------------

        private void SetScreen(ScreenKind kind, GameScreen screen)
        {
            _screen?.Dispose();
            if (_screenRoot != null) Destroy(_screenRoot.gameObject);
            _screenKind = kind;
            _screen = screen;
            _screenRoot = UiKit.Fill(UiKit.Rect(kind + " screen", Column));
            UpdateColumnWidth();
            screen.Build(_screenRoot, this);
        }

        /// <summary>Rebuilds the current screen (used when the language changes).</summary>
        public void Rebuild()
        {
            switch (_screenKind)
            {
                case ScreenKind.Welcome: ShowWelcome(); break;
                case ScreenKind.City: ShowCity(); break;
                case ScreenKind.Plan: ShowPlan(); break;
                case ScreenKind.Run: SetScreen(ScreenKind.Run, new RunScreen()); break;
                case ScreenKind.Results: SetScreen(ScreenKind.Results, new ResultsScreen()); break;
            }
        }

        public void ShowWelcome()
        {
            Rig.Focus(new Vector3(0, 0, 0), 15f, 0.02f, _screen == null);
            SetScreen(ScreenKind.Welcome, new WelcomeScreen());
        }

        public void ShowCity()
        {
            EnsureState();
            Rig.Focus(new Vector3(0.5f, 0, 0.5f), 13.5f, 0.05f);
            Ambience.SetDayProgress(0.3f);
            Ambience.SetRain(false);
            SetScreen(ScreenKind.City, new CityScreen());
        }

        public void ShowPlan()
        {
            EnsureState();
            ClearWalkers();
            Plan = PlanRules.Clamp(Config, Plan);
            int maxCups = PlanRules.MaxAffordableCups(Config, State);
            if (Plan.Cups > maxCups) Plan.Cups = maxCups - maxCups % Config.CupStep;
            Stand.PlaceAt(City.PlotFor(Plan.LocationId));
            Stand.ResetForPlanning();
            FocusOnStand(6.5f, 0.33f);
            Ambience.SetDayProgress(0.05f);
            Ambience.SetRain(false);
            SetScreen(ScreenKind.Plan, new PlanScreen());
        }

        public void FocusOnStand(float zoom, float screenOffset)
        {
            var plot = City.PlotFor(Plan.LocationId);
            Rig.Focus(plot.Position + Vector3.up * 1f, zoom, screenOffset);
        }

        public void StartNewGame()
        {
            State = GameState.CreateNew(Config, Environment.TickCount & 0x7fffffff);
            Plan = State.LastPlan.Clone();
            SaveSystem.Save(State);
        }

        private void EnsureState()
        {
            if (State == null) StartNewGame();
        }

        public void SetLocation(string locationId)
        {
            Plan.LocationId = locationId;
            Stand.PlaceAt(City.PlotFor(locationId));
            FocusOnStand(6.5f, 0.33f);
        }

        // ---------------- Running a day ----------------

        public bool CanOpen(out PlanCosts costs)
        {
            costs = PlanRules.Preview(Config, State, Plan);
            return costs.Affordable;
        }

        public void OpenStand()
        {
            if (!CanOpen(out _)) return;
            Day = new DaySimulation(Config, State, Plan);
            SaveSystem.Save(State);
            _schedule.Clear();
            ClearWalkers();
            _visualRng = new System.Random(State.SeedForDay(Day.Day));
            DayClockSeconds = -2.5f; // a moment to set up before the first customers
            _endWait = 0f;
            Speed = 1;
            Stand.PlaceAt(City.PlotFor(Plan.LocationId));
            Stand.SetCups(Day.CupsLeft);
            Stand.SetPromoted(false);
            FocusOnStand(7.5f, 0.27f);
            SetScreen(ScreenKind.Run, new RunScreen());
        }

        public void SetSpeed(int speed) => Speed = Mathf.Clamp(speed, 1, 4);

        public float GameDeltaTime => DayRunning ? Time.deltaTime * Speed : Time.deltaTime;

        public void ChangePrice(int delta)
        {
            if (Day == null) return;
            Day.SetPrice(Day.Price + delta);
            Plan.Price = Day.Price;
        }

        public bool Restock()
        {
            if (Day == null || !Day.Restock()) return false;
            Stand.SetCups(Day.CupsLeft);
            SaveSystem.Save(State);
            return true;
        }

        public bool Promote()
        {
            if (Day == null || !Day.Promote()) return false;
            Stand.SetPromoted(true);
            SaveSystem.Save(State);
            return true;
        }

        private void Update()
        {
            UpdateColumnWidth();
            _screen?.Tick();
            if (!DayRunning) return;

            float dt = Time.deltaTime * Speed;
            DayClockSeconds += dt;
            float dayLength = Config.HoursPerDay * SecondsPerHour;
            Ambience.SetDayProgress(Mathf.Clamp01(DayClockSeconds / dayLength));
            Ambience.SetRain(Day.IsRainingAt(Mathf.FloorToInt(ClockHour)) && DayClockSeconds < dayLength);

            // Ask the simulation for the next hour's customers one hour ahead,
            // so they have time to walk to the stand.
            while (Day.IsOpen && (Day.CurrentHour - Config.OpeningHour) * SecondsPerHour - SecondsPerHour <= DayClockSeconds)
                ScheduleHour();

            for (int i = _schedule.Count - 1; i >= 0; i--)
            {
                if (_schedule[i].SpawnAt > DayClockSeconds) continue;
                SpawnScheduled(_schedule[i]);
                _schedule.RemoveAt(i);
            }

            // Close when the clock has run out and everyone has been served.
            if (DayClockSeconds >= dayLength && !Day.IsOpen)
            {
                _endWait += Time.deltaTime;
                if ((!Day.HasWaitingCustomers && _schedule.Count == 0) || _endWait > 6f) CloseDay();
            }
        }

        private void ScheduleHour()
        {
            int hourIndex = Day.CurrentHour - Config.OpeningHour;
            var plot = City.PlotFor(Plan.LocationId);
            var arrivals = Day.GenerateArrivals();
            float travel = Walker.TravelTime(plot.WalkFrom, plot.Counter);
            foreach (var v in arrivals)
            {
                float arrive = (hourIndex + v.ArrivalInHour) * SecondsPerHour;
                _schedule.Add(new Scheduled { SpawnAt = arrive - travel, ArriveAt = arrive, IsCustomer = true, Visit = v });
            }
            // People who are not thirsty just walk past (fewer when it rains).
            int others = Mathf.Max(0, Day.LastHourPassersby - arrivals.Count);
            for (int i = 0; i < others; i++)
            {
                float t = (hourIndex + (float)_visualRng.NextDouble()) * SecondsPerHour - travel;
                _schedule.Add(new Scheduled { SpawnAt = t, IsCustomer = false });
            }
        }

        private void SpawnScheduled(Scheduled s)
        {
            var plot = City.PlotFor(Plan.LocationId);
            bool reverse = _visualRng.NextDouble() < 0.4; // some people come from the other side
            var from = reverse ? plot.WalkTo : plot.WalkFrom;
            var to = reverse ? plot.WalkFrom : plot.WalkTo;
            var sideways = Vector3.Cross((to - from).normalized, Vector3.up) * ((float)_visualRng.NextDouble() - 0.5f) * 0.6f;

            if (!s.IsCustomer)
            {
                Walker.Spawn(_walkersRoot, _visualRng, from + sideways, to + sideways, () => GameDeltaTime);
                return;
            }

            // If we are late (e.g. at opening), start partway so they still arrive on time.
            float remaining = Mathf.Max(0f, s.ArriveAt - DayClockSeconds) * Walker.Speed;
            var dir = (from - plot.Counter).normalized;
            float full = Vector3.Distance(from, plot.Counter);
            var start = plot.Counter + dir * Mathf.Min(full, remaining) + sideways;
            var w = Walker.Spawn(_walkersRoot, _visualRng, start, to + sideways, () => GameDeltaTime);
            w.MakeCustomer(plot.Counter + sideways * 0.5f, s.Visit, OnCustomerAtCounter);
            _customersWalking.Add(w);
        }

        private void OnCustomerAtCounter(Walker w)
        {
            _customersWalking.Remove(w);
            if (Day == null || Day.IsFinished) return;
            var served = Day.Serve(w.Visit);
            w.ShowOutcome(served);
            Stand.SetCups(Day.CupsLeft);
            CustomerServed?.Invoke(served, w.transform.position + Vector3.up * 1.6f);
        }

        private void CloseDay()
        {
            LastResult = Day.Finish();
            Plan = State.LastPlan.Clone();
            SaveSystem.Save(State);
            _schedule.Clear();
            Ambience.SetRain(false);
            FocusOnStand(9f, 0.1f);
            SetScreen(ScreenKind.Results, new ResultsScreen());
        }

        private void ClearWalkers()
        {
            _customersWalking.Clear();
            if (_walkersRoot == null) return;
            for (int i = _walkersRoot.childCount - 1; i >= 0; i--) Destroy(_walkersRoot.GetChild(i).gameObject);
        }

        /// <summary>Screen position (in the column's local space) of a world point, for pins and pop-ups.</summary>
        public bool WorldToColumn(Vector3 world, RectTransform space, out Vector2 local)
        {
            local = default;
            var sp = Rig.Cam.WorldToScreenPoint(world);
            if (sp.z < 0) return false;
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(space, sp, null, out local);
        }
    }
}
