using UnityEngine;
using UnityEngine.UI;
using Vetanova.Game.UI;

namespace Vetanova.Game.Screens
{
    /// <summary>One full screen of the 2D overlay. Screens are rebuilt from code when the language changes.</summary>
    public abstract class GameScreen
    {
        protected GameController Game;
        protected RectTransform Root;

        public void Build(RectTransform root, GameController game)
        {
            Root = root;
            Game = game;
            OnBuild();
        }

        protected abstract void OnBuild();
        public virtual void Tick() { }
        public virtual void Dispose() { }

        protected static string T(string key) => Localization.Get(key);
        protected static string F(string key, params object[] args) => Localization.Format(key, args);

        // ---------- Shared pieces ----------

        /// <summary>Rounded "pill" with a coloured dot or the coin, like the Figma HUD.</summary>
        protected static LocalizedLabel Pill(RectTransform parent, float x, float y, float w, Color background, Sprite icon, Color iconColor, string text, bool trailing = false)
        {
            var card = UiKit.Card(parent, background, 21, "Pill");
            var rt = (RectTransform)card.transform;
            if (trailing) UiKit.PlaceTrailing(rt, x, y, w, 42); else UiKit.Place(rt, x, y, w, 42);
            if (icon != null)
            {
                var img = UiKit.Icon(card.transform, icon, iconColor);
                UiKit.Place((RectTransform)img.transform, 10, 9, 24, 24);
            }
            var label = UiKit.Label(card.transform, text, 18, Palette.Ink, true, TextAlign.Leading, false);
            UiKit.Fill((RectTransform)label.transform, icon != null ? 40 : 14, 0, 10, 0);
            return label;
        }

        /// <summary>Opaque rounded sheet from <paramref name="top"/> to the bottom of the screen.</summary>
        protected RectTransform Sheet(float top, Color color)
        {
            var sheet = UiKit.Card(Root, color, 28, "Sheet");
            var rt = (RectTransform)sheet.transform;
            rt.anchorMin = new Vector2(0, 0);
            rt.anchorMax = new Vector2(1, 1);
            rt.offsetMin = new Vector2(0, -30); // hide the bottom corners
            rt.offsetMax = new Vector2(0, -top);
            var content = UiKit.Rect("Content", rt);
            content.anchorMin = Vector2.zero;
            content.anchorMax = Vector2.one;
            content.offsetMin = new Vector2(0, 30);
            content.offsetMax = Vector2.zero;
            return content;
        }

        protected static Image Divider(RectTransform parent, float y, float leading = 16, float trailing = 16)
        {
            var line = UiKit.Card(parent, new Color(0.12f, 0.14f, 0.25f, 0.1f), 2, "Divider");
            UiKit.Row((RectTransform)line.transform, y, 2, leading, trailing);
            return line;
        }

        /// <summary>"label ........ amount ●" row used on the plan and results cards.</summary>
        protected static LocalizedLabel MoneyRow(RectTransform parent, float y, string label, string amount, Color amountColor, int size = 17, bool boldLabel = false)
        {
            var row = UiKit.Row(UiKit.Rect("Row", parent), y, 30, 16, 16);
            var l = UiKit.Label(row, label, size, Palette.InkSoft, boldLabel, TextAlign.Leading, false);
            UiKit.Fill((RectTransform)l.transform, 0, 0, 120, 0);
            var amountLabel = UiKit.CoinAmount(row, amount, size + 2, amountColor, 22, out var amountRoot);
            UiKit.PlaceTrailing(amountRoot, 0, 0, 130, 30);
            return amountLabel;
        }
    }
}
