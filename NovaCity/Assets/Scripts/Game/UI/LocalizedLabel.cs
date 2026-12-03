using System.Text;
using UnityEngine;
using UnityEngine.UI;
using Vetanova.Text;

namespace Vetanova.Game.UI
{
    public enum TextAlign
    {
        Leading,   // left in English, right in Arabic
        Center,
        Trailing,  // right in English, left in Arabic
    }

    /// <summary>
    /// Wraps a uGUI Text so that Arabic is drawn correctly: letters are joined
    /// (<see cref="ArabicShaper"/>), each wrapped line is put in right-to-left order
    /// (<see cref="Bidi"/>), and alignment follows the reading direction.
    /// Set <see cref="Value"/> instead of Text.text.
    /// </summary>
    [RequireComponent(typeof(UnityEngine.UI.Text))]
    public sealed class LocalizedLabel : MonoBehaviour
    {
        [SerializeField, TextArea] private string value = string.Empty;
        [SerializeField] private TextAlign align = TextAlign.Leading;
        [SerializeField] private bool wrap = true;
        [SerializeField] private bool middle = true;

        private UnityEngine.UI.Text _text;
        private bool _refreshing;
        private float _lastWidth = -1f;

        public UnityEngine.UI.Text Text => _text != null ? _text : (_text = GetComponent<UnityEngine.UI.Text>());

        public string Value
        {
            get => value;
            set
            {
                if (this.value == value && Text.text.Length > 0) return;
                this.value = value ?? string.Empty;
                Refresh();
            }
        }

        public void Configure(TextAlign alignment, bool wrapLines, bool verticallyCentered)
        {
            align = alignment;
            wrap = wrapLines;
            middle = verticallyCentered;
            Refresh();
        }

        private void OnEnable() => Refresh();

        private void OnRectTransformDimensionsChange()
        {
            if (!isActiveAndEnabled) return;
            float w = ((RectTransform)transform).rect.width;
            if (Mathf.Abs(w - _lastWidth) > 0.5f) Refresh();
        }

        private TextAnchor Anchor(bool rtl)
        {
            bool left = align == TextAlign.Leading ? !rtl : (align == TextAlign.Trailing && rtl);
            if (align == TextAlign.Center)
                return middle ? TextAnchor.MiddleCenter : TextAnchor.UpperCenter;
            if (left) return middle ? TextAnchor.MiddleLeft : TextAnchor.UpperLeft;
            return middle ? TextAnchor.MiddleRight : TextAnchor.UpperRight;
        }

        public void Refresh()
        {
            if (_refreshing) return;
            _refreshing = true;
            try
            {
                var t = Text;
                bool rtl = Localization.IsRtl;
                t.alignment = Anchor(rtl);
                var rect = ((RectTransform)transform).rect;
                _lastWidth = rect.width;

                if (!ArabicShaper.ContainsArabic(value))
                {
                    t.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
                    t.text = value;
                    return;
                }

                string shaped = ArabicShaper.Shape(value);
                if (!wrap || rect.width <= 1f || t.font == null)
                {
                    t.horizontalOverflow = HorizontalWrapMode.Overflow;
                    t.text = VisualLines(shaped.Split('\n'));
                    return;
                }

                // Let Unity find the line breaks on the logical text (word widths do
                // not depend on order), then reorder each line for right-to-left drawing.
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
                var settings = t.GetGenerationSettings(rect.size);
                settings.horizontalOverflow = HorizontalWrapMode.Wrap;
                var generator = new TextGenerator();
                generator.Populate(shaped, settings);
                var lines = generator.lines;
                var parts = new string[Mathf.Max(1, lines.Count)];
                if (lines.Count == 0)
                {
                    parts[0] = shaped;
                }
                else
                {
                    for (int i = 0; i < lines.Count; i++)
                    {
                        int start = Mathf.Clamp(lines[i].startCharIdx, 0, shaped.Length);
                        int end = i + 1 < lines.Count ? Mathf.Clamp(lines[i + 1].startCharIdx, start, shaped.Length) : shaped.Length;
                        parts[i] = shaped.Substring(start, end - start).Trim('\n', ' ');
                    }
                }
                // Lines are already broken; stop Unity from wrapping them again.
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                t.text = VisualLines(parts);
            }
            finally
            {
                _refreshing = false;
            }
        }

        private static string VisualLines(string[] lines)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < lines.Length; i++)
            {
                if (i > 0) sb.Append('\n');
                sb.Append(Bidi.ToVisual(lines[i]));
            }
            return sb.ToString();
        }
    }
}
