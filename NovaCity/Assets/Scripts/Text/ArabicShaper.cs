using System.Collections.Generic;
using System.Text;

namespace Vetanova.Text
{
    /// <summary>
    /// Joins Arabic letters into their connected shapes (isolated, initial, medial,
    /// final) using Unicode "Arabic Presentation Forms-B", including lam-alef
    /// ligatures. Unity's built-in uGUI Text draws one glyph per character and does
    /// no shaping, so without this Arabic shows as separate, unjoined letters.
    ///
    /// The output stays in logical (reading) order. <see cref="Bidi.ToVisual"/>
    /// then puts each line in left-to-right drawing order.
    ///
    /// When the project moves to TextMeshPro with a shaping plugin (the plan
    /// suggests RTLTMPro), this class can be dropped.
    /// </summary>
    public static class ArabicShaper
    {
        private enum Joining { None, Right, Dual }

        // isolated, final, initial, medial (0 means the form does not exist)
        private struct Forms
        {
            public char Isolated, Final, Initial, Medial;
            public Joining Type;
        }

        private static readonly Dictionary<char, Forms> Table = BuildTable();

        private static Dictionary<char, Forms> BuildTable()
        {
            var t = new Dictionary<char, Forms>();
            void R(int c, int iso, int fin) => t[(char)c] = new Forms { Isolated = (char)iso, Final = (char)fin, Type = Joining.Right };
            void D(int c, int iso) => t[(char)c] = new Forms
            {
                Isolated = (char)iso, Final = (char)(iso + 1), Initial = (char)(iso + 2), Medial = (char)(iso + 3), Type = Joining.Dual,
            };

            t['ء'] = new Forms { Isolated = 'ﺀ', Type = Joining.None }; // hamza
            R(0x0622, 0xFE81, 0xFE82); // alef with madda
            R(0x0623, 0xFE83, 0xFE84); // alef with hamza above
            R(0x0624, 0xFE85, 0xFE86); // waw with hamza
            R(0x0625, 0xFE87, 0xFE88); // alef with hamza below
            D(0x0626, 0xFE89);         // yeh with hamza
            R(0x0627, 0xFE8D, 0xFE8E); // alef
            D(0x0628, 0xFE8F);         // beh
            R(0x0629, 0xFE93, 0xFE94); // teh marbuta
            D(0x062A, 0xFE95);         // teh
            D(0x062B, 0xFE99);         // theh
            D(0x062C, 0xFE9D);         // jeem
            D(0x062D, 0xFEA1);         // hah
            D(0x062E, 0xFEA5);         // khah
            R(0x062F, 0xFEA9, 0xFEAA); // dal
            R(0x0630, 0xFEAB, 0xFEAC); // thal
            R(0x0631, 0xFEAD, 0xFEAE); // reh
            R(0x0632, 0xFEAF, 0xFEB0); // zain
            D(0x0633, 0xFEB1);         // seen
            D(0x0634, 0xFEB5);         // sheen
            D(0x0635, 0xFEB9);         // sad
            D(0x0636, 0xFEBD);         // dad
            D(0x0637, 0xFEC1);         // tah
            D(0x0638, 0xFEC5);         // zah
            D(0x0639, 0xFEC9);         // ain
            D(0x063A, 0xFECD);         // ghain
            D(0x0641, 0xFED1);         // feh
            D(0x0642, 0xFED5);         // qaf
            D(0x0643, 0xFED9);         // kaf
            D(0x0644, 0xFEDD);         // lam
            D(0x0645, 0xFEE1);         // meem
            D(0x0646, 0xFEE5);         // noon
            D(0x0647, 0xFEE9);         // heh
            R(0x0648, 0xFEED, 0xFEEE); // waw
            R(0x0649, 0xFEEF, 0xFEF0); // alef maksura
            D(0x064A, 0xFEF1);         // yeh
            return t;
        }

        private const char Lam = 'ل';
        private const char Tatweel = 'ـ';

        public static bool IsArabicLetter(char c) => Table.ContainsKey(c);

        /// <summary>Harakat and other marks that sit on a letter and do not break joining.</summary>
        public static bool IsTransparent(char c) => (c >= 'ً' && c <= 'ٟ') || c == 'ٰ';

        public static bool ContainsArabic(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            foreach (char c in s)
                if ((c >= '؀' && c <= 'ۿ') || (c >= 'ﹰ' && c <= '﻿')) return true;
            return false;
        }

        private static char LamAlef(char alef, bool final)
        {
            switch (alef)
            {
                case 'آ': return final ? 'ﻶ' : 'ﻵ';
                case 'أ': return final ? 'ﻸ' : 'ﻷ';
                case 'إ': return final ? 'ﻺ' : 'ﻹ';
                case 'ا': return final ? 'ﻼ' : 'ﻻ';
                default: return '\0';
            }
        }

        /// <summary>Can this character connect to the letter that comes after it?</summary>
        private static bool JoinsForward(char c)
        {
            if (c == Tatweel) return true;
            return Table.TryGetValue(c, out var f) && f.Type == Joining.Dual;
        }

        /// <summary>Can this character connect to the letter before it?</summary>
        private static bool JoinsBackward(char c)
        {
            if (c == Tatweel) return true;
            return Table.TryGetValue(c, out var f) && f.Type != Joining.None;
        }

        private static int PrevBase(string s, int i)
        {
            for (int j = i - 1; j >= 0; j--) if (!IsTransparent(s[j])) return j;
            return -1;
        }

        private static int NextBase(string s, int i)
        {
            for (int j = i + 1; j < s.Length; j++) if (!IsTransparent(s[j])) return j;
            return -1;
        }

        /// <summary>Returns the text with Arabic letters replaced by their joined shapes.</summary>
        public static string Shape(string input)
        {
            if (!ContainsArabic(input)) return input;
            var sb = new StringBuilder(input.Length);

            for (int i = 0; i < input.Length; i++)
            {
                char c = input[i];
                // uGUI Text cannot position vowel marks over letters, so they are dropped.
                if (IsTransparent(c)) continue;
                if (!Table.TryGetValue(c, out var forms))
                {
                    sb.Append(c);
                    continue;
                }

                int prev = PrevBase(input, i);
                bool joinPrev = prev >= 0 && JoinsForward(input[prev]);

                // Lam followed by an alef becomes one ligature glyph.
                if (c == Lam)
                {
                    int next = NextBase(input, i);
                    if (next >= 0)
                    {
                        char lig = LamAlef(input[next], joinPrev);
                        if (lig != '\0')
                        {
                            sb.Append(lig);
                            i = next;
                            continue;
                        }
                    }
                }

                int n = NextBase(input, i);
                bool joinNext = forms.Type == Joining.Dual && n >= 0 && JoinsBackward(input[n]);

                char shaped;
                if (joinPrev && joinNext && forms.Medial != '\0') shaped = forms.Medial;
                else if (joinPrev && forms.Final != '\0') shaped = forms.Final;
                else if (joinNext && forms.Initial != '\0') shaped = forms.Initial;
                else shaped = forms.Isolated;
                sb.Append(shaped);
            }
            return sb.ToString();
        }
    }
}
