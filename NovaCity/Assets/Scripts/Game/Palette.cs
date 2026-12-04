using UnityEngine;

namespace Vetanova.Game
{
    /// <summary>Colours from the Figma file (UI kit and the 3D world palette).</summary>
    public static class Palette
    {
        static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;

        // UI
        public static readonly Color Background = Hex("#EEF4FF");
        public static readonly Color Card = Hex("#FFFFFF");
        public static readonly Color Ink = Hex("#1F2340");
        public static readonly Color InkSoft = Hex("#5E6386");
        public static readonly Color Primary = Hex("#5B4BFF");
        public static readonly Color PrimaryDark = Hex("#3F31D6");
        public static readonly Color PrimarySoft = Hex("#ECEAFF");
        public static readonly Color Green = Hex("#12A36B");
        public static readonly Color GreenSoft = Hex("#E3F6E9");
        public static readonly Color Red = Hex("#F2624E");
        public static readonly Color RedSoft = Hex("#FFE8E5");
        public static readonly Color Yellow = Hex("#FFC83D");
        public static readonly Color YellowDark = Hex("#E0A800");
        public static readonly Color YellowSoft = Hex("#FFF4D6");
        public static readonly Color Purple = Hex("#7A5CFF");
        public static readonly Color PurpleSoft = Hex("#EFEAFF");
        public static readonly Color Coin = Hex("#FFD84D");
        public static readonly Color CoinRim = Hex("#E0A800");
        public static readonly Color Shade = new Color(0.12f, 0.14f, 0.25f, 0.45f);

        // World (Figma "World palette")
        public static readonly Color Grass = Hex("#7CCB6E");
        public static readonly Color Road = Hex("#5E6678");
        public static readonly Color Sand = Hex("#F3EBDD");
        public static readonly Color Lemon = Hex("#FFD84D");
        public static readonly Color Pink = Hex("#F7B6C8");
        public static readonly Color Sky = Hex("#8ED8F8");
        public static readonly Color Lime = Hex("#B8E986");
        public static readonly Color Roof = Hex("#C55F4C");
        public static readonly Color Water = Hex("#5BC0EB");
        public static readonly Color Wood = Hex("#B07A4F");
        public static readonly Color Dirt = Hex("#9A6A43");
        public static readonly Color Leaf = Hex("#3FA34D");
        public static readonly Color LeafDark = Hex("#2E8A3E");
        public static readonly Color Tower = Hex("#8C8FE8");
        public static readonly Color TowerLight = Hex("#B9A7FF");
        public static readonly Color White = Hex("#FFFDF7");
        public static readonly Color Gold = Hex("#F5C33B");
    }
}
