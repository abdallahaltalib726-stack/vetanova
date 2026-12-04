using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Vetanova.Economy;
using Vetanova.Game.UI;

namespace Vetanova.Game.Screens
{
    /// <summary>
    /// Figma "07 Run the shop": live coins, happy %, clock and day progress over the
    /// 3D stand; cups sold / left / earned; price changes; the day's event;
    /// Restock and Promote.
    /// </summary>
    public sealed class RunScreen : GameScreen
    {
        private LocalizedLabel _coins, _happy, _clock, _sold, _left, _earned, _price, _say, _event, _restockCost, _promoteCost;
        private Image _progressFill, _eventCard, _sayDot;
        private Button _restock, _promote, _speed;
        private RectTransform _popupLayer;
        private readonly List<(RectTransform rt, Vector3 world, float age)> _popups = new List<(RectTransform, Vector3, float)>();

        protected override void OnBuild()
        {
            var c = Game.Config;
            _popupLayer = UiKit.Fill(UiKit.Rect("Popups", Root));

            // HUD
            _coins = Pill(Root, 16, 16, 108, Color.white, UiKit.CoinSprite, Color.white, "");
            _happy = Pill(Root, 132, 16, 92, Color.white, UiKit.Circle, Palette.Green, "");
            _clock = Pill(Root, 16, 16, 100, Color.white, UiKit.Circle, Palette.Yellow, "", true);
            _speed = UiKit.Button(Root, "1x", Palette.Primary, Color.white, CycleSpeed, 16, 18, "Speed");
            UiKit.PlaceTrailing((RectTransform)_speed.transform, 16, 66, 64, 38);

            var track = UiKit.Card(Root, new Color(0.12f, 0.14f, 0.25f, 0.12f), 5, "Progress");
            var trt = UiKit.Row((RectTransform)track.transform, 70, 10, 16, 96);
            _progressFill = UiKit.Card(trt, Palette.Yellow, 5, "Fill");
            var frt = (RectTransform)_progressFill.transform;
            frt.anchorMin = new Vector2(Localization.IsRtl ? 1 : 0, 0);
            frt.anchorMax = new Vector2(Localization.IsRtl ? 1 : 0, 1);
            frt.pivot = new Vector2(Localization.IsRtl ? 1 : 0, 0.5f);
            frt.sizeDelta = new Vector2(0, 0);

            // Bottom sheet
            var sheet = Sheet(Mathf.Max(380f, ((RectTransform)Game.Column).rect.height - 430f), Palette.Background);

            // Stat cards
            _sold = Stat(sheet, 0, Color.white, Palette.Lemon, T("run.sold"));
            _left = Stat(sheet, 1, Palette.RedSoft, Palette.Wood, T("run.left"));
            _earned = Stat(sheet, 2, Palette.GreenSoft, Palette.Coin, T("run.earned"));

            // Price card
            var price = UiKit.Card(sheet, Color.white, 24, "Price");
            var prt = UiKit.Row((RectTransform)price.transform, 116, 92);
            var ptitle = UiKit.Label(prt, T("run.price"), 18, Palette.Ink, true, TextAlign.Leading, false);
            UiKit.Row((RectTransform)ptitle.transform, 14, 28, 18, 170);
            var minus = UiKit.RoundButton(prt, "−", () => { Game.ChangePrice(-1); Refresh(); });
            UiKit.PlaceTrailing((RectTransform)minus.transform, 118, 10, 46, 42);
            var plus = UiKit.RoundButton(prt, "+", () => { Game.ChangePrice(+1); Refresh(); });
            UiKit.PlaceTrailing((RectTransform)plus.transform, 14, 10, 46, 42);
            _price = UiKit.CoinAmount(prt, "", 22, Palette.Ink, 22, out var proot);
            UiKit.PlaceTrailing(proot, 64, 10, 52, 42);
            _sayDot = UiKit.Icon(prt, UiKit.Circle, Palette.Green);
            UiKit.Place((RectTransform)_sayDot.transform, 18, 63, 14, 14);
            _say = UiKit.Label(prt, "", 14, Palette.Ink, true, TextAlign.Leading, false);
            UiKit.Row((RectTransform)_say.transform, 60, 20, 40, 14);

            // Event card
            _eventCard = UiKit.Card(sheet, Palette.YellowSoft, 22, "Event");
            var ert = UiKit.Row((RectTransform)_eventCard.transform, 218, 74);
            _event = UiKit.Label(ert, "", 14, Palette.Ink, true, TextAlign.Leading);
            UiKit.Fill((RectTransform)_event.transform, 16, 6, 16, 6);

            // Actions
            var actions = UiKit.Row(UiKit.Rect("Actions", sheet), 304, 56);
            _restock = UiKit.Button(actions, F("run.restock", c.RestockCups), Palette.Yellow, Palette.Ink, () =>
            {
                if (!Game.Restock()) UiKit.Toast(Root, T("run.nomoney"));
                Refresh();
            }, 18);
            UiKit.Column((RectTransform)_restock.transform, 0, 2, 12, 0, 56);
            _promote = UiKit.Button(actions, T("run.promote"), Color.white, Palette.Primary, () =>
            {
                if (!Game.Promote() && !Game.Day.Result.Promoted) UiKit.Toast(Root, T("run.nomoney"));
                Refresh();
            }, 18);
            UiKit.Column((RectTransform)_promote.transform, 1, 2, 12, 0, 56);
            var costs = UiKit.Row(UiKit.Rect("Costs", sheet), 364, 20);
            _restockCost = UiKit.Label(costs, F("run.cost", c.RestockCups * c.CostPerCup), 13, Palette.InkSoft, false, TextAlign.Center, false);
            UiKit.Column((RectTransform)_restockCost.transform, 0, 2, 12, 0, 20);
            _promoteCost = UiKit.Label(costs, F("run.cost", c.PromoteCost), 13, Palette.InkSoft, false, TextAlign.Center, false);
            UiKit.Column((RectTransform)_promoteCost.transform, 1, 2, 12, 0, 20);

            Game.CustomerServed += OnServed;
            Refresh();
        }

        public override void Dispose()
        {
            if (Game != null) Game.CustomerServed -= OnServed;
        }

        private LocalizedLabel Stat(RectTransform parent, int index, Color background, Color dot, string caption)
        {
            var card = UiKit.Card(parent, background, 22, "Stat");
            var rt = (RectTransform)card.transform;
            // Columns with side margins of 16
            var holder = UiKit.Row(UiKit.Rect("StatHolder", parent), 14, 90);
            rt.SetParent(holder, false);
            UiKit.Column(rt, index, 3, 10, 0, 90);
            var icon = UiKit.Icon(card.transform, UiKit.Circle, dot);
            UiKit.Place((RectTransform)icon.transform, 12, 10, 16, 16);
            var value = UiKit.Label(card.transform, "0", 26, Palette.Ink, true, TextAlign.Leading, false);
            UiKit.Row((RectTransform)value.transform, 30, 32, 12, 8);
            var cap = UiKit.Label(card.transform, caption, 13, Palette.InkSoft, false, TextAlign.Leading, false);
            UiKit.Row((RectTransform)cap.transform, 62, 20, 12, 6);
            return value;
        }

        private void CycleSpeed()
        {
            int next = Game.Speed == 1 ? 2 : Game.Speed == 2 ? 4 : 1;
            Game.SetSpeed(next);
            UiKit.SetButtonText(_speed, next + "x");
        }

        private void OnServed(CustomerVisit visit, Vector3 world)
        {
            if (visit.Bought)
            {
                var label = UiKit.CoinAmount(_popupLayer, Format.Signed(visit.PricePaid), 20, Palette.Green, 20, out var root);
                root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
                root.pivot = new Vector2(0.5f, 0.5f);
                root.sizeDelta = new Vector2(70, 28);
                _popups.Add((root, world, 0f));
            }
            Refresh();
        }

        public override void Tick()
        {
            if (Game.Day == null) return;
            Refresh();

            for (int i = _popups.Count - 1; i >= 0; i--)
            {
                var (rt, world, age) = _popups[i];
                age += Time.deltaTime;
                if (age > 1.2f || rt == null)
                {
                    if (rt != null) Object.Destroy(rt.gameObject);
                    _popups.RemoveAt(i);
                    continue;
                }
                if (Game.WorldToColumn(world + Vector3.up * age * 0.8f, _popupLayer, out var local)) rt.anchoredPosition = local;
                foreach (var g in rt.GetComponentsInChildren<Graphic>()) { var col = g.color; col.a = 1f - Mathf.Clamp01((age - 0.7f) / 0.5f); g.color = col; }
                _popups[i] = (rt, world, age);
            }
        }

        private void Refresh()
        {
            var day = Game.Day;
            if (day == null || _coins == null) return;
            var c = Game.Config;
            var r = day.Result;

            _coins.Value = Format.Number(day.CoinsNow);
            _happy.Value = r.Interested > 0 ? F("hud.happy", r.HappyPercent) : "–";
            _clock.Value = Format.Clock(Mathf.Min(Game.ClockHour, c.ClosingHour));
            float progress = Mathf.Clamp01(Game.DayClockSeconds / (c.HoursPerDay * Game.SecondsPerHour));
            var track = (RectTransform)_progressFill.transform.parent;
            ((RectTransform)_progressFill.transform).sizeDelta = new Vector2(track.rect.width * progress, 0);

            _sold.Value = Format.Number(r.CupsSold);
            _left.Value = Format.Number(day.CupsLeft);
            _earned.Value = Format.Signed(r.Sales);
            _price.Value = Format.Number(day.Price);
            var feeling = PlanRules.FeelingFor(c, day.Price);
            _say.Value = T(SayKey(feeling));
            _sayDot.color = PlanScreen.FeelingColor(feeling);

            // Event card: sold out beats weather news
            int hour = Mathf.FloorToInt(Game.ClockHour);
            string text;
            Color color;
            if (day.CupsLeft <= 0 && r.CupsSold > 0)
            {
                text = T("run.soldout");
                color = Palette.RedSoft;
            }
            else if (day.Weather.HasRain)
            {
                bool raining = hour >= day.Weather.RainStartHour;
                text = raining ? T("event.raining") : F("event.rainsoon", Format.Clock(day.Weather.RainStartHour));
                color = Palette.RedSoft;
            }
            else if (day.Weather.Id == WeatherIds.Sunny)
            {
                text = T("event.sunny");
                color = Palette.YellowSoft;
            }
            else
            {
                text = T("event.cloudy");
                color = Palette.PurpleSoft;
            }
            if (Game.DayClockSeconds >= c.HoursPerDay * Game.SecondsPerHour) text = T("run.closing");
            _event.Value = text;
            _eventCard.color = color;

            _restock.interactable = day.CanRestock;
            _promote.interactable = day.CanPromote;
            if (r.Promoted) UiKit.SetButtonText(_promote, T("run.promoted"));
        }

        private static string SayKey(PriceFeeling f)
        {
            switch (f)
            {
                case PriceFeeling.VeryCheap: return "say.cheap";
                case PriceFeeling.Fair: return "say.fair";
                case PriceFeeling.BitPricey: return "say.bitpricey";
                default: return "say.toopricey";
            }
        }
    }
}
