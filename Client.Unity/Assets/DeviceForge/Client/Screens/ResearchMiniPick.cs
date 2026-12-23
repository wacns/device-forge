using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// The shrink pick (§6.3): Slim body and Tight body each let the player make one kind of part smaller for good. Three
    /// picture cards: the part, its old and new footprint, and what it gives the player's own phone. Installs
    /// Flows.OpenMiniPick and opens itself when the pick is due.
    /// </summary>
    public static class ResearchMiniPick
    {
        private static readonly PartKind[] Choices = { PartKind.Soc, PartKind.Radio, PartKind.Audio };
        private static readonly string[] Names = { "Chip", "Radio", "Speaker" };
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

        public static bool Due { get { return G != null && G.MiniPickDue; } }

        /// <summary>Opens the pick when it is due, unless the player put it off, a lesson runs or another sheet is up.</summary>
        public static void AutoOpen(Shell shell)
        {
            if (shell == null || !Due || _snoozed || IsOpen || shell.ModalOpen || Tutorial.Lesson.Active) return;
            Open(shell);
        }

        /// <summary>Called when the Research screen is shown: a put-off pick asks again there.</summary>
        public static void Unsnooze() { _snoozed = false; }

        private static bool IsOpen { get { return _card != null && _card.panel != null; } }

        public static void Open(Shell shell)
        {
            if (shell == null || G == null || IsOpen) return;
            if (!Due) { shell.Toast("Nothing to shrink right now", Theme.Text, "research/assembly_t2"); return; }
            using (Theme.Use(World.Research))
            {
                var t = Theme.T;
                var body = new VisualElement();
                body.Add(Kit.Text("Make one part smaller, for good.", Theme.Fs));
                var d = ResearchModel.PreviewDesign(G);
                int best = -1, bestCells = 0;
                for (int i = 0; i < Choices.Length; i++)
                {
                    int cells; double hours; int hot; bool used;
                    Effect(Choices[i], d, out cells, out hours, out hot, out used);
                    if (!G.S.MiniPicks.Contains((int)Choices[i]) && (best < 0 || cells > bestCells)) { best = i; bestCells = cells; }
                }
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Stretch;
                row.style.marginTop = t.Gap;
                for (int i = 0; i < Choices.Length; i++)
                {
                    var c = ChoiceCard(shell, i, d, i == best);
                    if (i < Choices.Length - 1) c.style.marginRight = t.Gap;
                    row.Add(c);
                }
                body.Add(row);
                var later = new SheetAction("Later", () => { _snoozed = true; Close(shell); }, Kit.BtnKind.Ghost);
                _card = shell.OpenSheet("Shrink a part", body, 900, false, later);
                if (later.Button != null) later.Button.name = "shrink-later";
            }
            Sfx.Whoosh();
        }

        private static void Close(Shell shell)
        {
            if (_card != null) shell.CloseModal(_card);
            _card = null;
        }

        private static void Sizes(PartKind k, out int ow, out int oh, out int nw, out int nh)
        {
            var def = Defs.Part(k);
            ow = def.FootW; oh = def.FootH;
            Bench.Footprint(k, new List<int> { (int)k }, out nw, out nh);
        }

        private static string Explain(PartKind k)
        {
            switch (k)
            {
                case PartKind.Soc: return "The chip goes from 2×2 to 2×1 squares. A smaller chip is also easier to keep away from other hot parts.";
                case PartKind.Radio: return "The radio goes from 2×2 to 1×2 squares and still sits at the top or bottom edge, where room is tight.";
                default: return "The speaker goes from 1×2 to 1×1 squares. That leaves room at the edge for infrared or a wider battery.";
            }
        }

        private static VisualElement ChoiceCard(Shell shell, int i, Design d, bool best)
        {
            var k = Choices[i];
            bool taken = G.S.MiniPicks.Contains((int)k);
            int ow, oh, nw, nh;
            Sizes(k, out ow, out oh, out nw, out nh);
            int cells; double hours; int hot; bool used;
            Effect(k, d, out cells, out hours, out hot, out used);

            var card = new Kit.PicCard(ArtKeys.Part(k, d != null && k == PartKind.Soc ? d.SocTier : d != null && k == PartKind.Radio ? d.RadioTier : 1), Names[i], null, null, false, -1, k == PartKind.Radio ? ArtKeys.RadioC : k == PartKind.Soc ? ArtKeys.Silicon : ArtKeys.Extras);
            card.style.flexGrow = 1; card.style.flexBasis = 0; card.style.minWidth = 0;
            card.Body.pickingMode = PickingMode.Position;
            card.Body.Add(new FootprintGlyph(ow, oh, nw, nh));
            var chips = new VisualElement();
            chips.style.flexDirection = FlexDirection.Row;
            chips.style.flexWrap = Wrap.Wrap;
            chips.style.justifyContent = Justify.Center;
            if (cells > 0)
            {
                chips.Add(Kit.Chip("icons/stat_space", "+" + cells, Theme.Lime));
                chips.Add(Kit.Chip("icons/axis_stamina", Kit.Signed(hours, "0.0") + " h", hours >= 0 ? Theme.Lime : Theme.Red));
            }
            else if (hot > 0) chips.Add(Kit.Chip("icons/stat_heat", "cooler", Theme.Lime));
            else chips.Add(Kit.Chip("icons/stat_space", "+" + (ow * oh - nw * nh)));
            foreach (var c in chips.Children()) c.style.marginRight = c.style.marginTop = 4;
            Kit.Tip(card, () => Explain(k) + (d == null ? "" : !used ? " The " + d.Name + " has none, so nothing changes on it." : cells > 0 ? " Measured on the " + d.Name + " with the part left in place." : " On the " + d.Name + " the free squares do not touch the battery: move parts on the bench to use them."));
            card.Body.Add(chips);
            if (taken) { card.SetTick(true); return card; }
            var b = Kit.ActionButton("Shrink", null, () => Pick(shell, i), best ? Kit.BtnKind.Primary : Kit.BtnKind.Normal);
            b.name = "shrink-" + i;
            b.style.marginTop = Theme.T.Gap;
            card.Body.Add(b);
            return card;
        }

        /// <summary>What the pick does to a design, measured with Bench.Evaluate: battery squares, hours, hot spots cleared.</summary>
        private static void Effect(PartKind k, Design d, out int cells, out double hours, out int hot, out bool used)
        {
            cells = 0; hours = 0; hot = 0; used = false;
            if (d == null) return;
            foreach (var p in d.Parts) if (p.Kind == (int)k) used = true;
            if (!used) return;
            var tc = G.Tech();
            var before = Bench.Evaluate(d, tc);
            var tc2 = tc;
            tc2.MiniPicks = new List<int>(tc.MiniPicks ?? new List<int>());
            if (!tc2.MiniPicks.Contains((int)k)) tc2.MiniPicks.Add((int)k);
            var d2 = d.Clone();
            Bench.Miniaturise(d2, k);   // the same resize Core applies on the pick (keeps edge contact)
            var after = Bench.Evaluate(d2, tc2);
            cells = after.BatteryCells - before.BatteryCells;
            hours = after.Hours - before.Hours;
            hot = before.HotSpots - after.HotSpots;
        }

        private static void Pick(Shell shell, int i)
        {
            if (G == null || !Due) { Close(shell); return; }
            G.PickMiniaturise(Choices[i]);
            Close(shell);
            Sfx.Stamp();
            shell.Toast(Names[i] + " is smaller now", Theme.Lime, "research/assembly_t2", () => shell.Show(ScreenId.Bench));
            Session.Changed();
        }

        /// <summary>The old footprint as an outline, the new one filled in on top.</summary>
        private sealed class FootprintGlyph : Drawn
        {
            private readonly int _ow, _oh, _nw, _nh;
            private const float Cell = 18;

            public FootprintGlyph(int ow, int oh, int nw, int nh)
            {
                _ow = ow; _oh = oh; _nw = nw; _nh = nh;
                style.width = Cell * 2 + 8; style.height = Cell * 2 + 8;
                style.marginTop = 4;
                style.flexShrink = 0;
                style.backgroundColor = Theme.Well;
                Kit.Radius(this, 8);
                pickingMode = PickingMode.Ignore;
            }

            protected override void Draw(Painter2D p, Rect r)
            {
                var o = new Vector2(r.xMin + 4, r.yMin + 4);
                for (int y = 0; y < 2; y++)
                    for (int x = 0; x < 2; x++)
                    {
                        var cell = new Rect(o.x + x * Cell + 1, o.y + y * Cell + 1, Cell - 2, Cell - 2);
                        if (x < _nw && y < _nh) FillRoundRect(p, cell, 4, Theme.Violet);
                        else if (x < _ow && y < _oh) StrokeRoundRect(p, cell, 4, Theme.Lime, 2);
                    }
            }
        }
    }
}
