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
    /// The dilemma modal (GAME_DESIGN §10.3, §13.2): 720 px wide, a 200 px Painter2D vignette header
    /// drawn for the dilemma type, the situation, one card per option with its cost and odds, and a
    /// fuse for the deadline. Opens on EventKind.DilemmaNew and through Flows.OpenDilemma.
    /// </summary>
    public static class DilemmaModal
    {
        [AppInit]
        private static void Init(Shell shell)
        {
            Flows.OpenDilemma = Open;
            Flows.Handlers[EventKind.DilemmaNew] = (sh, e) => Open(sh, e.Id);
        }

        public static string TitleOf(Dilemma d)
        {
            switch ((DilemmaType)d.Type)
            {
                case DilemmaType.DefectStory: return "Defect story";
                case DilemmaType.CrunchRequest: return "Crunch request";
                case DilemmaType.ExamPromo: return "Exam season";
            }
            return "Decision";
        }

        private static string Kicker(Dilemma d)
        {
            switch ((DilemmaType)d.Type)
            {
                case DilemmaType.DefectStory: return "In the press";
                case DilemmaType.CrunchRequest: return "From the lab";
                case DilemmaType.ExamPromo: return "From the retailers";
            }
            return "Decision";
        }

        private static Dilemma Find(Game g, int id)
        {
            if (g == null) return null;
            foreach (var d in g.S.Dilemmas) if (d.Id == id) return d;
            return null;
        }

        public static void Open(Shell shell, int dilemmaId)
        {
            var g = Session.G;
            var d = Find(g, dilemmaId);
            if (d == null) { shell.Toast("That decision has already been settled.", Theme.TextDim, IconKind.Warn); return; }
            var p = g.ProductById(d.ProductId);
            var options = g.DilemmaOptions(d);
            VisualElement card = null;
            // Compact (and narrow Regular): a full-screen sheet, vignette and story left, options right, Choose in the
            // header. Touch everywhere: tap selects an option and [Choose] commits (the choice is final); mouse on
            // Wide keeps click-to-commit (LAYOUT §4.6).
            bool sheet = shell.IsSheet(720);
            bool selectMode = Layout.Touch || sheet;
            int selected = -1;
            Button chooseBtn = null;
            var optCards = new List<VisualElement>();

            var col = Kit.Col(0);
            VisualElement leftCol = col, rightCol = col;
            if (sheet)
            {
                var two = Kit.Row(16, Align.FlexStart);
                leftCol = Kit.Col(0);
                leftCol.style.width = Mathf.Clamp(Layout.Safe.width * 0.38f, 240, 330); leftCol.style.flexShrink = 0;
                rightCol = Kit.Col(0);
                rightCol.style.flexGrow = 1; rightCol.style.flexShrink = 1; rightCol.style.minWidth = 0;
                two.Add(leftCol); two.Add(rightCol);
                col.Add(two);
            }

            // ---- vignette header, bled to the card's edges
            var head = new VisualElement();
            head.style.height = sheet ? 140 : 200;
            if (!sheet) head.style.marginLeft = head.style.marginRight = head.style.marginTop = -28;
            if (sheet) Kit.Radius(head, Theme.T.Radius);
            head.style.borderTopLeftRadius = head.style.borderTopRightRadius = Theme.Radius;
            head.style.overflow = Overflow.Hidden;
            head.style.flexShrink = 0;
            var vignette = new DilemmaVignette((DilemmaType)d.Type);
            vignette.style.position = Position.Absolute;
            vignette.style.left = 0; vignette.style.right = 0; vignette.style.top = 0; vignette.style.bottom = 0;
            if (sheet)
            {
                // the art is composed for 720 x 200: on a phone draw it larger and scale it down, so nothing is cut
                const float artScale = 0.7f;
                vignette.style.right = StyleKeyword.Auto; vignette.style.bottom = StyleKeyword.Auto;
                vignette.style.width = Length.Percent(100f / artScale); vignette.style.height = 200;
                vignette.style.transformOrigin = new TransformOrigin(0, 0);
                vignette.style.scale = new Scale(new Vector3(artScale, artScale, 1));
            }
            head.Add(vignette);
            if (d.Type == (int)DilemmaType.ExamPromo)
            {
                // the price tag's text (Painter2D draws no text)
                var tag = Kit.Display("−10%", 22, Theme.PaperInk, true);
                tag.style.position = Position.Absolute;
                tag.style.width = 64; tag.style.height = 30;
                tag.style.unityTextAlign = TextAnchor.MiddleCenter;
                tag.style.left = Length.Percent(50); tag.style.marginLeft = DilemmaVignette.TagCX - 22;
                tag.style.top = DilemmaVignette.TagCY - 15;
                tag.style.rotate = new Rotate(new Angle(DilemmaVignette.TagAngle));
                tag.pickingMode = PickingMode.Ignore;
                vignette.Add(tag);   // scales with the art
            }
            // fuse badge
            int left = DealText.WeeksLeft(d.Deadline, g.S.Week);
            var badge = new VisualElement();
            badge.style.position = Position.Absolute;
            badge.style.right = 16; badge.style.top = 16;
            badge.style.flexDirection = FlexDirection.Row;
            badge.style.alignItems = Align.Center;
            badge.style.backgroundColor = new Color(Theme.Ink.r, Theme.Ink.g, Theme.Ink.b, 0.8f);
            Kit.Radius(badge, 10);
            badge.style.paddingLeft = 10; badge.style.paddingRight = 12; badge.style.paddingTop = 6; badge.style.paddingBottom = 6;
            var fuse = new DealFuse(sheet ? 64 : 120, 20);
            fuse.Set(DealText.FuseFraction(d.CreatedWeek, d.Deadline, g.S.Week), left <= 0);
            badge.Add(fuse);
            var fl = Kit.Display(DealText.LeftLabel(left), Theme.FsSmall, left <= 0 ? Theme.Red : Theme.Text, true);
            fl.style.marginLeft = 8;
            badge.Add(fl);
            Kit.Tip(badge, () => "Decide by " + Game.DateString(d.Deadline) + ". If you leave it, \"" + options[options.Count - 1].Label + "\" happens.");
            if (!sheet) head.Add(badge);
            else { badge.style.position = Position.Relative; badge.style.right = 0; badge.style.top = 0; badge.style.paddingLeft = badge.style.paddingRight = 0; badge.style.backgroundColor = Color.clear; }   // phone: beside the product chip, clear of the art
            var kick = Kit.Caps(Kicker(d), Theme.Paper);
            kick.style.position = Position.Absolute;
            kick.style.left = sheet ? 8 : 20;
            if (sheet) kick.style.bottom = 8; else kick.style.top = 18;   // phone: on the bare foreground, not over the art
            kick.style.backgroundColor = new Color(Theme.Ink.r, Theme.Ink.g, Theme.Ink.b, 0.8f);
            kick.style.paddingLeft = kick.style.paddingRight = 8; kick.style.paddingTop = kick.style.paddingBottom = 4;
            Kit.Radius(kick, 6);
            head.Add(kick);
            leftCol.Add(head);

            // ---- title and situation
            var tr = Kit.Row(12);
            tr.style.marginTop = sheet ? Theme.T.Gap : 22;
            tr.style.flexWrap = Wrap.Wrap;
            if (!sheet) tr.Add(Kit.Display(TitleOf(d), Theme.FsTitle, Theme.Text, true));
            if (!sheet) tr.Add(Kit.Spacer());
            if (p != null)
            {
                var chip = Kit.Chip(p.Name, Theme.Company(g.S.CompanyColor));
                Kit.Tip(chip, () => p.Name + ": " + Game.Units(p.Units) + " sold, " + Game.Units(p.Stock) + " in stock, unit cost " + DealText.UnitPrice(p.UnitCost) + ", price " + DealText.UnitPrice(p.Price) + ".");
                tr.Add(chip);
            }
            if (sheet) { tr.Add(Kit.Spacer()); tr.Add(badge); }
            leftCol.Add(tr);
            var text = Kit.Text(d.Text, Theme.Fs, Theme.Text);
            text.style.marginTop = 8;
            leftCol.Add(text);
            var why = Kit.Dim(Context(g, d, p), Theme.FsSmall);
            why.style.marginTop = 6;
            leftCol.Add(why);

            // ---- options
            var opts = Kit.Col(sheet ? 16 : 10);
            opts.style.marginTop = sheet ? 0 : 18;
            for (int i = 0; i < options.Count; i++)
            {
                int idx = i;
                var o = options[i];
                bool isDefault = i == options.Count - 1;
                var oc = Kit.Card(sheet ? 18 : 16);
                oc.AddToClassList("df-card--hover");
                oc.style.minHeight = 64;
                oc.style.backgroundColor = Theme.Raised;
                oc.style.flexDirection = FlexDirection.Row;
                oc.style.alignItems = Align.Center;
                oc.style.flexShrink = 0;
                oc.style.borderLeftWidth = 3;
                oc.style.borderLeftColor = o.Odds < 1 ? Theme.Warn : o.Cost > 0 ? Theme.Amber : Theme.Hairline;

                var lc = Kit.Col(4);
                lc.style.flexGrow = 1; lc.style.flexShrink = 1;
                var lr = Kit.Row(10);
                lr.style.flexWrap = Wrap.Wrap;
                lr.Add(Kit.Display(o.Label, 20, Theme.Text, true));
                if (isDefault)
                {
                    var dc = Kit.Chip("If you wait", Theme.TextDim);
                    Kit.Tip(dc, () => "Nothing chosen by " + Game.DateString(d.Deadline) + " means this one.");
                    lr.Add(dc);
                }
                lc.Add(lr);
                lc.Add(Kit.Text(o.Detail, Theme.FsSmall, Theme.TextDim));
                if (o.Cost > 0 && g.S.Cash - o.Cost < 0)
                    lc.Add(Kit.Text("You hold " + Game.Money(g.S.Cash) + ": this puts you into the overdraft.", Theme.FsTiny, Theme.Warn));
                oc.Add(lc);

                var rc = Kit.Col(4);
                rc.style.alignItems = Align.FlexEnd;
                rc.style.marginLeft = sheet ? 8 : 16;
                rc.style.minWidth = sheet ? 0 : 120;
                rc.style.flexShrink = 0;   // the words give way, never the price or the risk
                var cost = Kit.Display(o.Cost > 0 ? Game.Money(o.Cost) : "Free", 22, o.Cost > 0 ? Theme.Amber : Theme.TextDim, true);
                if (!Layout.Touch) Kit.Tip(cost, () => o.Cost > 0 ? CostTip(d, p, o) : "No cash changes hands.");
                cost.style.whiteSpace = WhiteSpace.NoWrap;
                rc.Add(cost);
                if (o.Odds < 1)
                {
                    var risk = Kit.Chip((o.Odds * 100).ToString("0") + "% risk", Theme.Warn);
                    Kit.Tip(risk, () => "The chance that the bad outcome in this line happens. It is rolled once, when you choose.");
                    risk[0].style.whiteSpace = WhiteSpace.NoWrap;
                    rc.Add(risk);
                }
                oc.Add(rc);

                if (Layout.Touch) Kit.Tip(oc, () => (o.Cost > 0 ? CostTip(d, p, o) : "No cash changes hands.") + (o.Odds < 1 ? " " + (o.Odds * 100).ToString("0") + "% chance the bad outcome happens, rolled once when you choose." : ""));
                if (selectMode)
                {
                    Kit.Click(oc, () =>
                    {
                        selected = idx;
                        for (int k = 0; k < optCards.Count; k++) optCards[k].EnableInClassList("df-card--selected", k == idx);
                        if (chooseBtn != null) chooseBtn.SetEnabled(true);
                    });
                }
                else Kit.Click(oc, () => Choose(shell, card, dilemmaId, idx, o.Label));
                optCards.Add(oc);
                opts.Add(oc);
                Tween.SlideIn(oc, 24, 0.3f, 0.12f + 0.06f * i);
            }
            rightCol.Add(opts);

            // ---- footer
            Action commit = () =>
            {
                if (selected < 0) { Sfx.Error(); return; }
                Choose(shell, card, dilemmaId, selected, options[selected].Label);
            };
            var foot = Kit.Row(10);
            foot.style.marginTop = sheet ? Theme.T.Gap : 18;
            foot.Add(Kit.Dim("Choosing is final. The news will remember it.", Theme.FsSmall));
            foot.Add(Kit.Spacer());
            if (!sheet)
            {
                foot.Add(Kit.Button("Decide later", () => shell.CloseModal(card), Kit.BtnKind.Ghost, true));
                if (selectMode)
                {
                    chooseBtn = Kit.Button("Choose", commit, Kit.BtnKind.Primary);
                    chooseBtn.SetEnabled(false);
                    foot.Add(chooseBtn);
                }
            }
            col.Add(foot);

            if (sheet)
            {
                card = shell.OpenSheet(TitleOf(d), col, 720, true,
                    new SheetAction("Decide later", () => shell.CloseModal(card), Kit.BtnKind.Ghost),
                    new SheetAction("Choose", commit, Kit.BtnKind.Primary));
                chooseBtn = ProductsUi.SheetButton(card, "Choose");
                if (chooseBtn != null) chooseBtn.SetEnabled(false);
            }
            else
            {
                card = shell.OpenModal(col, 720);
                card.style.overflow = Overflow.Hidden;
            }
            Sfx.Whoosh();
        }

        private static string Context(Game g, Dilemma d, Product p)
        {
            switch ((DilemmaType)d.Type)
            {
                case DilemmaType.DefectStory:
                    return p == null ? "" : Game.Units(p.Units) + " units sold so far. A recall replaces a quarter of them at " + DealText.UnitPrice(p.UnitCost) + " each.";
                case DilemmaType.CrunchRequest:
                    return p == null ? "" : "The prototype is due " + Game.DateString(p.ReadyWeek) + ". Crunching moves it to " + Game.DateString(Math.Max(g.S.Week + 1, p.ReadyWeek - 2)) + ".";
                case DilemmaType.ExamPromo:
                    return p == null ? "" : "The " + p.Name + " sells at $" + p.Price.ToString("0.00") + "; the discount takes it to $" + (Math.Round(p.Price * 0.9) - 0.01).ToString("0.00") + " for 6 weeks, then the price comes back.";
            }
            return "";
        }

        private static string CostTip(Dilemma d, Product p, Game.DilemmaOption o)
        {
            if (d.Type == (int)DilemmaType.DefectStory && p != null)
                return Game.Units(p.Units) + " units sold × 25% × " + DealText.UnitPrice(p.UnitCost) + " unit cost" + (o.Odds < 1 ? ", halved for a repair programme." : ".");
            return "Paid at once.";
        }

        private static void Choose(Shell shell, VisualElement card, int id, int option, string label)
        {
            var g = Session.G;
            if (Find(g, id) == null) { shell.CloseModal(card); shell.Toast("Too late: that decision has already been settled.", Theme.TextDim, IconKind.Warn); return; }
            int before = g.S.Ticker.Count;
            g.ChooseDilemma(id, option);
            Sfx.Stamp();
            shell.CloseModal(card);
            if (g.S.Ticker.Count > before)
            {
                var t = g.S.Ticker[g.S.Ticker.Count - 1];
                shell.Toast(t.Text, t.Kind == 2 ? Theme.Lime : t.Kind == 3 ? Theme.Red : Theme.Amber, t.Kind == 3 ? IconKind.Warn : IconKind.Check);
            }
            else shell.Toast("Decided: " + label + ".", Theme.TextDim, IconKind.Check);
            Session.Changed();
        }
    }

    /// <summary>The 200 px header art of a dilemma, drawn per type with Painter2D on a warm night desk.</summary>
    public sealed class DilemmaVignette : Drawn
    {
        public readonly DilemmaType Type;
        // where the exam-promo tag's label sits, relative to the horizontal centre
        public const float TagCX = 112, TagCY = 100, TagAngle = -8;

        public DilemmaVignette(DilemmaType type)
        {
            Type = type;
            pickingMode = PickingMode.Ignore;
            // the clock's second hand and the mug's steam move
            if (type == DilemmaType.CrunchRequest)
                schedule.Execute(() => { if (panel != null && !Tween.ReduceMotion) MarkDirtyRepaint(); }).Every(100);
        }

        private static Color A(Color c, float a) { return new Color(c.r, c.g, c.b, a); }

        private static void Poly(Painter2D p, Color c, params Vector2[] pts)
        {
            p.fillColor = c;
            p.BeginPath(); p.MoveTo(pts[0]);
            for (int i = 1; i < pts.Length; i++) p.LineTo(pts[i]);
            p.ClosePath(); p.Fill();
        }

        private static void PolyStroke(Painter2D p, Color c, float w, bool close, params Vector2[] pts)
        {
            p.strokeColor = c; p.lineWidth = w; p.lineJoin = LineJoin.Round; p.lineCap = LineCap.Round;
            p.BeginPath(); p.MoveTo(pts[0]);
            for (int i = 1; i < pts.Length; i++) p.LineTo(pts[i]);
            if (close) p.ClosePath();
            p.Stroke();
        }

        private static Vector2[] RotRect(Vector2 c, float w, float h, float deg)
        {
            float a = deg * Mathf.Deg2Rad, cs = Mathf.Cos(a), sn = Mathf.Sin(a);
            Vector2 R(float x, float y) { return c + new Vector2(x * cs - y * sn, x * sn + y * cs); }
            return new[] { R(-w / 2, -h / 2), R(w / 2, -h / 2), R(w / 2, h / 2), R(-w / 2, h / 2) };
        }

        private static Vector2 Rot(Vector2 c, Vector2 local, float deg)
        {
            float a = deg * Mathf.Deg2Rad, cs = Mathf.Cos(a), sn = Mathf.Sin(a);
            return c + new Vector2(local.x * cs - local.y * sn, local.x * sn + local.y * cs);
        }

        protected override void Draw(Painter2D p, Rect r)
        {
            // night wall, a warm pool of light, the desk
            FillRoundRect(p, r, 0, Theme.Hex(0x15191F));
            float deskY = r.yMin + r.height * 0.72f;
            var glowC = new Vector2(r.center.x, deskY);
            for (int i = 6; i >= 1; i--) Circle(p, glowC, 60 + i * 55, A(Theme.Amber, 0.018f));
            // wall planks
            for (float x = r.xMin + 60; x < r.xMax; x += 120) Line(p, new Vector2(x, r.yMin), new Vector2(x, deskY), A(Theme.Hairline, 0.5f), 1);
            Poly(p, Theme.Hex(0x241D17), new Vector2(r.xMin, deskY), new Vector2(r.xMax, deskY), new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax));
            Line(p, new Vector2(r.xMin, deskY), new Vector2(r.xMax, deskY), A(Theme.Copper, 0.55f), 2);
            for (float y = deskY + 12; y < r.yMax; y += 14) Line(p, new Vector2(r.xMin, y), new Vector2(r.xMax, y), A(Theme.Ink, 0.35f), 1);

            switch (Type)
            {
                case DilemmaType.DefectStory: DrawDefect(p, r, deskY); break;
                case DilemmaType.CrunchRequest: DrawCrunch(p, r, deskY); break;
                case DilemmaType.ExamPromo: DrawExam(p, r, deskY); break;
            }
            // a soft vignette at the edges
            for (int i = 0; i < 4; i++)
            {
                float w = 18 + i * 14;
                Poly(p, A(Theme.Ink, 0.12f), new Vector2(r.xMin, r.yMin), new Vector2(r.xMin + w, r.yMin), new Vector2(r.xMin + w, r.yMax), new Vector2(r.xMin, r.yMax));
                Poly(p, A(Theme.Ink, 0.12f), new Vector2(r.xMax - w, r.yMin), new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), new Vector2(r.xMax - w, r.yMax));
            }
        }

        // ---- a cracked device and the morning paper
        private void DrawDefect(Painter2D p, Rect r, float deskY)
        {
            float cx = r.center.x;
            // newspaper, tilted, lying back right
            var nc = new Vector2(cx + 80, deskY - 52);
            const float na = -6;
            var sheet = RotRect(nc, 250, 132, na);
            Poly(p, A(Theme.Ink, 0.45f), sheet[0] + new Vector2(6, 8), sheet[1] + new Vector2(6, 8), sheet[2] + new Vector2(6, 8), sheet[3] + new Vector2(6, 8));
            Poly(p, Theme.Paper, sheet);
            // fold line and masthead
            Line(p, Rot(nc, new Vector2(0, -66), na), Rot(nc, new Vector2(0, 66), na), A(Theme.PaperInk, 0.12f), 1.5f);
            PolyStroke(p, Theme.PaperInk, 6, false, Rot(nc, new Vector2(-110, -50), na), Rot(nc, new Vector2(-10, -50), na));
            Line(p, Rot(nc, new Vector2(-114, -40), na), Rot(nc, new Vector2(114, -40), na), A(Theme.PaperInk, 0.5f), 1);
            // headline
            PolyStroke(p, Theme.PaperInk, 9, false, Rot(nc, new Vector2(-110, -26), na), Rot(nc, new Vector2(60, -26), na));
            PolyStroke(p, Theme.PaperInk, 9, false, Rot(nc, new Vector2(-110, -12), na), Rot(nc, new Vector2(10, -12), na));
            // photo box with a device silhouette
            var ph = new[] { Rot(nc, new Vector2(20, -4), na), Rot(nc, new Vector2(110, -4), na), Rot(nc, new Vector2(110, 54), na), Rot(nc, new Vector2(20, 54), na) };
            Poly(p, A(Theme.PaperInk, 0.16f), ph);
            Poly(p, A(Theme.PaperInk, 0.55f), Rot(nc, new Vector2(56, 4), na), Rot(nc, new Vector2(74, 4), na), Rot(nc, new Vector2(74, 48), na), Rot(nc, new Vector2(56, 48), na));
            PolyStroke(p, Theme.Red, 2.5f, true, Rot(nc, new Vector2(48, 0), na), Rot(nc, new Vector2(82, 0), na), Rot(nc, new Vector2(82, 52), na), Rot(nc, new Vector2(48, 52), na));
            // body copy columns
            for (int i = 0; i < 6; i++)
            {
                float y = 4 + i * 9;
                Line(p, Rot(nc, new Vector2(-110, y), na), Rot(nc, new Vector2(i == 5 ? -40 : 8, y), na), A(Theme.PaperInk, 0.35f), 2);
            }

            // the device: an era-1 candybar, a little forward and left
            var dc = new Vector2(cx - 150, deskY - 38);
            const float da = 9;
            var body = RotRect(dc, 62, 128, da);
            Poly(p, A(Theme.Ink, 0.5f), body[0] + new Vector2(7, 7), body[1] + new Vector2(7, 7), body[2] + new Vector2(7, 7), body[3] + new Vector2(7, 7));
            Poly(p, Theme.Raised2, body);
            PolyStroke(p, Theme.TextFaint, 1.5f, true, body);
            // antenna
            PolyStroke(p, Theme.Raised2, 6, false, Rot(dc, new Vector2(18, -64), da), Rot(dc, new Vector2(18, -78), da));
            // screen
            var scr = new[] { Rot(dc, new Vector2(-22, -52), da), Rot(dc, new Vector2(22, -52), da), Rot(dc, new Vector2(22, -10), da), Rot(dc, new Vector2(-22, -10), da) };
            Poly(p, Theme.BoardGreen, scr);
            // the crack, spidering from an impact point
            var hit = Rot(dc, new Vector2(8, -34), da);
            Vector2 L(float x, float y) { return Rot(dc, new Vector2(x, y), da); }
            PolyStroke(p, Theme.Paper, 1.4f, false, hit, L(0, -40), L(-8, -38), L(-20, -48));
            PolyStroke(p, Theme.Paper, 1.4f, false, hit, L(14, -42), L(20, -50));
            PolyStroke(p, Theme.Paper, 1.4f, false, hit, L(4, -24), L(-6, -18), L(-12, -12));
            PolyStroke(p, Theme.Paper, 1.2f, false, hit, L(20, -28), L(22, -20));
            PolyStroke(p, A(Theme.Paper, 0.6f), 1, false, L(-8, -38), L(-14, -30));
            Circle(p, hit, 2.2f, Theme.Paper);
            // keypad
            for (int row = 0; row < 4; row++)
                for (int k = 0; k < 3; k++)
                {
                    var kc = L(-14 + k * 14, 8 + row * 11);
                    Circle(p, kc, 3.2f, A(Theme.TextDim, 0.8f));
                }
            // a chip of glass on the desk
            Poly(p, A(Theme.Paper, 0.7f), new Vector2(cx - 92, deskY + 22), new Vector2(cx - 86, deskY + 19), new Vector2(cx - 88, deskY + 26));
            Poly(p, A(Theme.Paper, 0.5f), new Vector2(cx - 70, deskY + 30), new Vector2(cx - 66, deskY + 28), new Vector2(cx - 67, deskY + 33));
        }

        // ---- a late clock and a desk lamp over unfinished work
        private void DrawCrunch(Painter2D p, Rect r, float deskY)
        {
            float cx = r.center.x;
            // light cone from the lamp
            var lampHead = new Vector2(cx + 70, r.yMin + 58);
            Poly(p, A(Theme.Warn, 0.10f), lampHead + new Vector2(-18, 10), lampHead + new Vector2(22, 18), new Vector2(cx + 10, deskY + 6), new Vector2(cx - 150, deskY + 6));
            Poly(p, A(Theme.Warn, 0.07f), lampHead + new Vector2(-12, 12), lampHead + new Vector2(14, 16), new Vector2(cx - 30, deskY + 6), new Vector2(cx - 110, deskY + 6));

            // the clock on the wall, near midnight
            var cc = new Vector2(cx - 210, r.yMin + 70);
            Circle(p, cc + new Vector2(4, 5), 46, A(Theme.Ink, 0.5f));
            Circle(p, cc, 46, Theme.Raised2);
            Circle(p, cc, 40, Theme.Paper);
            for (int i = 0; i < 12; i++)
            {
                float a = i * 30 * Mathf.Deg2Rad;
                var d = new Vector2(Mathf.Sin(a), -Mathf.Cos(a));
                Line(p, cc + d * (i % 3 == 0 ? 30 : 34), cc + d * 37, Theme.PaperInk, i % 3 == 0 ? 3 : 1.5f);
            }
            float hour = (11 + 52 / 60f) * 30 * Mathf.Deg2Rad, min = 52 * 6 * Mathf.Deg2Rad;
            float sec = (Tween.ReduceMotion ? 20 : (Time.unscaledTime * 6) % 360) * Mathf.Deg2Rad;
            PolyStroke(p, Theme.PaperInk, 4, false, cc, cc + new Vector2(Mathf.Sin(hour), -Mathf.Cos(hour)) * 20);
            PolyStroke(p, Theme.PaperInk, 2.5f, false, cc, cc + new Vector2(Mathf.Sin(min), -Mathf.Cos(min)) * 31);
            PolyStroke(p, Theme.Red, 1.2f, false, cc - new Vector2(Mathf.Sin(sec), -Mathf.Cos(sec)) * 6, cc + new Vector2(Mathf.Sin(sec), -Mathf.Cos(sec)) * 33);
            Circle(p, cc, 3, Theme.Red);

            // papers and a board on the desk under the light
            Poly(p, A(Theme.Ink, 0.4f), RotRect(new Vector2(cx - 60, deskY + 12), 120, 26, -3));
            Poly(p, Theme.Paper, RotRect(new Vector2(cx - 64, deskY + 8), 120, 24, -3));
            Poly(p, A(Theme.Paper, 0.85f), RotRect(new Vector2(cx - 50, deskY + 4), 110, 22, 4));
            var board = RotRect(new Vector2(cx - 40, deskY - 6), 86, 30, -2);
            Poly(p, Theme.BoardGreenLight, board);
            PolyStroke(p, A(Theme.Copper, 0.9f), 1.5f, false, board[0] + new Vector2(10, 8), board[0] + new Vector2(40, 10), board[0] + new Vector2(52, 20));
            Poly(p, Theme.Raised2, RotRect(new Vector2(cx - 30, deskY - 8), 18, 14, -2));

            // the mug
            var mug = new Vector2(cx - 150, deskY - 16);
            Poly(p, Theme.Copper, mug + new Vector2(-14, -18), mug + new Vector2(14, -18), mug + new Vector2(12, 16), mug + new Vector2(-12, 16));
            p.strokeColor = Theme.Copper; p.lineWidth = 4;
            p.BeginPath(); p.Arc(mug + new Vector2(15, -1), 8, -80, 80); p.Stroke();
            for (int i = 0; i < 2; i++)
            {
                float ox = -5 + i * 9, t = Tween.ReduceMotion ? 0 : Time.unscaledTime * 1.5f + i;
                PolyStroke(p, A(Theme.TextDim, 0.45f), 1.5f, false, mug + new Vector2(ox, -24), mug + new Vector2(ox + 3 * Mathf.Sin(t), -32), mug + new Vector2(ox - 2, -40));
            }

            // the lamp: base, two arm segments, shade
            var baseC = new Vector2(cx + 150, deskY - 4);
            Poly(p, Theme.Raised2, baseC + new Vector2(-28, -6), baseC + new Vector2(28, -6), baseC + new Vector2(32, 4), baseC + new Vector2(-32, 4));
            var elbow = new Vector2(cx + 120, r.yMin + 70);
            PolyStroke(p, Theme.TextDim, 5, false, baseC + new Vector2(0, -6), elbow, lampHead + new Vector2(10, -6));
            Circle(p, elbow, 5, Theme.TextDim);
            var shade = new[] { lampHead + new Vector2(-4, -20), lampHead + new Vector2(22, -6), lampHead + new Vector2(24, 20), lampHead + new Vector2(-22, 8) };
            Poly(p, Theme.Amber, shade);
            PolyStroke(p, Theme.AmberDeep, 2, true, shade);
            Circle(p, lampHead + new Vector2(2, 14), 6, Theme.Paper);
        }

        // ---- a stack of books and a price tag
        private void DrawExam(Painter2D p, Rect r, float deskY)
        {
            float cx = r.center.x;
            Color[] covers = { Theme.Hex(0x2F5AA8), Theme.Hex(0x5A4A8A), Theme.Hex(0x2E6F7A), Theme.Hex(0xB5463A), Theme.Hex(0x6E8B3D) };
            float[] widths = { 190, 170, 182, 150, 160 };
            float[] offs = { 0, 12, -8, 18, 4 };
            float y = deskY + 6;
            float bx = cx - 110;
            for (int i = 0; i < covers.Length; i++)
            {
                float h = i == 2 ? 26 : 22;
                var rc = new Rect(bx - widths[i] / 2 + offs[i], y - h, widths[i], h);
                FillRoundRect(p, new Rect(rc.x + 4, rc.y + 4, rc.width, rc.height), 3, A(Theme.Ink, 0.35f));
                FillRoundRect(p, rc, 3, covers[i]);
                // page block on the right end
                FillRoundRect(p, new Rect(rc.xMax - 16, rc.y + 3, 13, rc.height - 6), 1, Theme.Paper);
                for (float ly = rc.y + 6; ly < rc.yMax - 4; ly += 3) Line(p, new Vector2(rc.xMax - 15, ly), new Vector2(rc.xMax - 4, ly), A(Theme.PaperInk, 0.25f), 0.8f);
                // spine bands
                Line(p, new Vector2(rc.x + 18, rc.y + 2), new Vector2(rc.x + 18, rc.yMax - 2), A(Theme.Paper, 0.35f), 2);
                Line(p, new Vector2(rc.x + 26, rc.y + 2), new Vector2(rc.x + 26, rc.yMax - 2), A(Theme.Paper, 0.2f), 1);
                y -= h;
            }
            // a pencil on top
            var pa = new Vector2(bx - 70, y - 5); var pb = new Vector2(bx + 40, y - 12);
            PolyStroke(p, Theme.Warn, 7, false, pa, pb);
            var dir = (pb - pa).normalized; var nrm = new Vector2(-dir.y, dir.x);
            Poly(p, Theme.Paper, pb + nrm * 3.5f, pb - nrm * 3.5f, pb + dir * 12);
            Circle(p, pb + dir * 11, 1.6f, Theme.PaperInk);
            PolyStroke(p, Theme.Copper, 7, false, pa - dir * 6, pa);

            // the price tag, hung by a string from the top book
            var tc = new Vector2(cx + TagCX, r.yMin + TagCY);
            const float ta = TagAngle;
            Vector2 T(float x, float yy) { return Rot(tc, new Vector2(x, yy), ta); }
            var anchor = new Vector2(bx + 60, y + 4);
            p.strokeColor = A(Theme.Paper, 0.7f); p.lineWidth = 1.5f;
            p.BeginPath(); p.MoveTo(anchor); p.BezierCurveTo(anchor + new Vector2(40, -60), T(-80, -50), T(-56, 0)); p.Stroke();
            var tag = new[] { T(-60, 0), T(-40, -24), T(60, -24), T(60, 24), T(-40, 24) };
            Poly(p, A(Theme.Ink, 0.45f), tag[0] + new Vector2(5, 6), tag[1] + new Vector2(5, 6), tag[2] + new Vector2(5, 6), tag[3] + new Vector2(5, 6), tag[4] + new Vector2(5, 6));
            Poly(p, Theme.Amber, tag);
            PolyStroke(p, Theme.AmberDeep, 1.5f, true, tag);
            Circle(p, T(-44, 0), 5, Theme.Hex(0x15191F));
            p.strokeColor = A(Theme.PaperInk, 0.5f); p.lineWidth = 1;
            p.BeginPath(); p.Arc(T(-44, 0), 5, 0, 360); p.Stroke();
            // a stitched edge inside the tag
            for (float x = -32; x < 54; x += 8) Line(p, T(x, -19), T(x + 4, -19), A(Theme.PaperInk, 0.35f), 1);
            for (float x = -32; x < 54; x += 8) Line(p, T(x, 19), T(x + 4, 19), A(Theme.PaperInk, 0.35f), 1);
        }
    }
}
