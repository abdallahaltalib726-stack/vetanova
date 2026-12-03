using System.Collections.Generic;
using System.Text;

namespace Vetanova.Text
{
    /// <summary>
    /// A small subset of the Unicode bidirectional algorithm, enough for UI strings:
    /// Arabic words read right to left, while numbers and Latin words inside them
    /// stay left to right ("لديك 120 عملة" keeps "120" readable).
    /// Works on one line at a time. Input is logical order, output is the order
    /// the characters are drawn from left to right.
    /// </summary>
    public static class Bidi
    {
        private enum Dir { L, R, N }

        private static bool IsRtl(char c) =>
            (c >= '֐' && c <= 'ࣿ') || (c >= 'יִ' && c <= '﷿') || (c >= 'ﹰ' && c <= '﻿');

        private static bool IsLtrStrong(char c) => char.IsLetter(c) && !IsRtl(c);

        // Characters that belong to a number when they touch a digit: 92%, +54, 3.5, 1,000, 15:00, -2
        private static bool IsNumberPart(char c) => c == '%' || c == '+' || c == '-' || c == '.' || c == ',' || c == ':' || c == '/' || c == '−';

        private static char Mirror(char c)
        {
            switch (c)
            {
                case '(': return ')';
                case ')': return '(';
                case '[': return ']';
                case ']': return '[';
                case '{': return '}';
                case '}': return '{';
                case '<': return '>';
                case '>': return '<';
                case '«': return '»';
                case '»': return '«';
                default: return c;
            }
        }

        /// <summary>Reorders one line of right-to-left text into visual order.</summary>
        public static string ToVisual(string line, bool rtlParagraph = true)
        {
            if (string.IsNullOrEmpty(line)) return line;
            int n = line.Length;
            var dir = new Dir[n];

            for (int i = 0; i < n; i++)
            {
                char c = line[i];
                if (char.IsDigit(c) || IsLtrStrong(c)) dir[i] = Dir.L;
                else if (IsRtl(c)) dir[i] = Dir.R;
                else dir[i] = Dir.N;
            }

            // Separators and signs that touch digits travel with the number.
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < n; i++)
                {
                    if (dir[i] != Dir.N || !IsNumberPart(line[i])) continue;
                    bool digitBefore = i > 0 && char.IsDigit(line[i - 1]);
                    bool digitAfter = i + 1 < n && char.IsDigit(line[i + 1]);
                    if (digitBefore || digitAfter) dir[i] = Dir.L;
                }

            // Neutrals take the direction of their neighbours when both sides agree,
            // otherwise the paragraph direction.
            Dir paragraph = rtlParagraph ? Dir.R : Dir.L;
            for (int i = 0; i < n; i++)
            {
                if (dir[i] != Dir.N) continue;
                int j = i;
                while (j < n && dir[j] == Dir.N) j++;
                Dir before = i > 0 ? dir[i - 1] : paragraph;
                Dir after = j < n ? dir[j] : paragraph;
                Dir resolved = before == after ? before : paragraph;
                for (int k = i; k < j; k++) dir[k] = resolved;
                i = j - 1;
            }

            // Split into runs of one direction.
            var runs = new List<(int start, int end, Dir d)>();
            int s = 0;
            for (int i = 1; i <= n; i++)
            {
                if (i == n || dir[i] != dir[s])
                {
                    runs.Add((s, i, dir[s]));
                    s = i;
                }
            }

            var sb = new StringBuilder(n);
            if (paragraph == Dir.R)
            {
                for (int r = runs.Count - 1; r >= 0; r--) AppendRun(sb, line, runs[r]);
            }
            else
            {
                foreach (var run in runs) AppendRun(sb, line, run);
            }
            return sb.ToString();
        }

        private static void AppendRun(StringBuilder sb, string line, (int start, int end, Dir d) run)
        {
            if (run.d == Dir.L)
            {
                sb.Append(line, run.start, run.end - run.start);
            }
            else
            {
                for (int i = run.end - 1; i >= run.start; i--) sb.Append(Mirror(line[i]));
            }
        }

        /// <summary>Shapes and reorders a single-line string (labels, buttons).</summary>
        public static string ShapeLine(string text) => ToVisual(ArabicShaper.Shape(text));
    }
}
