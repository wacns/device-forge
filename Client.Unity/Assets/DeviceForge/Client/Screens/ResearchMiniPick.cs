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
    /// The MINIATURISE PICK modal (§6.3): Assembly t2 and t4 each let the player shrink one part
    /// family for good. Installs Flows.OpenMiniPick and opens itself when the pick is due.
    /// </summary>
    public static class ResearchMiniPick
    {
        private static readonly PartKind[] Choices = { PartKind.Soc, PartKind.Radio, PartKind.Audio };
        private static VisualElement _card;
        private static bool _snoozed;
        private static Shell _shell;

        private static Game G { get { return Session.G; } }

        [AppInit]
        private static void Init(Shell shell)
        {
            _shell = shell;
            Flows.OpenMiniPick = Open;
            Session.OnChanged += () => AutoOpen(_shell);
        }

        public static bool Due { get { return G != null && (G.S.Flags & Game.FlagMiniPickDue) != 0; } }

        /// <summary>Opens the pick when it is due, unless the player put it off or another modal is up.</summary>
        public static void AutoOpen(Shell shell)
        {
            if (shell == null || !Due || _snoozed || IsOpen || shell.ModalOpen) return;
            Open(shell);
        }

        /// <summary>Called when the Research screen is shown: a put-off pick asks again there.</summary>
        public static void Unsnooze() { _snoozed = false; }

        private static bool IsOpen { get { return _card != null && _card.panel != null; } }

        public static void Open(Shell shell)
        {
            if (shell == null || G == null) return;
            if (IsOpen) return;
            if (!Due) { shell.Toast("No miniaturise pick is waiting. Assembly tiers 2 and 4 each grant one.", Theme.TextDim, IconKind.Bench); return; }

            // On Compact and Regular this is a full-screen sheet with "Decide later" in its header (it has no ✕: the
            // choice is permanent and the pick waits). On Wide it is today's centred card.
            bool sheet = shell.IsSheet(1040);
            var col = Kit.Col(0);
            if (!sheet)
            {
                var head = new VisualElement();
                head.style.flexDirection = FlexDirection.Row;
                head.style.alignItems = Align.Center;
                head.Add(new Icon(IconKind.Bench, 28, Theme.Violet));
                var ht = new VisualElement();
                ht.style.marginLeft = 12;
                ht.Add(Kit.Caps("Assembly · miniaturise pick #" + (G.S.MiniPicks.Count + 1), Theme.Violet));
                ht.Add(Kit.Title("Shrink one part family"));
                head.Add(ht);
                col.Add(head);
            }
            else col.Add(Kit.Caps("Assembly · miniaturise pick #" + (G.S.MiniPicks.Count + 1), Theme.Violet));
            var intro = Kit.Text("Your line can now build one kind of part smaller, for every design from now on. The choice is permanent. Pick the part whose space you want back.", Theme.Fs, Theme.TextDim);
            intro.style.marginTop = Theme.Sp(10);
            col.Add(intro);

            var d = ResearchModel.PreviewDesign(G);
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Stretch;
            row.style.marginTop = Theme.Sp(18);
            for (int i = 0; i < Choices.Length; i++)
            {
                var c = ChoiceCard(shell, Choices[i], d);
                if (i < Choices.Length - 1) c.style.marginRight = Theme.T.Gap;
                row.Add(c);
                Tween.SlideIn(c, 0, 0.3f, 0.06f * i);
            }
            col.Add(row);

            var foot = new VisualElement();
            foot.style.flexDirection = FlexDirection.Row;
            foot.style.alignItems = Align.Center;
            foot.style.marginTop = Theme.Sp(18);
            var fl = Kit.Text(d != null ? "Previews use the " + d.Name + " as it stands, with the shrunk part kept in place." : "Design a device on the Bench to see what each choice frees on it.", Theme.FsTiny, Theme.TextDim);
            fl.style.flexShrink = 1;
            foot.Add(fl);
            foot.Add(Kit.Spacer());
            if (!sheet) foot.Add(Kit.Button("Decide later", () => { _snoozed = true; Close(shell); }, Kit.BtnKind.Ghost));
            col.Add(foot);

            if (sheet) _card = shell.OpenSheet("Shrink one part family", col, 1040, false, new SheetAction("Decide later", () => { _snoozed = true; Close(shell); }, Kit.BtnKind.Ghost));
            else _card = shell.OpenModal(col, 1040, false);
            Sfx.Whoosh();
        }

        private static void Close(Shell shell)
        {
            if (_card != null) shell.CloseModal(_card);
            _card = null;
        }

        // ---------------------------------------------------------------- a choice

        private static void Sizes(PartKind k, out int ow, out int oh, out int nw, out int nh)
        {
            var def = Defs.Part(k);
            ow = def.FootW; oh = def.FootH;
            var one = new List<int> { (int)k };
            Bench.Footprint(k, one, out nw, out nh);
        }

        private static string Explain(PartKind k)
        {
            switch (k)
            {
                case PartKind.Soc: return "The SoC drops from 2×2 to 2×1. Two cells come back for the battery, and a smaller SoC is easier to keep clear of the radio and the battery, so fewer hot spots.";
                case PartKind.Radio: return "The radio drops from 2×2 to 1×2 and still sits on the top or bottom edge. Two cells come back along that edge, where space is tightest.";
                default: return "The speaker drops from 1×2 to 1×1. One edge cell comes back, which leaves room on the rim for the IR port or a wider battery.";
            }
        }

        private static VisualElement ChoiceCard(Shell shell, PartKind k, Design d)
        {
            bool taken = G.S.MiniPicks.Contains((int)k);
            int ow, oh, nw, nh;
            Sizes(k, out ow, out oh, out nw, out nh);
            int freed = ow * oh - nw * nh;

            var card = Kit.Card(18);
            card.style.flexGrow = 1;
            card.style.flexBasis = 0;
            card.style.minWidth = 0;
            card.style.backgroundColor = Theme.Raised;
            if (!taken) card.AddToClassList("df-card--hover");
            else card.style.opacity = 0.5f;

            var top = new VisualElement();
            top.style.flexDirection = FlexDirection.Row;
            top.style.alignItems = Align.Center;
            var glyph = new FootprintGlyph(ow, oh, nw, nh);
            top.Add(glyph);
            var tcol = new VisualElement();
            tcol.style.marginLeft = Theme.Sp(14);
            tcol.style.flexShrink = 1;
            tcol.Add(Kit.Display(Defs.Part(k).Name, Theme.FsBig, Theme.Text, true));
            tcol.Add(Kit.Display(ow + "×" + oh + "  →  " + nw + "×" + nh, Theme.Fs, Theme.Violet));
            var fr = Kit.Chip("Frees " + freed + (freed == 1 ? " cell" : " cells"), Theme.Lime);
            fr.style.marginTop = 6;
            fr.style.alignSelf = Align.FlexStart;
            Kit.Tip(fr, () => "Board cells are 8 mm squares. Every free cell can join the battery rectangle or hold another part.");
            tcol.Add(fr);
            top.Add(tcol);
            card.Add(top);

            var ex = Kit.Text(Explain(k), Theme.FsSmall, Theme.Text);
            ex.style.marginTop = Theme.Sp(14);
            card.Add(ex);

            var onDesign = Kit.Text(OnDesign(k, d), Theme.FsSmall, Theme.Lime);
            onDesign.style.marginTop = Theme.Sp(10);
            Kit.Tip(onDesign, () => "Bench model run on a copy of the design: the " + Defs.Part(k).Name + " shrunk in place, everything else untouched. Moving parts on the Bench can free more.");
            card.Add(onDesign);

            card.Add(Kit.Spacer());
            var btn = Kit.Button(taken ? "Already shrunk" : "Shrink the " + Defs.Part(k).Name, () => Pick(shell, k), Kit.BtnKind.Primary);
            btn.style.marginTop = Theme.Sp(16);
            btn.SetEnabled(!taken);
            card.Add(btn);
            return card;
        }

        /// <summary>What the pick frees on the given design, measured with Bench.Evaluate.</summary>
        private static string OnDesign(PartKind k, Design d)
        {
            if (d == null) return "";
            bool used = false;
            foreach (var p in d.Parts) if (p.Kind == (int)k) used = true;
            if (!used) return "The " + d.Name + " has no " + Defs.Part(k).Name.ToLowerInvariant() + ", so nothing changes on it.";
            var tc = G.Tech();
            var before = Bench.Evaluate(d, tc);
            var tc2 = tc;
            tc2.MiniPicks = new List<int>(tc.MiniPicks ?? new List<int>());
            if (!tc2.MiniPicks.Contains((int)k)) tc2.MiniPicks.Add((int)k);
            var d2 = d.Clone();
            Bench.Miniaturise(d2, k);   // the same resize Core applies on the pick (keeps edge contact)
            var after = Bench.Evaluate(d2, tc2);
            int dc = after.BatteryCells - before.BatteryCells;
            double dh = after.Hours - before.Hours;
            if (dc > 0) return "On the " + d.Name + ": battery +" + dc + (dc == 1 ? " cell" : " cells") + ", " + Kit.Signed(dh, "0.0") + " h stamina.";
            int hot = before.HotSpots - after.HotSpots;
            if (hot > 0) return "On the " + d.Name + ": clears " + (hot == 1 ? "a hot spot" : hot + " hot spots") + " (" + Kit.Signed(after.Heat - before.Heat, "0.00") + " W).";
            return "On the " + d.Name + " the freed cells sit apart from the battery: move parts on the Bench to use them.";
        }

        private static void Pick(Shell shell, PartKind k)
        {
            if (G == null || !Due) { Close(shell); return; }
            G.PickMiniaturise(k);
            // Core resizes every open design in place (Bench.Miniaturise); count them for the toast.
            int resized = 0;
            foreach (var d in G.S.Designs)
            {
                if (d.Owner >= 0 || d.Locked) continue;
                foreach (var p in d.Parts) if (p.Kind == (int)k) { resized++; break; }
            }
            Close(shell);
            Sfx.Stamp();
            int nw, nh, ow, oh;
            Sizes(k, out ow, out oh, out nw, out nh);
            shell.Toast("Miniaturised: the " + Defs.Part(k).Name + " is now " + nw + "×" + nh + "." + (resized > 0 ? " " + resized + (resized == 1 ? " open design was" : " open designs were") + " updated in place." : ""), Theme.Violet, IconKind.Bench, () => shell.Show(ScreenId.Bench));
            Session.Changed();
        }

        /// <summary>Old footprint as a faint outline, the new one filled in on top.</summary>
        private sealed class FootprintGlyph : Drawn
        {
            private readonly int _ow, _oh, _nw, _nh;
            private const float Cell = 22;

            public FootprintGlyph(int ow, int oh, int nw, int nh)
            {
                _ow = ow; _oh = oh; _nw = nw; _nh = nh;
                style.width = Cell * 2 + 8; style.height = Cell * 2 + 8;
                style.flexShrink = 0;
                pickingMode = PickingMode.Ignore;
            }

            protected override void Draw(Painter2D p, Rect r)
            {
                var o = new Vector2(r.xMin + 4, r.yMin + 4);
                for (int y = 0; y < 2; y++)
                    for (int x = 0; x < 2; x++)
                    {
                        var cell = new Rect(o.x + x * Cell + 1, o.y + y * Cell + 1, Cell - 2, Cell - 2);
                        bool inOld = x < _ow && y < _oh, inNew = x < _nw && y < _nh;
                        if (inNew) FillRoundRect(p, cell, 4, Theme.Violet);
                        else if (inOld) { FillRoundRect(p, cell, 4, new Color(Theme.Lime.r, Theme.Lime.g, Theme.Lime.b, 0.16f)); StrokeRoundRect(p, cell, 4, new Color(Theme.Lime.r, Theme.Lime.g, Theme.Lime.b, 0.7f), 1.5f); }
                        else StrokeRoundRect(p, cell, 4, Theme.Hairline, 1);
                    }
            }
        }
    }
}
