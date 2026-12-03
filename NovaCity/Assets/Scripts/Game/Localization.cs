using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Vetanova.Game
{
    public enum Language
    {
        English,
        Arabic,
    }

    /// <summary>
    /// Loads strings from Resources/Localization/en.txt and ar.txt ("key = value" lines).
    /// Strings are returned in logical order; <see cref="UI.LocalizedLabel"/> shapes
    /// and reorders Arabic for drawing.
    /// </summary>
    public static class Localization
    {
        private const string PrefKey = "vetanova.language";
        private static readonly Dictionary<Language, Dictionary<string, string>> Tables = new Dictionary<Language, Dictionary<string, string>>();
        private static Language _current = Language.English;
        private static bool _loadedPref;

        public static event Action Changed;

        public static Language Current
        {
            get
            {
                if (!_loadedPref)
                {
                    _loadedPref = true;
                    _current = PlayerPrefs.GetInt(PrefKey, 0) == 1 ? Language.Arabic : Language.English;
                }
                return _current;
            }
            set
            {
                _loadedPref = true;
                if (_current == value) return;
                _current = value;
                PlayerPrefs.SetInt(PrefKey, value == Language.Arabic ? 1 : 0);
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }

        public static bool IsRtl => Current == Language.Arabic;

        public static string Get(string key)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;
            if (Table(Current).TryGetValue(key, out var value)) return value;
            if (Table(Language.English).TryGetValue(key, out value)) return value;
            return key; // makes missing strings easy to spot
        }

        public static string Format(string key, params object[] args)
        {
            var pattern = Get(key);
            if (args == null || args.Length == 0) return pattern;
            var formatted = new object[args.Length];
            for (int i = 0; i < args.Length; i++)
                formatted[i] = args[i] is IFormattable f ? f.ToString(null, CultureInfo.InvariantCulture) : args[i];
            try { return string.Format(CultureInfo.InvariantCulture, pattern, formatted); }
            catch (FormatException) { return pattern; }
        }

        private static Dictionary<string, string> Table(Language language)
        {
            if (Tables.TryGetValue(language, out var table)) return table;
            table = new Dictionary<string, string>();
            var asset = Resources.Load<TextAsset>("Localization/" + (language == Language.Arabic ? "ar" : "en"));
            if (asset != null) Parse(asset.text, table);
            else Debug.LogWarning("Missing localization file for " + language);
            Tables[language] = table;
            return table;
        }

        public static void Parse(string text, Dictionary<string, string> into)
        {
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                var key = line.Substring(0, eq).Trim();
                var value = line.Substring(eq + 1).Trim().Replace("\\n", "\n");
                into[key] = value;
            }
        }
    }
}
