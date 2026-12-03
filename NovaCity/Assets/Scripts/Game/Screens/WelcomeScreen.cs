using UnityEngine;
using Vetanova.Game.UI;

namespace Vetanova.Game.Screens
{
    /// <summary>Figma "01 Welcome": logo, tagline, English / Arabic switch, start button.</summary>
    public sealed class WelcomeScreen : GameScreen
    {
        protected override void OnBuild()
        {
            // Top card
            var top = UiKit.Card(Root, Palette.Background, 28, "Top");
            var trt = (RectTransform)top.transform;
            UiKit.Row(trt, -30, 280, 0, 0);
            var logo = UiKit.Label(trt, T("app.name"), 50, Palette.Primary, true, TextAlign.Center, false);
            UiKit.Row((RectTransform)logo.transform, 80, 64);
            var tagline = UiKit.Label(trt, T("app.tagline"), 19, Palette.Ink, true, TextAlign.Center);
            UiKit.Row((RectTransform)tagline.transform, 150, 56, 30, 30);

            // Language switch: always "English | العربية" in that order on screen.
            var sw = UiKit.Card(trt, Color.white, 24, "Language");
            var swrt = (RectTransform)sw.transform;
            swrt.anchorMin = swrt.anchorMax = new Vector2(0.5f, 1);
            swrt.pivot = new Vector2(0.5f, 1);
            swrt.sizeDelta = new Vector2(232, 52);
            swrt.anchoredPosition = new Vector2(0, -220);
            LanguageButton(swrt, Language.English, T("lang.en"), 0f);
            LanguageButton(swrt, Language.Arabic, T("lang.ar"), 0.5f);

            // Bottom card
            var bottom = UiKit.Card(Root, Palette.Background, 28, "Bottom");
            var brt = (RectTransform)bottom.transform;
            UiKit.RowFromBottom(brt, -30, 250, 0, 0);

            bool hasSave = Game.State != null && Game.State.History.Count > 0;
            var start = UiKit.Button(brt, hasSave ? F("welcome.continue", Game.State.Day) : T("welcome.start"), Palette.Primary, Color.white, () => Game.ShowCity());
            UiKit.Row((RectTransform)start.transform, 22, 56);

            float y = 92;
            if (hasSave)
            {
                var fresh = UiKit.Button(brt, T("welcome.newgame"), Color.white, Palette.Primary, () =>
                {
                    Game.StartNewGame();
                    Game.ShowCity();
                });
                UiKit.Row((RectTransform)fresh.transform, y, 52);
                y += 66;
            }

            var footer = UiKit.Label(brt, T("welcome.footer"), 13, Palette.InkSoft, false, TextAlign.Center);
            UiKit.Row((RectTransform)footer.transform, y + 4, 40, 24, 24);
        }

        private static void LanguageButton(RectTransform parent, Language language, string text, float x)
        {
            bool active = Localization.Current == language;
            var b = UiKit.Button(parent, text, active ? Palette.Primary : Color.white, active ? Color.white : Palette.Ink,
                () => Localization.Current = language, 17, 20, "Lang " + language);
            var rt = (RectTransform)b.transform;
            rt.anchorMin = new Vector2(x, 0);
            rt.anchorMax = new Vector2(x + 0.5f, 1);
            rt.offsetMin = new Vector2(6, 8);
            rt.offsetMax = new Vector2(-6, -6);
        }
    }
}
