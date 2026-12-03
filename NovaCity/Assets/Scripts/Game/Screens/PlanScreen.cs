using UnityEngine;
using UnityEngine.UI;
using Vetanova.Economy;
using Vetanova.Game.UI;

namespace Vetanova.Game.Screens
{
    /// <summary>
    /// Figma "06 Plan your stand": where to sell, price per cup (with cost / profit
    /// and how customers feel), how many cups to make, and the coins box.
    /// All numbers come from <see cref="PlanRules"/>.
    /// </summary>
    public sealed class PlanScreen : GameScreen
    {
        private LocalizedLabel _price, _costChip, _profitChip, _feeling, _cups;
        private LocalizedLabel _coins, _setup, _stock, _stockLabel, _left, _locationHint, _warning;
        private Image _feelingDot;
        private Button _open;
        private readonly Button[] _locationButtons = new Button[2];

        protected override void OnBuild()
        {
            var config = Game.Config;

            // Over the 3D view: back button, business tag and forecast
            var back = UiKit.Button(Root, Localization.IsRtl ? "→" : "←", Color.white, Palette.Ink, () => Game.ShowCity(), 22, 21, "Back");
            UiKit.Place((RectTransform)back.transform, 16, 16, 46, 42);
            Pill(Root, 16, 16, 150, Color.white, UiKit.Circle, Palette.Lemon, T("pin.juice"), true);
            var forecast = DaySimulation.ForecastFor(config, Game.State);
            Pill(Root, 16, 66, 230, Color.white, UiKit.Circle, forecast.HasRain ? Palette.Sky : Palette.Yellow, F("plan.forecast", T(forecast.NameKey)));

            var sheet = Sheet(150, Palette.Background);
            // The open button stays fixed at the bottom; everything else can scroll on short screens.
            var scrollHost = UiKit.Fill(UiKit.Rect("ScrollHost", sheet), 0, 0, 0, 112);
            var content = UiKit.ScrollArea(scrollHost, out _);

            var title = UiKit.Label(content, T("plan.title"), 26, Palette.Ink, true, TextAlign.Leading, false);
            UiKit.Row((RectTransform)title.transform, 14, 36);

            var where = UiKit.Label(content, T("plan.where"), 15, Palette.InkSoft, false, TextAlign.Leading, false);
            UiKit.Row((RectTransform)where.transform, 52, 20);
            var row = UiKit.Row(UiKit.Rect("Locations", content), 76, 42);
            for (int i = 0; i < 2 && i < config.Locations.Count; i++)
            {
                var loc = config.Locations[i];
                var b = UiKit.Button(row, T(loc.NameKey), Color.white, Palette.Ink, () => { Game.SetLocation(loc.Id); Refresh(); }, 15, 21, "Location " + loc.Id);
                UiKit.Column((RectTransform)b.transform, i, 2, 10, 0, 42);
                _locationButtons[i] = b;
            }
            _locationHint = UiKit.Label(content, "", 13, Palette.InkSoft, false, TextAlign.Leading);
            UiKit.Row((RectTransform)_locationHint.transform, 122, 32);

            // Price card
            float y = 160;
            var price = UiKit.Card(content, Color.white, 24, "Price");
            var prt = UiKit.Row((RectTransform)price.transform, y, 150);
            var ptitle = UiKit.Label(prt, T("plan.price"), 19, Palette.Ink, true, TextAlign.Leading, false);
            UiKit.Row((RectTransform)ptitle.transform, 10, 28, 18, 18);
            Stepper(prt, 40, () => ChangePrice(-1), () => ChangePrice(+1), out _price);
            _costChip = Chip(prt, 0, 96, Palette.RedSoft);
            _profitChip = Chip(prt, 1, 96, Palette.GreenSoft);
            _feeling = UiKit.Label(prt, "", 14, Palette.Ink, true, TextAlign.Leading, false);
            UiKit.Row((RectTransform)_feeling.transform, 124, 20, 40, 18);
            _feelingDot = UiKit.Icon(prt, UiKit.Circle, Palette.Green);
            UiKit.Place((RectTransform)_feelingDot.transform, 18, 127, 14, 14);

            // Cups card
            y += 162;
            var cups = UiKit.Card(content, Color.white, 24, "Cups");
            var crt = UiKit.Row((RectTransform)cups.transform, y, 118);
            var ctitle = UiKit.Label(crt, T("plan.cups"), 19, Palette.Ink, true, TextAlign.Leading, false);
            UiKit.Row((RectTransform)ctitle.transform, 10, 28, 18, 18);
            Stepper(crt, 40, () => ChangeCups(-1), () => ChangeCups(+1), out _cups, false);
            var spoil = UiKit.Label(crt, T("plan.spoil"), 14, Palette.InkSoft, false, TextAlign.Leading, false);
            UiKit.Row((RectTransform)spoil.transform, 92, 20, 18, 18);

            // Coins box
            y += 130;
            var box = UiKit.Card(content, Palette.YellowSoft, 24, "Coins");
            var brt = UiKit.Row((RectTransform)box.transform, y, 140);
            _coins = MoneyRow(brt, 8, T("plan.mycoins"), "", Palette.Ink);
            _setup = MoneyRow(brt, 38, T("plan.setup"), "", Palette.Red);
            _stock = MoneyRow(brt, 68, "", "", Palette.Red);
            _stockLabel = _stock.transform.parent.parent.GetComponentInChildren<LocalizedLabel>();
            Divider(brt, 102);
            _left = MoneyRow(brt, 106, T("plan.left"), "", Palette.Green, 17, true);

            UiKit.SetHeight(content, y + 140 + 16);

            _warning = UiKit.Label(sheet, "", 14, Palette.Red, true, TextAlign.Center);
            UiKit.RowFromBottom((RectTransform)_warning.transform, 86, 22);
            _open = UiKit.Button(sheet, T("plan.open"), Palette.Primary, Color.white, () => Game.OpenStand(), 21);
            UiKit.RowFromBottom((RectTransform)_open.transform, 22, 58);

            Refresh();
        }

        private static LocalizedLabel Chip(RectTransform parent, int index, float y, Color color)
        {
            var chip = UiKit.Card(parent, color, 16, "Chip");
            UiKit.Place((RectTransform)chip.transform, 18 + index * 112, y - 4, 104, 30);
            var label = UiKit.Label(chip.transform, "", 14, Palette.Ink, true, TextAlign.Center, false);
            UiKit.Fill((RectTransform)label.transform, 6, 0, 6, 0);
            return label;
        }

        /// <summary>[−]  value  [+] row. In Arabic the buttons swap sides automatically.</summary>
        private static void Stepper(RectTransform parent, float y, UnityEngine.Events.UnityAction minus, UnityEngine.Events.UnityAction plus, out LocalizedLabel value, bool coin = true)
        {
            var m = UiKit.RoundButton(parent, "−", minus);
            UiKit.Place((RectTransform)m.transform, 18, y, 52, 46);
            var p = UiKit.RoundButton(parent, "+", plus);
            UiKit.PlaceTrailing((RectTransform)p.transform, 18, y, 52, 46);
            if (coin)
            {
                value = UiKit.CoinAmount(parent, "", 30, Palette.Ink, 28, out var root);
                root.anchorMin = root.anchorMax = new Vector2(0.5f, 1);
                root.pivot = new Vector2(0.5f, 1);
                root.sizeDelta = new Vector2(120, 46);
                root.anchoredPosition = new Vector2(0, -y);
            }
            else
            {
                value = UiKit.Label(parent, "", 30, Palette.Ink, true, TextAlign.Center, false);
                var rt = (RectTransform)value.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1);
                rt.pivot = new Vector2(0.5f, 1);
                rt.sizeDelta = new Vector2(180, 46);
                rt.anchoredPosition = new Vector2(0, -y);
            }
        }

        private void ChangePrice(int delta)
        {
            Game.Plan.Price = Mathf.Clamp(Game.Plan.Price + delta, Game.Config.MinPrice, Game.Config.MaxPrice);
            Refresh();
        }

        private void ChangeCups(int direction)
        {
            var c = Game.Config;
            int max = PlanRules.MaxAffordableCups(c, Game.State);
            int next = Game.Plan.Cups + direction * c.CupStep;
            next = Mathf.Clamp(next, c.MinCups, Mathf.Min(c.MaxCups, max));
            Game.Plan.Cups = next;
            Refresh();
        }

        private void Refresh()
        {
            var c = Game.Config;
            var plan = Game.Plan;
            var costs = PlanRules.Preview(c, Game.State, plan);

            for (int i = 0; i < _locationButtons.Length; i++)
            {
                if (_locationButtons[i] == null) continue;
                bool active = c.Locations[i].Id == plan.LocationId;
                var face = _locationButtons[i].transform.Find("Face").GetComponent<Image>();
                face.color = active ? Palette.Primary : Color.white;
                var shadow = _locationButtons[i].transform.Find("Shadow").GetComponent<Image>();
                shadow.color = active ? Palette.PrimaryDark : new Color(0.85f, 0.86f, 0.92f);
                _locationButtons[i].GetComponentInChildren<LocalizedLabel>().Text.color = active ? Color.white : Palette.Ink;
            }
            _locationHint.Value = T(c.GetLocation(plan.LocationId).NameKey + ".hint");

            _price.Value = Format.Number(plan.Price);
            _costChip.Value = F("plan.cost", c.CostPerCup);
            _profitChip.Value = F("plan.profit", Format.Signed(costs.ProfitPerCup));
            var feeling = PlanRules.FeelingFor(c, plan.Price);
            _feeling.Value = T(FeelingKey(feeling));
            _feelingDot.color = FeelingColor(feeling);

            _cups.Value = Format.Number(plan.Cups) + " " + T("plan.cupsunit");

            _coins.Value = Format.Number(costs.CoinsNow);
            _setup.Value = Format.Negative(costs.SetupCost);
            _setup.transform.parent.parent.gameObject.SetActive(costs.SetupCost > 0);
            _stock.Value = Format.Negative(costs.StockCost);
            if (_stockLabel != null) _stockLabel.Value = F("plan.stock", plan.Cups, c.CostPerCup);
            _left.Value = Format.Number(costs.CoinsAfterOpening);
            _left.Text.color = costs.CoinsAfterOpening >= 0 ? Palette.Green : Palette.Red;

            _warning.Value = costs.Affordable ? "" : T("plan.notenough");
            _open.interactable = costs.Affordable;
        }

        public static string FeelingKey(PriceFeeling f)
        {
            switch (f)
            {
                case PriceFeeling.VeryCheap: return "feel.cheap";
                case PriceFeeling.Fair: return "feel.fair";
                case PriceFeeling.BitPricey: return "feel.bitpricey";
                default: return "feel.toopricey";
            }
        }

        public static Color FeelingColor(PriceFeeling f)
        {
            switch (f)
            {
                case PriceFeeling.VeryCheap: return Palette.Sky;
                case PriceFeeling.Fair: return Palette.Green;
                case PriceFeeling.BitPricey: return Palette.Yellow;
                default: return Palette.Red;
            }
        }
    }
}
