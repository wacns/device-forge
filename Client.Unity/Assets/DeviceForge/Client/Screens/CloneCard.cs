using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// The clone card: a rival's copy of one of your phones went on sale. The two phones stand side by side with their
    /// prices, the five things buyers look at compared between them, and three answers: a successor, a price change, or
    /// nothing. The copy aims for the same scores with its own layout, so the text never says it copied the board.
    /// Open(shell, id of the copy) returns the card, or null when there is nothing to show.
    /// </summary>
    public static class CloneCard
    {
        private static float CardWidth { get { return SellUi.CardW(860); } }

        [AppInit]
        private static void Init(Shell shell)
        {
            Flows.OpenClone = (sh, id) => Open(sh, id);
        }

        public static VisualElement Open(Shell shell, int cloneProductId)
        {
            var g = Session.G;
            var copy = g != null ? g.ProductById(cloneProductId) : null;
            var mine = copy != null && copy.CloneOf > 0 ? g.ProductById(copy.CloneOf) : null;
            if (shell == null || mine == null || mine.Design == null || copy.Design == null) return null;

            VisualElement card = null;
            Action close = () => shell.CloseModal(card);
            bool narrow = Layout.Safe.width < 720;

            // ---- the answers. A phone that already follows this one is opened, never doubled
            Product next = null;
            foreach (var p in g.S.Products)
                if (p.Owner < 0 && p.Design != null && (p.Stage == (int)ProductStage.Prototyping || p.Stage == (int)ProductStage.Ready)
                    && (p.Design.PredecessorId == mine.Design.Id || p.Design.PredecessorId == mine.Id)) next = p;
            var draft = SuccessorFlow.Draft(g, mine);
            int mineId = mine.Id, nextId = next != null ? next.Id : -1;
            var leave = new SheetAction("Leave it", close, Kit.BtnKind.Ghost);
            var price = new SheetAction("My price", () => { close(); OpenProduct(shell, mineId); });
            var successor = new SheetAction(next != null ? "See " + next.Name : draft != null ? "Finish " + draft.Name : "Beat them", () =>
            {
                close();
                if (nextId >= 0) OpenProduct(shell, nextId); else SuccessorFlow.Start(mineId);
            }, Kit.BtnKind.Primary);

            using (Theme.Use(World.Market))
                {
                var body = new VisualElement();
                Action fill = () => { body.Clear(); body.Add(Body(shell, g, mine, copy)); };
                fill();
                card = shell.OpenSheet("Copied!", body, CardWidth, true, leave, price, successor);
                shell.OnResize(card, fill);
            }
            var x = card.Q("sheet-close");
            if (narrow && x != null) x.style.display = DisplayStyle.None;   // "Leave it" does the same: the title gets the room
            leave.Button.name = "clone-leave";
            price.Button.name = "clone-price";
            successor.Button.name = "clone-successor";
            price.Button.SetEnabled(g.OnSale(mine));
            return card;
        }

        private static void OpenProduct(Shell shell, int id)
        {
            Session.SelectedProductId = id;
            if (Flows.OpenProduct != null) Flows.OpenProduct(shell, id); else shell.Show(ScreenId.Products);
        }

        private static VisualElement Body(Shell shell, Game g, Product mine, Product copy)
        {
            var t = Theme.T;
            var row = SellUi.Flex(true, Align.Stretch);
            row.name = "clone-card";
            float side = Layout.Compact ? Mathf.Clamp(Layout.Safe.width * 0.24f, 140, 190) : 250;
            float tall = Layout.Compact ? Mathf.Clamp(Layout.Safe.height - t.SheetHeader - 2 * t.Pad, 190, 300) : 360;
            row.Add(Side(g, mine, side, tall));
            var mid = Kit.Well(t.Gap);
            mid.name = "clone-scores";
            mid.style.flexGrow = 1; mid.style.flexShrink = 1; mid.style.flexBasis = 0; mid.style.minWidth = 0;
            mid.style.marginLeft = mid.style.marginRight = t.Gap;
            mid.style.justifyContent = Justify.SpaceAround;
            for (int k = 0; k < 5; k++) mid.Add(Line(g, mine, copy, k));
            mid.Add(SellUi.Flex());
            var foot = mid[mid.childCount - 1];
            foot.style.justifyContent = Justify.Center;
            foot.Add(Kit.Why(() => SellUi.OpenWhy(shell, "The two phones", "icons/act_copy", Compare(mine, copy), Inside(g, mine), Inside(g, copy))));
            var specs = SellUi.RoundButton("icons/act_compare", () => OpenSpecs(shell, g, mine, copy), "Line by line");
            specs.name = "clone-specs";
            foot.Add(specs);
            row.Add(mid);
            row.Add(Side(g, copy, side, tall));
            return row;
        }

        /// <summary>The two phones line by line: what the copy got from yours, and where a step would put you ahead again.</summary>
        private static void OpenSpecs(Shell shell, Game g, Product mine, Product copy)
        {
            using (Theme.Use(World.Market))
            {
                float w = SellUi.CardW(940);
                shell.OpenSheet("Side by side", PhoneCompare.Grid(shell, g, PhoneSide.Of(g, mine), PhoneSide.Of(g, copy), SellUi.BodyWidth(shell, w), "clone-spec"), w, true);
            }
        }

        /// <summary>A phone on its maker's colour, with the boss or the player's star, its name and its price.</summary>
        private static VisualElement Side(Game g, Product p, float w, float h)
        {
            var t = Theme.T;
            bool mine = p.Owner < 0;
            var col = SellUi.OwnerColor(p.Owner, g.S.CompanyColor);
            var tile = new VisualElement();
            tile.name = mine ? "clone-mine" : "clone-copy";
            tile.style.width = w; tile.style.height = h; tile.style.flexShrink = 0;
            tile.style.alignItems = Align.Center;
            tile.style.justifyContent = Justify.SpaceBetween;
            tile.style.paddingTop = tile.style.paddingBottom = 8;
            Kit.Radius(tile, t.Radius);
            Kit.PaintGradient(tile, Color.Lerp(col, Theme.Well, 0.2f), Color.Lerp(col, Theme.Well, 0.65f));
            tile.style.backgroundColor = Theme.Well;
            var name = Kit.Display(p.Name, Theme.FsBig, Theme.Text, true);
            name.style.whiteSpace = WhiteSpace.NoWrap;
            tile.Add(name);
            tile.Add(SellUi.Phone(p.Design, h - 112));   // the real two bodies: they are meant to look alike
            var price = new Kit.StatPill("icons/stat_price", Game.Money(p.Price), null, true, -1, Theme.FsBig);
            tile.Add(price);
            var who = mine ? (VisualElement)Kit.Pic("icons/star", 40) : Kit.Portrait(SellUi.Boss(p.Owner), 64, col, SellUi.Emblem(p.Owner));
            who.style.position = Position.Absolute;
            who.style.bottom = 44;
            if (mine) who.style.left = 8; else who.style.right = 8;
            tile.Add(who);
            return tile;
        }

        /// <summary>One of the five things: two bars that start in the middle, the picture between them, a tick on the better side.</summary>
        private static VisualElement Line(Game g, Product mine, Product copy, int k)
        {
            int a = (int)Math.Round(mine.Axis[k]), b = (int)Math.Round(copy.Axis[k]);
            float top = Mathf.Max(1, Mathf.Max(a, b));
            var r = SellUi.Flex();
            r.style.minHeight = Layout.Compact ? 34 : 48;
            VisualElement Half(int v, Color c, bool left, bool better)
            {
                var h = SellUi.Flex();
                h.style.flexGrow = 1; h.style.flexBasis = 0;
                h.style.flexDirection = left ? FlexDirection.RowReverse : FlexDirection.Row;
                var track = new VisualElement();
                track.style.flexGrow = 1; track.style.flexBasis = 0; track.style.height = 14;
                track.style.flexDirection = left ? FlexDirection.RowReverse : FlexDirection.Row;
                var bar = new VisualElement();
                bar.style.height = 14; bar.style.width = Length.Percent(100 * v / top);
                bar.style.backgroundColor = c;
                bar.style.opacity = better || a == b ? 1f : 0.55f;
                Kit.Radius(bar, 5);
                track.Add(bar);
                h.Add(track);
                var n = Kit.Display(v.ToString(), Theme.FsSmall, Theme.Text, better);
                n.style.width = 30; n.style.flexShrink = 0;
                n.style.unityTextAlign = left ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
                h.Add(n);
                return h;
            }
            r.Add(Half(a, SellUi.OwnerColor(mine.Owner, g.S.CompanyColor), true, a > b));
            var pic = Kit.Pic(ArtKeys.Axis(k), Theme.T.StatPic + 6);
            pic.style.marginLeft = pic.style.marginRight = 6;
            r.Add(pic);
            r.Add(Half(b, SellUi.OwnerColor(copy.Owner, g.S.CompanyColor), false, b > a));
            string word = ReviewFacts.AxisWords[k];
            Kit.Tip(r, () => char.ToUpperInvariant(word[0]) + word.Substring(1) + ": yours " + a + ", the copy " + b + (a == b ? ". Level." : a > b ? ". You are ahead." : ". The copy is ahead."));
            return r;
        }

        /// <summary>The price gap and who leads where, from the same whole numbers the bars show.</summary>
        private static string Compare(Product mine, Product copy)
        {
            double diff = mine.Price > 0 ? (mine.Price - copy.Price) / mine.Price * 100 : 0;
            string s = "The " + copy.Name + " chases your buyers at " + (Math.Abs(diff) < 0.5 ? "your price" : Math.Abs(diff).ToString("0") + "% " + (diff > 0 ? "less" : "more")) + ".";
            var ahead = new List<string>(); var lead = new List<string>();
            for (int k = 0; k < 5; k++)
            {
                int a = (int)Math.Round(mine.Axis[k]), b = (int)Math.Round(copy.Axis[k]);
                if (b > a) ahead.Add(ReviewFacts.AxisWords[k]); else if (a > b) lead.Add(ReviewFacts.AxisWords[k]);
            }
            if (lead.Count > 0) s += " You lead in " + string.Join(", ", lead) + ".";
            if (ahead.Count > 0) s += " It leads in " + string.Join(", ", ahead) + ".";
            return s;
        }

        private static string Inside(Game g, Product p)
        {
            try
            {
                var b = g.Evaluate(p.Design);
                return p.Name + ": " + p.Design.W.ToString("0") + " × " + p.Design.H.ToString("0") + " × " + p.Design.T.ToString("0.#") + " mm, " + b.BatteryCells + " battery cells, " + b.DeadCells + " unused.";
            }
            catch (Exception e) { Debug.LogWarning("Clone card: " + e.Message); return ""; }
        }
    }
}
