using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Vetanova.Game.UI;
using Vetanova.Game.World;

namespace Vetanova.Game.Screens
{
    /// <summary>Figma "04 City map": HUD, the 3D starter district with labelled pins, and the way into the juice stand.</summary>
    public sealed class CityScreen : GameScreen
    {
        private readonly List<(RectTransform pin, MapPin data)> _pins = new List<(RectTransform, MapPin)>();
        private RectTransform _pinLayer;

        protected override void OnBuild()
        {
            var state = Game.State;

            _pinLayer = UiKit.Fill(UiKit.Rect("Pins", Root));
            foreach (var pin in Game.City.Pins) AddPin(pin);

            // HUD
            Pill(Root, 16, 16, 108, Color.white, UiKit.CoinSprite, Color.white, Format.Number(state.Coins));
            Pill(Root, 132, 16, 100, Color.white, null, Color.white, F("hud.day", state.Day));
            Pill(Root, 240, 16, 84, Color.white, UiKit.Circle, Palette.Green, F("hud.happy", Mathf.RoundToInt(state.Reputation * 100)));
            var lang = UiKit.Button(Root, T("city.lang"), Palette.Primary, Color.white,
                () => Localization.Current = Localization.IsRtl ? Language.English : Language.Arabic, 18, 21, "Language");
            UiKit.PlaceTrailing((RectTransform)lang.transform, 16, 16, 46, 42);

            // Title
            var title = UiKit.Card(Root, new Color(1, 1, 1, 0.92f), 20, "Title");
            UiKit.Place((RectTransform)title.transform, 16, 70, 220, 64);
            var t1 = UiKit.Label(title.transform, T("city.title"), 22, Palette.Ink, true, TextAlign.Leading, false);
            UiKit.Row((RectTransform)t1.transform, 6, 30, 14, 10);
            var t2 = UiKit.Label(title.transform, T("city.subtitle"), 14, Palette.InkSoft, false, TextAlign.Leading, false);
            UiKit.Row((RectTransform)t2.transform, 34, 24, 14, 10);

            // Bottom card
            var card = UiKit.Card(Root, Color.white, 26, "Bottom");
            var crt = (RectTransform)card.transform;
            UiKit.RowFromBottom(crt, 16, 150, 16, 16);
            var hint = UiKit.Label(crt, T("city.hint"), 16, Palette.Ink, false, TextAlign.Leading);
            UiKit.Row((RectTransform)hint.transform, 14, 50, 18, 18);
            var open = UiKit.Button(crt, T("city.open"), Palette.Primary, Color.white, () => Game.ShowPlan());
            UiKit.Row((RectTransform)open.transform, 76, 56, 16, 16);
        }

        private void AddPin(MapPin pin)
        {
            Color dot = pin.Playable ? Palette.Lemon : pin.Locked ? Palette.InkSoft : Palette.Primary;
            var card = UiKit.Card(_pinLayer, pin.Playable ? Palette.Ink : Color.white, 16, "Pin " + pin.Id);
            var rt = (RectTransform)card.transform;
            string text = T(pin.LabelKey);
            int size = pin.Playable ? 15 : 13;
            float width = Mathf.Clamp(18 + 22 + text.Length * (size * 0.62f), 70, 210);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(width, pin.Playable ? 38 : 32);
            var icon = UiKit.Icon(card.transform, UiKit.Circle, dot);
            UiKit.Place((RectTransform)icon.transform, 10, pin.Playable ? 11 : 9, 15, 15);
            var label = UiKit.Label(card.transform, text, size, pin.Playable ? Color.white : Palette.Ink, true, TextAlign.Leading, false);
            UiKit.Fill((RectTransform)label.transform, 30, 0, 8, 0);

            var button = card.gameObject.AddComponent<Button>();
            button.onClick.AddListener(() =>
            {
                if (pin.Playable) Game.ShowPlan();
                else UiKit.Toast(Root, T(pin.Locked ? "toast.locked" : "toast.soon"));
            });
            _pins.Add((rt, pin));
        }

        public override void Tick()
        {
            var juicePlot = Game.City.PlotFor(Game.Plan.LocationId);
            foreach (var (rt, pin) in _pins)
            {
                var anchor = pin.Playable ? juicePlot.Position + new Vector3(0, 3.2f, 0) : pin.Anchor;
                if (Game.WorldToColumn(anchor, _pinLayer, out var local))
                {
                    rt.gameObject.SetActive(true);
                    rt.anchoredPosition = local;
                }
                else rt.gameObject.SetActive(false);
            }
        }
    }
}
