using UnityEngine;
using Vetanova.Economy;
using Vetanova.Game.UI;

namespace Vetanova.Game.Screens
{
    /// <summary>
    /// Figma "09 Day results": profit with a clear breakdown, happy and missed
    /// customers, a scripted "Why?" explanation and new badges.
    /// </summary>
    public sealed class ResultsScreen : GameScreen
    {
        protected override void OnBuild()
        {
            var r = Game.LastResult;
            if (r == null) { Game.ShowPlan(); return; }

            var bg = UiKit.Card(Root, Palette.Background, 0, "Background");
            UiKit.Fill((RectTransform)bg.transform);
            var scrollHost = UiKit.Fill(UiKit.Rect("ScrollHost", Root), 0, 0, 0, 150);
            var content = UiKit.ScrollArea(scrollHost, out _);

            float y = 28;
            var title = UiKit.Label(content, F("results.title", r.Day), 30, Palette.Ink, true, TextAlign.Center, false);
            UiKit.Row((RectTransform)title.transform, y, 42);
            y += 44;
            var sub = UiKit.Label(content, T(r.OperatingProfit > 0 ? "results.great" : "results.tryagain"), 16, Palette.InkSoft, false, TextAlign.Center);
            UiKit.Row((RectTransform)sub.transform, y, 26);
            y += 40;

            // Profit card
            int rows = 3 + (r.MarketingCost > 0 ? 1 : 0);
            float cardH = 72 + rows * 32 + (r.SetupCost > 0 ? 44 : 0);
            var card = UiKit.Card(content, Color.white, 24, "Profit");
            var crt = UiKit.Row((RectTransform)card.transform, y, cardH);
            var ptitle = UiKit.Label(crt, T("results.profit"), 20, Palette.Ink, true, TextAlign.Leading, false);
            UiKit.Row((RectTransform)ptitle.transform, 16, 36, 16, 150);
            var big = UiKit.CoinAmount(crt, Format.Signed(r.OperatingProfit), 34, r.OperatingProfit >= 0 ? Palette.Green : Palette.Red, 34, out var bigRoot);
            UiKit.PlaceTrailing(bigRoot, 16, 12, 150, 44);
            Divider(crt, 62);
            float ry = 70;
            string sales = r.StartPrice == r.EndPrice ? F("results.sales", r.CupsSold, r.EndPrice) : F("results.salesmixed", r.CupsSold);
            MoneyRow(crt, ry, sales, Format.Signed(r.Sales), Palette.Ink, 15); ry += 32;
            MoneyRow(crt, ry, T("results.stock"), Format.Negative(r.StockCost), Palette.Red, 15); ry += 32;
            MoneyRow(crt, ry, T("results.rent"), Format.Negative(r.Rent), Palette.Red, 15); ry += 32;
            if (r.MarketingCost > 0) { MoneyRow(crt, ry, T("results.posters"), Format.Negative(r.MarketingCost), Palette.Red, 15); ry += 32; }
            if (r.SetupCost > 0)
            {
                Divider(crt, ry + 4);
                MoneyRow(crt, ry + 10, T("results.setup"), Format.Negative(r.SetupCost), Palette.InkSoft, 14);
            }
            y += cardH + 14;

            // Happy and missed
            var pair = UiKit.Row(UiKit.Rect("Customers", content), y, 78);
            SmallStat(pair, 0, Palette.GreenSoft, Palette.Green, F("hud.happy", r.HappyPercent), T("results.happy"));
            SmallStat(pair, 1, Palette.RedSoft, Palette.Red, Format.Number(r.MissedCustomers), T("results.missed"));
            y += 92;

            // Why?
            string why = ReviewText(r, 0);
            string more = r.Review.Count > 1 ? ReviewText(r, 1) : null;
            float whyH = 58 + Lines(why) * 20 + (more != null ? 12 + Lines(more) * 20 : 0);
            var whyCard = UiKit.Card(content, Palette.PurpleSoft, 24, "Why");
            var wrt = UiKit.Row((RectTransform)whyCard.transform, y, whyH);
            var owl = UiKit.Icon(wrt, UiKit.Circle, Palette.Wood);
            UiKit.Place((RectTransform)owl.transform, 16, 16, 26, 26);
            var wtitle = UiKit.Label(wrt, T("results.why"), 19, Palette.Primary, true, TextAlign.Leading, false);
            UiKit.Row((RectTransform)wtitle.transform, 14, 30, 52, 16);
            var wtext = UiKit.Label(wrt, why, 15, Palette.Ink, true, TextAlign.Leading, true, false);
            UiKit.Row((RectTransform)wtext.transform, 48, Lines(why) * 20 + 4, 16, 16);
            if (more != null)
            {
                var mtext = UiKit.Label(wrt, more, 14, Palette.InkSoft, false, TextAlign.Leading, true, false);
                UiKit.Row((RectTransform)mtext.transform, 48 + Lines(why) * 20 + 12, Lines(more) * 20 + 4, 16, 16);
            }
            y += whyH + 14;

            foreach (var badge in r.NewBadges)
            {
                var b = UiKit.Card(content, Palette.YellowSoft, 20, "Badge");
                var brt = UiKit.Row((RectTransform)b.transform, y, 44);
                var medal = UiKit.Icon(brt, UiKit.CoinSprite, Color.white);
                UiKit.Place((RectTransform)medal.transform, 14, 11, 22, 22);
                var bl = UiKit.Label(brt, F("results.badge", T(badge)), 15, Palette.Ink, true, TextAlign.Leading, false);
                UiKit.Fill((RectTransform)bl.transform, 44, 0, 12, 0);
                y += 52;
            }

            var coins = UiKit.Label(content, F("results.coins", Game.State.Coins), 15, Palette.InkSoft, true, TextAlign.Center, false);
            UiKit.Row((RectTransform)coins.transform, y + 4, 22);
            y += 36;
            UiKit.SetHeight(content, y);

            // Buttons
            var next = UiKit.Button(Root, T("results.next"), Palette.Primary, Color.white, () => Game.ShowPlan(), 20);
            UiKit.RowFromBottom((RectTransform)next.transform, 84, 56);
            var bank = UiKit.Button(Root, T("results.bank"), Palette.Green, Color.white, () => UiKit.Toast(Root, T("toast.soon")), 18);
            UiKit.RowFromBottom((RectTransform)bank.transform, 18, 54);
        }

        private static void SmallStat(RectTransform parent, int index, Color background, Color dot, string value, string caption)
        {
            var card = UiKit.Card(parent, background, 22, "Stat");
            var rt = (RectTransform)card.transform;
            UiKit.Column(rt, index, 2, 12, 0, 78);
            var icon = UiKit.Icon(card.transform, UiKit.Circle, dot);
            UiKit.Place((RectTransform)icon.transform, 14, 26, 26, 26);
            var v = UiKit.Label(card.transform, value, 24, Palette.Ink, true, TextAlign.Leading, false);
            UiKit.Row((RectTransform)v.transform, 10, 32, 50, 8);
            var c = UiKit.Label(card.transform, caption, 13, Palette.InkSoft, false, TextAlign.Leading, false);
            UiKit.Row((RectTransform)c.transform, 44, 22, 50, 6);
        }

        private static string ReviewText(DayResult r, int index)
        {
            if (index >= r.Review.Count) return "";
            var m = r.Review[index];
            var args = new object[m.Args.Count];
            for (int i = 0; i < args.Length; i++) args[i] = Localization.Get(m.Args[i]); // names (e.g. competitor.cheap) are keys too
            return Localization.Format(m.Key, args);
        }

        /// <summary>Rough line count for card heights (about 38 characters per line at this size).</summary>
        private static int Lines(string text) => Mathf.Max(1, Mathf.CeilToInt((text ?? "").Length / 36f));
    }
}
