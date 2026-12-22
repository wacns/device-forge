using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.SetPieces;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// The clone card: a rival's copy of one of your phones went on sale. Both boards are drawn, with the price and the
    /// five axis scores in two columns between them, and three answers: a successor, a price change, or nothing.
    /// The copy aims for the same scores with its own layout, so the text never says it copied the board.
    /// Open(shell, id of the copy) returns the card, or null when there is nothing to show.
    /// </summary>
    public static class CloneCard
    {
        private const float CardWidth = 860;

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
            string rival = g.OwnerName(copy.Owner);
            bool narrow = Layout.Safe.width < 720;

            // ---- the answers. A phone that already follows this one is opened, never doubled
            Product next = null;
            foreach (var p in g.S.Products)
                if (p.Owner < 0 && p.Design != null && (p.Stage == (int)ProductStage.Prototyping || p.Stage == (int)ProductStage.Ready)
                    && (p.Design.PredecessorId == mine.Design.Id || p.Design.PredecessorId == mine.Id)) next = p;
            var draft = SuccessorFlow.Draft(g, mine);
            int mineId = mine.Id, nextId = next != null ? next.Id : -1;
            var leave = new SheetAction("Leave it", close, Kit.BtnKind.Ghost);
            var price = new SheetAction(narrow ? "Change price" : "Change my price", () => { close(); OpenProduct(shell, mineId); });
            var successor = new SheetAction(next != null ? "See the " + next.Name : draft != null ? "Finish " + draft.Name : "Start a successor", () =>
            {
                close();
                if (nextId >= 0) OpenProduct(shell, nextId); else SuccessorFlow.Start(mineId);
            }, Kit.BtnKind.Primary);

            card = shell.OpenSheet(narrow ? mine.Name + " was copied" : rival + " copied your " + mine.Name, Body(g, mine, copy, rival), CardWidth, true, leave, price, successor);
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

        private static VisualElement Body(Game g, Product mine, Product copy, string rival)
        {
            var col = Kit.Col(0);
            col.name = "clone-card";
            var myColor = Theme.OwnerColor(mine.Owner, g.S.CompanyColor);
            var theirColor = Theme.OwnerColor(copy.Owner, g.S.CompanyColor);

            var intro = Kit.Text(Intro(mine, copy), Theme.Fs);
            intro.style.marginBottom = Theme.T.Gap;
            col.Add(intro);

            // phones: board | scores | board, so everything fits one screen. The boards take what the header and text leave
            float side = Layout.Compact ? Mathf.Clamp(Layout.Safe.width * 0.21f, 118, 170) : Layout.Wide ? 236 : 210;
            float tall = Layout.Compact ? Mathf.Clamp(Layout.Safe.height - 206, 140, 230) : 290;
            var row = Kit.Row(16, Align.Stretch);
            row.Add(BoardColumn(g, mine, "Yours", myColor, side, tall));
            var table = Table(mine, copy, myColor, theirColor);
            table.style.flexGrow = 1; table.style.flexShrink = 1; table.style.flexBasis = 0; table.style.minWidth = 0;
            row.Add(table);
            row.Add(BoardColumn(g, copy, rival, theirColor, side, tall));
            col.Add(row);
            return col;
        }

        /// <summary>The price gap and who leads where, from the same whole numbers the table shows.</summary>
        private static string Intro(Product mine, Product copy)
        {
            double diff = mine.Price > 0 ? (mine.Price - copy.Price) / mine.Price * 100 : 0;
            string s = "The " + copy.Name + " chases your buyers at " + (Math.Abs(diff) < 0.5 ? "your price" : Math.Abs(diff).ToString("0") + "% " + (diff > 0 ? "less" : "more")) + ". ";
            var ahead = new List<string>();
            int lead = 0;
            for (int k = 0; k < 5; k++)
            {
                int a = (int)Math.Round(mine.Axis[k]), b = (int)Math.Round(copy.Axis[k]);
                if (b > a) ahead.Add(Defs.AxisNames[k] + ", " + b + " to " + a);
                else if (a > b) lead++;
            }
            string[] n = { "none", "one", "two", "three", "four", "five" };
            int level = 5 - lead - ahead.Count;
            if (ahead.Count == 0) return s + (lead == 5 ? "You lead on all five scores." : lead == 0 ? "All five scores are level." : "You lead on " + n[lead] + " scores, the rest are level.");
            if (ahead.Count == 5) return s + "It beats you on all five scores.";
            s += ahead.Count == 1 ? "It beats you on " + ahead[0] + "." : ahead.Count == 2 ? "It beats you on " + ahead[0] + ", and " + ahead[1] + "." : "It beats you on " + n[ahead.Count] + " of the five scores.";
            if (lead == 0) return s;
            return s + " You lead on " + (level == 0 ? "the other " + n[lead] : n[lead]) + ".";
        }

        private static VisualElement BoardColumn(Game g, Product p, string who, Color color, float width, float height)
        {
            var c = new VisualElement();
            c.style.width = width; c.style.flexShrink = 0;
            var cap = Kit.Caps(who, color);
            cap.style.unityTextAlign = TextAnchor.MiddleCenter;
            c.Add(cap);
            var board = new PowerOnBoard { Glow = color, Battery = Theme.Blue, Progress = 1 };
            board.name = p.Owner < 0 ? "clone-board-mine" : "clone-board-copy";
            try { board.Result = g.Evaluate(p.Design); } catch (Exception e) { Debug.LogWarning("Clone card board: " + e.Message); }
            board.style.height = height;
            board.style.marginTop = 4;
            c.Add(board);
            var b = board.Result;
            if (b != null)
            {
                var note = Kit.Text("Battery " + b.BatteryCells + " cells" + (Layout.Compact ? "\n" : ", ") + b.DeadCells + " unused", Theme.FsTiny, Theme.Blue);
                note.style.unityTextAlign = TextAnchor.UpperCenter;
                note.style.marginTop = 4;
                c.Add(note);
                string size = p.Design.W.ToString("0") + " × " + p.Design.H.ToString("0") + " × " + p.Design.T.ToString("0.#") + " mm";
                string line = "The " + p.Name + "'s board, " + size + ": " + b.BatteryCells + " battery cells (blue), " + b.DeadCells + " unused.";
                Kit.Tip(c, () => line);
            }
            return c;
        }

        private static VisualElement Table(Product mine, Product copy, Color myColor, Color theirColor)
        {
            var t = new VisualElement();
            t.name = "clone-scores";
            t.style.justifyContent = Justify.Center;
            t.Add(Line(Head(mine.Name, myColor), Kit.Caps(""), Head(copy.Name, theirColor)));
            var priceRow = Line(Number(Dollars(mine.Price), Theme.Text, true), Kit.Caps("Price", Theme.TextDim), Number(Dollars(copy.Price), Theme.Text, true));
            // touch: the rows are too low to hit one by one, so the whole table carries one tip
            const string about = "Today's prices, and each phone's points at launch.";
            if (!Layout.Touch) Kit.Tip(priceRow, () => about);
            string all = about;
            t.Add(priceRow);
            for (int k = 0; k < 5; k++)
            {
                int a = (int)Math.Round(mine.Axis[k]), b = (int)Math.Round(copy.Axis[k]);
                var r = Line(Number(a.ToString(), a >= b ? Theme.Text : Theme.TextDim, a > b), Kit.Caps(Defs.AxisNames[k], Theme.Axis[k]), Number(b.ToString(), b >= a ? Theme.Text : Theme.TextDim, b > a));
                string tip = Defs.AxisNames[k] + ": " + mine.Name + " " + a + ", " + copy.Name + " " + b + (a == b ? ". Level." : ". " + (a > b ? "Yours is ahead." : "The copy is ahead."));
                all += "\n" + tip;
                if (!Layout.Touch) Kit.Tip(r, () => tip);
                t.Add(r);
            }
            if (Layout.Touch) Kit.Tip(t, () => all);
            return t;
        }

        /// <summary>One table row: your value, what it is, their value. The outer cells share the width, so both columns line up.</summary>
        private static VisualElement Line(Label left, Label mid, Label right)
        {
            var r = new VisualElement();
            r.style.flexDirection = FlexDirection.Row;
            r.style.alignItems = Align.Center;
            r.style.minHeight = Layout.Compact ? 28 : 36;
            r.style.borderBottomWidth = 1; r.style.borderBottomColor = Theme.Hairline;
            foreach (var l in new[] { left, right })
            {
                l.style.flexGrow = 1; l.style.flexShrink = 1; l.style.flexBasis = 0; l.style.minWidth = 0;
                l.style.unityTextAlign = TextAnchor.MiddleCenter;
            }
            r.Add(left);
            mid.style.width = Layout.Compact ? 84 : 104; mid.style.flexShrink = 0;
            mid.style.unityTextAlign = TextAnchor.MiddleCenter;
            r.Add(mid);
            r.Add(right);
            return r;
        }

        private static Label Head(string name, Color c)
        {
            var l = Kit.Display(name, Theme.Fs, c, true);
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.overflow = Overflow.Hidden;
            l.style.textOverflow = TextOverflow.Ellipsis;
            l.AddToClassList("df-ellipsis");
            return l;
        }

        private static Label Number(string text, Color c, bool bold) { return Kit.Display(text, Theme.Fs, c, bold); }

        /// <summary>Whole dollars, with the cents of a shelf price ($133.99) rounded as everywhere else in the game.</summary>
        private static string Dollars(double v) { return Game.Money(v); }
    }
}
