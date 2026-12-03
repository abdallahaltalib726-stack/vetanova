using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Vetanova.Game.UI
{
    /// <summary>
    /// Builds the 2D overlay from code: rounded cards, labels, buttons and the coin icon,
    /// styled after the Figma UI kit. Positions are given from the top and the
    /// "leading" edge (left in English, right in Arabic) so every screen mirrors
    /// automatically for right-to-left.
    /// </summary>
    public static class UiKit
    {
        private static Font _regular, _bold;
        private static readonly Dictionary<int, Sprite> RoundedCache = new Dictionary<int, Sprite>();
        private static Sprite _circle, _coin;

        public static Font Regular => _regular != null ? _regular : (_regular = LoadFont("Fonts/DejaVuSans"));
        public static Font Bold => _bold != null ? _bold : (_bold = LoadFont("Fonts/DejaVuSans-Bold"));

        private static bool Rtl => Localization.IsRtl;

        private static Font LoadFont(string path)
        {
            var f = Resources.Load<Font>(path);
            if (f != null) return f;
            Debug.LogWarning("Font not found at Resources/" + path + ", using Unity's built-in font (no Arabic shapes).");
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        // ---------- Sprites ----------

        public static Sprite Rounded(int radius = 24)
        {
            if (RoundedCache.TryGetValue(radius, out var s) && s != null) return s;
            int size = radius * 2 + 4;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            float r = radius;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float cx = Mathf.Clamp(x + 0.5f, r, size - r);
                float cy = Mathf.Clamp(y + 0.5f, r, size - r);
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                byte a = (byte)(Mathf.Clamp01(r - d + 0.5f) * 255);
                px[y * size + x] = new Color32(255, 255, 255, a);
            }
            tex.SetPixels32(px);
            tex.Apply();
            var border = new Vector4(radius + 1, radius + 1, radius + 1, radius + 1);
            s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            RoundedCache[radius] = s;
            return s;
        }

        public static Sprite Circle => _circle != null ? _circle : (_circle = MakeCircle(64, Color.white, Color.white, 0f));

        /// <summary>Gold "Nova coin" icon.</summary>
        public static Sprite CoinSprite => _coin != null ? _coin : (_coin = MakeCircle(64, Palette.Coin, Palette.CoinRim, 0.18f));

        private static Sprite MakeCircle(int size, Color fill, Color rim, float rimWidth)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float r = size / 2f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                float a = Mathf.Clamp01(r - d);
                bool inRim = d > r * (1f - rimWidth) || (rimWidth > 0 && Mathf.Abs(d - r * 0.55f) < r * 0.07f);
                var c = inRim ? rim : fill;
                c.a = a;
                tex.SetPixel(x, y, c);
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        // ---------- Rects ----------

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5; // UI
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>Fills the parent, with optional margins (leading, top, trailing, bottom).</summary>
        public static RectTransform Fill(RectTransform rt, float leading = 0, float top = 0, float trailing = 0, float bottom = 0)
        {
            float left = Rtl ? trailing : leading;
            float right = Rtl ? leading : trailing;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        /// <summary>Places a box at (x from the leading edge, y from the top) with a fixed size.</summary>
        public static RectTransform Place(RectTransform rt, float x, float y, float w, float h)
        {
            float ax = Rtl ? 1f : 0f;
            rt.anchorMin = rt.anchorMax = new Vector2(ax, 1f);
            rt.pivot = new Vector2(ax, 1f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(Rtl ? -x : x, -y);
            return rt;
        }

        /// <summary>Stretches horizontally (margins from both sides) at y from the top.</summary>
        public static RectTransform Row(RectTransform rt, float y, float h, float leading = 20, float trailing = 20)
        {
            float left = Rtl ? trailing : leading;
            float right = Rtl ? leading : trailing;
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(0.5f, 1);
            rt.offsetMin = new Vector2(left, -y - h);
            rt.offsetMax = new Vector2(-right, -y);
            return rt;
        }

        /// <summary>Stretches horizontally at y from the bottom.</summary>
        public static RectTransform RowFromBottom(RectTransform rt, float yFromBottom, float h, float leading = 20, float trailing = 20)
        {
            float left = Rtl ? trailing : leading;
            float right = Rtl ? leading : trailing;
            rt.anchorMin = new Vector2(0, 0);
            rt.anchorMax = new Vector2(1, 0);
            rt.pivot = new Vector2(0.5f, 0);
            rt.offsetMin = new Vector2(left, yFromBottom);
            rt.offsetMax = new Vector2(-right, yFromBottom + h);
            return rt;
        }

        /// <summary>Places a box of a fixed size at the trailing edge (right in English).</summary>
        public static RectTransform PlaceTrailing(RectTransform rt, float x, float y, float w, float h)
        {
            float ax = Rtl ? 0f : 1f;
            rt.anchorMin = rt.anchorMax = new Vector2(ax, 1f);
            rt.pivot = new Vector2(ax, 1f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(Rtl ? x : -x, -y);
            return rt;
        }

        /// <summary>Splits the parent's width into equal columns; returns column i (counted from the leading edge).</summary>
        public static RectTransform Column(RectTransform rt, int index, int count, float gap, float y, float h)
        {
            int i = Rtl ? count - 1 - index : index;
            float share = 1f / count;
            rt.anchorMin = new Vector2(i * share, 1);
            rt.anchorMax = new Vector2((i + 1) * share, 1);
            rt.pivot = new Vector2(0.5f, 1);
            float half = gap / 2f;
            rt.offsetMin = new Vector2(i == 0 ? 0 : half, -y - h);
            rt.offsetMax = new Vector2(i == count - 1 ? 0 : -half, -y);
            return rt;
        }

        /// <summary>A vertical scroll area filling the parent. Returns the content rect; set its height after adding children.</summary>
        public static RectTransform ScrollArea(RectTransform parent, out ScrollRect scroll)
        {
            var view = Fill(Rect("Scroll", parent));
            view.gameObject.AddComponent<RectMask2D>();
            var hit = view.gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0); // lets the whole area receive drags
            scroll = view.gameObject.AddComponent<ScrollRect>();
            var content = Rect("Content", view);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.offsetMin = Vector2.zero;
            content.offsetMax = Vector2.zero;
            scroll.content = content;
            scroll.viewport = view;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 24f;
            return content;
        }

        public static void SetHeight(RectTransform content, float height)
        {
            content.sizeDelta = new Vector2(content.sizeDelta.x, height);
        }

        // ---------- Widgets ----------

        public static Image Card(Transform parent, Color color, int radius = 24, string name = "Card")
        {
            var rt = Rect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = Rounded(radius);
            img.type = Image.Type.Sliced;
            img.color = color;
            return img;
        }

        public static LocalizedLabel Label(Transform parent, string text, int size, Color color, bool bold = false,
            TextAlign align = TextAlign.Leading, bool wrap = true, bool middle = true, string name = "Label")
        {
            var rt = Rect(name, parent);
            var t = rt.gameObject.AddComponent<UnityEngine.UI.Text>();
            t.font = bold ? Bold : Regular;
            t.fontSize = size;
            t.color = color;
            t.raycastTarget = false;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = false;
            t.lineSpacing = 1.05f;
            var label = rt.gameObject.AddComponent<LocalizedLabel>();
            label.Configure(align, wrap, middle);
            label.Value = text;
            return label;
        }

        public static Button Button(Transform parent, string text, Color background, Color textColor, UnityAction onClick,
            int fontSize = 20, int radius = 18, string name = "Button")
        {
            var img = Card(parent, background, radius, name);
            // Darker strip at the bottom, like the Figma buttons
            var shadow = Card(img.transform, Color.Lerp(background, Color.black, 0.22f), radius, "Shadow");
            var srt = (RectTransform)shadow.transform;
            srt.anchorMin = Vector2.zero;
            srt.anchorMax = Vector2.one;
            srt.offsetMin = new Vector2(0, -4);
            srt.offsetMax = new Vector2(0, -4);
            shadow.transform.SetAsFirstSibling();
            shadow.raycastTarget = false;
            // Re-draw the face on top of the shadow
            var face = Card(img.transform, background, radius, "Face");
            Fill((RectTransform)face.transform);
            face.raycastTarget = false;
            img.color = new Color(0, 0, 0, 0);

            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = face;
            var colors = btn.colors;
            colors.highlightedColor = new Color(0.95f, 0.95f, 0.95f, 1f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            colors.disabledColor = new Color(0.75f, 0.75f, 0.75f, 0.6f);
            btn.colors = colors;
            if (onClick != null) btn.onClick.AddListener(onClick);

            var label = Label(img.transform, text, fontSize, textColor, true, TextAlign.Center, false, true, "Text");
            Fill((RectTransform)label.transform, 8, 0, 8, 0);
            return btn;
        }

        public static void SetButtonText(Button b, string text)
        {
            var l = b.GetComponentInChildren<LocalizedLabel>();
            if (l != null) l.Value = text;
        }

        public static Image Icon(Transform parent, Sprite sprite, Color color, string name = "Icon")
        {
            var rt = Rect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            img.preserveAspect = true;
            return img;
        }

        /// <summary>A number with a coin icon after it ("120 ●"), mirrored in Arabic.</summary>
        public static LocalizedLabel CoinAmount(Transform parent, string text, int size, Color color, float iconSize, out RectTransform root)
        {
            root = Rect("CoinAmount", parent);
            var label = Label(root, text, size, color, true, TextAlign.Trailing, false, true, "Amount");
            Fill((RectTransform)label.transform, 0, 0, iconSize + 6, 0);
            var icon = Icon(root, CoinSprite, Color.white, "Coin");
            var irt = (RectTransform)icon.transform;
            float ax = Rtl ? 0f : 1f;
            irt.anchorMin = irt.anchorMax = new Vector2(ax, 0.5f);
            irt.pivot = new Vector2(ax, 0.5f);
            irt.sizeDelta = new Vector2(iconSize, iconSize);
            irt.anchoredPosition = Vector2.zero;
            return label;
        }

        /// <summary>Round "−" / "+" stepper button.</summary>
        public static Button RoundButton(Transform parent, string symbol, UnityAction onClick)
        {
            var btn = Button(parent, symbol, Palette.PrimarySoft, Palette.Primary, onClick, 28, 26, "Step " + symbol);
            return btn;
        }

        public static void Toast(RectTransform root, string message, float seconds = 2.2f)
        {
            var host = root.GetComponentInParent<Canvas>();
            if (host == null) return;
            var card = Card(host.transform, Palette.Ink, 20, "Toast");
            var rt = (RectTransform)card.transform;
            rt.anchorMin = new Vector2(0.5f, 0);
            rt.anchorMax = new Vector2(0.5f, 0);
            rt.pivot = new Vector2(0.5f, 0);
            rt.sizeDelta = new Vector2(330, 64);
            rt.anchoredPosition = new Vector2(0, 120);
            var l = Label(card.transform, message, 16, Color.white, true, TextAlign.Center);
            Fill((RectTransform)l.transform, 14, 4, 14, 4);
            UnityEngine.Object.Destroy(card.gameObject, seconds);
        }
    }
}
