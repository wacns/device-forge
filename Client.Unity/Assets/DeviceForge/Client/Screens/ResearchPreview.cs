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
    /// The hover preview strip (§6.3 "Hover preview"): the hovered tier's name, effect, date, gate and
    /// cost on the left; on the right, what it does to the selected bench design, computed with
    /// Bench.Evaluate on a clone (Score index vs the band medians, unit cost, heat, stamina, cells).
    /// </summary>
    public sealed class ResearchPreviewPanel : VisualElement
    {
        private sealed class StatBlock
        {
            public VisualElement Root;
            public Label Caps, Value, Sub;
            public Func<string> Tip;
        }

        private readonly Label _tierCaps, _tierName, _effect, _gate, _pip;
        private readonly VisualElement _chips, _designChips, _axisRow;
        private readonly Label _rightCaps, _warn;
        private readonly StatBlock[] _stats = new StatBlock[5];
        private readonly VisualElement _left;
        private readonly Button _start;

        /// <summary>The panel's Start (Touch, and Mouse as an extra: LAYOUT §4.3). The screen starts the project.</summary>
        public Action<TrackId, int> OnStart;
        public TrackId? ShownTrack { get { return _track; } }
        public int ShownTier { get { return _tier; } }

        private TrackId? _track;
        private int _tier;
        private ResearchModel.Preview _p;
        private Design _design;
        private string _designKey = "";

        private static Game G { get { return Session.G; } }

        public ResearchPreviewPanel()
        {
            AddToClassList("df-card");
            Kit.Pad(this, Layout.Wide ? 16 : Theme.T.CardPad);
            Kit.Radius(this, Theme.T.Radius);
            style.flexDirection = FlexDirection.Row;
            if (Layout.Wide) style.height = 180;
            else style.minHeight = 150;
            style.flexShrink = 0;

            _left = new VisualElement();
            _left.style.width = Layout.Wide ? 470 : 380;
            _left.style.flexShrink = 0;
            // the tier's name with the Start button beside it (it adds no height)
            var nameRow = new VisualElement();
            nameRow.style.flexDirection = FlexDirection.Row;
            nameRow.style.alignItems = Align.Center;
            nameRow.style.flexShrink = 0;   // long text below never squeezes the name
            var nameCol = new VisualElement();
            nameCol.style.flexGrow = 1; nameCol.style.flexShrink = 1; nameCol.style.minWidth = 0;
            _tierCaps = Kit.Caps("");
            nameCol.Add(_tierCaps);
            _tierName = Kit.Display("", 22, Theme.Text, true);
            _tierName.style.marginTop = 2;
            nameCol.Add(_tierName);
            nameRow.Add(nameCol);
            _start = Kit.Button("Start", () => { if (_track.HasValue) OnStart?.Invoke(_track.Value, _tier); }, Kit.BtnKind.Primary, true);
            _start.name = "preview-start";
            _start.style.flexShrink = 0;
            _start.style.marginLeft = 8;
            _start.style.display = DisplayStyle.None;
            nameRow.Add(_start);
            _left.Add(nameRow);
            _effect = Kit.Text("", Theme.FsSmall, Theme.Text);
            _effect.style.marginTop = 4;
            _left.Add(_effect);
            _chips = new VisualElement();
            _chips.style.flexDirection = FlexDirection.Row;
            _chips.style.flexWrap = Wrap.Wrap;
            _chips.style.marginTop = 6;
            _left.Add(_chips);
            _gate = Kit.Text("", Theme.FsTiny, Theme.TextDim);
            _gate.style.marginTop = 2;
            _left.Add(_gate);
            _pip = Kit.Text("", Theme.FsSmall, Theme.Amber);
            _pip.style.marginTop = 6;
            _left.Add(_pip);
            Add(_left);

            var div = Kit.Divider(true);
            div.style.marginLeft = div.style.marginRight = Layout.Wide ? 20 : 14;
            Add(div);

            var right = new VisualElement();
            right.style.flexGrow = 1;
            var head = new VisualElement();
            head.style.flexDirection = FlexDirection.Row;
            head.style.alignItems = Align.Center;
            _rightCaps = Kit.Caps("");
            head.Add(_rightCaps);
            head.Add(Kit.Spacer());
            _designChips = new VisualElement();
            _designChips.style.flexDirection = FlexDirection.Row;
            head.Add(_designChips);
            right.Add(head);

            var statRow = new VisualElement();
            statRow.style.flexDirection = FlexDirection.Row;
            statRow.style.marginTop = 10;
            string[] caps = { "Score index", "Unit cost", "Heat", "Stamina", "Battery" };
            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                var sb = new StatBlock();
                sb.Root = new VisualElement();
                sb.Root.style.flexGrow = 1;
                sb.Root.style.flexBasis = 0;
                sb.Root.style.paddingLeft = i == 0 ? 0 : Layout.Wide ? 14 : 10;
                sb.Root.style.minWidth = 0;
                if (i > 0) { sb.Root.style.borderLeftWidth = 1; sb.Root.style.borderLeftColor = Theme.Hairline; }
                sb.Caps = Kit.Caps(caps[i]);
                sb.Root.Add(sb.Caps);
                sb.Value = Kit.Display("", 24, Theme.Text, true);
                sb.Value.style.marginTop = 2;
                sb.Root.Add(sb.Value);
                sb.Sub = Kit.Text("", Theme.FsTiny, Theme.TextDim);
                sb.Root.Add(sb.Sub);
                Kit.Tip(sb.Root, () => StatTip(idx));
                _stats[i] = sb;
                statRow.Add(sb.Root);
            }
            right.Add(statRow);

            _axisRow = new VisualElement();
            _axisRow.style.flexDirection = FlexDirection.Row;
            _axisRow.style.alignItems = Align.Center;
            _axisRow.style.marginTop = 8;
            right.Add(_axisRow);
            _warn = Kit.Text("", Theme.FsTiny, Theme.Red);
            _warn.style.marginTop = 4;
            right.Add(_warn);
            Add(right);
        }

        /// <summary>Shows a tier (or the idle summary when track is null) and recomputes the preview.</summary>
        public void Show(TrackId? track, int tier)
        {
            bool changed = track != _track || tier != _tier;
            _track = track;
            _tier = tier;
            Refresh();
            if (changed && track.HasValue) Tween.FadeIn(this, 0.12f);
        }

        public void Refresh()
        {
            if (G == null) return;
            _design = ResearchModel.PreviewDesign(G);
            RefreshDesignChips();
            if (_track.HasValue) ShowTier(_track.Value, _tier);
            else ShowIdle();
        }

        // ---------------------------------------------------------------- left side

        private void ShowIdle()
        {
            _p = null;
            _start.style.display = DisplayStyle.None;
            _tierCaps.text = Layout.Touch ? "PREVIEW" : "HOVER PREVIEW";
            _tierCaps.style.color = Theme.TextDim;
            _tierName.text = Layout.Touch ? "Tap a tier to see what it buys" : "Hover a tier to see what it buys";
            _tierName.style.color = Theme.Text;
            _effect.text = _design != null
                ? "The numbers on the right come from the same bench model as the Bench, run on the " + _design.Name + " with that tier fitted."
                : "Design a device on the Bench first; every tier then previews its effect on it.";
            _chips.Clear();
            _gate.text = "Bright tiles can start now. Owned tiles are filled in their track's colour.";
            if (Layout.Touch) _gate.text = "Bright tiles can start now: tap one, then Start. Owned tiles are filled in their track's colour.";
            _pip.text = PipLine();
            bool pip = !string.IsNullOrEmpty(_pip.text);
            _pip.style.display = pip ? DisplayStyle.Flex : DisplayStyle.None;
            _gate.style.display = pip ? DisplayStyle.None : DisplayStyle.Flex;   // the panel is 164 px tall: Pip's line takes the hint's place
            ShowDesignOnly();
        }

        /// <summary>The guided first hour, step 8 (§12.3): point at Li-ion until it is started.</summary>
        private string PipLine()
        {
            if (G == null) return "";
            if (G.S.Tiers[(int)TrackId.Cells] >= 2 || G.InProgress(TrackId.Cells)) return "";
            string why;
            if (!G.NextTierAvailable(TrackId.Cells, out why)) return "";
            return "Pip: \"Research raises the ceiling. You still build to it.\" " + (Layout.Touch ? "Tap Li-ion, then Start." : "Hover Li-ion, then start it.");
        }

        private void ShowTier(TrackId t, int tier)
        {
            var td = Defs.Tier(t, tier);
            if (td == null) { ShowIdle(); return; }
            var tc = ResearchModel.TrackColor(t);
            var def = Defs.Track(t);
            _tierCaps.text = ("T" + tier + " of " + def.Tiers + " · " + def.Name).ToUpperInvariant();
            _tierCaps.style.color = tc;
            _tierName.text = td.Name;
            _tierName.style.color = Theme.Text;
            _effect.text = td.Effect;
            _pip.style.display = DisplayStyle.None;
            _gate.style.display = DisplayStyle.Flex;

            _chips.Clear();
            int owned = G.S.Tiers[(int)t];
            bool isOwned = tier <= owned;
            var dateChip = Kit.Chip(td.Year <= G.Year ? "Dated " + td.Year : "Available " + td.Year, td.Year <= G.Year ? Theme.TextDim : Theme.Warn);
            Kit.Tip(dateChip, () => "Date gate: a tier can be started from week 1 of its year. " + td.Name + " opens in " + td.Year + ".");
            AddChip(dateChip);
            if (td.Rp > 0)
            {
                var rpChip = Kit.Chip(td.Rp + " RP", Theme.Teal);
                Kit.Tip(rpChip, () => RpTip(td));
                AddChip(rpChip);
                double cash = G.ResearchCash(t, tier);
                double sur = G.Surcharge(t) - 1;
                var cashChip = Kit.Chip(Game.Money(cash) + (sur > 0.0005 ? " incl. +" + (sur * 100).ToString("0") + "%" : ""), isOwned ? Theme.TextDim : Theme.Amber);
                Kit.Tip(cashChip, () => CashTip(t, td));
                AddChip(cashChip);
            }
            _gate.text = GateLine(t, td);
            _gate.style.color = isOwned ? Theme.Lime : Theme.TextDim;
            bool can = ResearchModel.Startable(G, t, tier);
            double startCash = G.ResearchCash(t, tier);
            _start.style.display = can ? DisplayStyle.Flex : DisplayStyle.None;
            _start.text = "Start · " + ResearchModel.CompactMoney(startCash);
            _start.SetEnabled(G.CanSpend(startCash));
            ShowDelta(t, tier);
        }

        private void AddChip(VisualElement c)
        {
            c.style.marginRight = 6;
            c.style.marginBottom = 4;
            _chips.Add(c);
        }

        private string RpTip(TierDef td)
        {
            var sim = ResearchModel.Simulate(G, (int)td.Track, td.Tier);
            int eta = sim.Eta[sim.Eta.Length - 1];
            string s = td.Rp + " RP: base cost for tier " + td.Tier + " × the era multiplier. It takes at least 3 weeks (a bay takes at most a third of it a week).";
            if (ResearchModel.FreeBay(G) >= 0 && G.S.Tiers[(int)td.Track] + 1 == td.Tier && !G.InProgress(td.Track))
                s += eta > 0 ? " Started now at Normal priority: about " + ResearchModel.Weeks(eta) + "." : " At today's RP it would not finish.";
            return s;
        }

        private string CashTip(TrackId t, TierDef td)
        {
            double sur = G.Surcharge(t) - 1;
            string s = "Paid in full when the project starts. Base " + Game.Money(td.Cash) + " = K × RP^1.5 × 2% a year.";
            if (sur > 0.0005) s += " Plus a " + (sur * 100).ToString("0") + "% focus surcharge: " + ResearchModel.SurchargeLine(G, t);
            else s += " No focus surcharge on " + Defs.Track(t).Name + " right now.";
            return s;
        }

        internal static string GateLine(TrackId t, TierDef td)
        {
            int owned = G.S.Tiers[(int)t];
            if (td.Tier <= owned) return td.Tier == 1 ? "Starting tech: known from day one." : "Researched. Your designs can use it now.";
            int bay = ResearchModel.BayOf(G, t);
            if (bay >= 0 && G.S.Bays[bay].Tier == td.Tier)
            {
                var b = G.S.Bays[bay];
                return "In progress in Bay " + (bay + 1) + ": " + b.RpDone.ToString("0") + " of " + td.Rp + " RP.";
            }
            var parts = new List<string>();
            if (td.Tier > owned + 1) parts.Add("Needs " + Defs.Tier(t, td.Tier - 1).Name + " first");
            if (td.Year > G.Year) parts.Add("available " + td.Year);
            if (td.MasteryUnits > 0)
            {
                long have = G.UnitsWithTier(t, td.Tier - 1);
                string prev = Defs.Tier(t, td.Tier - 1).Name;
                parts.Add(have >= td.MasteryUnits ? "mastery met (" + Game.Units(have) + " shipped with " + prev + ")"
                    : "ship " + Game.Units(td.MasteryUnits) + " units with " + prev + ": " + Game.Units(have) + " so far");
            }
            if (parts.Count == 0)
            {
                if (ResearchModel.FreeBay(G) < 0) return "Ready to start, but every bay is busy.";
                return G.CanSpend(G.ResearchCash(t, td.Tier)) ? (Layout.Touch ? "Ready to start: press Start." : "Ready to start: click the tile or press Start.") : "Ready, but not enough cash above the overdraft floor.";
            }
            string line = string.Join(", ", parts) + ".";
            return char.ToUpperInvariant(line[0]) + line.Substring(1);
        }

        // ---------------------------------------------------------------- right side

        private void ShowDesignOnly()
        {
            _axisRow.Clear();
            _warn.text = "";
            if (_design == null)
            {
                _rightCaps.text = "NO DESIGN";
                foreach (var s in _stats) { s.Value.text = "—"; s.Sub.text = ""; s.Value.style.color = Theme.TextFaint; }
                return;
            }
            var tc = G.Tech();
            var b = Bench.Evaluate(_design, tc);
            Band band;
            double score = ResearchModel.Score(G, _design, b, out band);
            _p = new ResearchModel.Preview { Design = _design, Before = b, After = b, ScoreBefore = score, ScoreAfter = score, Band = band, FromName = "" };
            _rightCaps.text = (_design.Name + " today · " + Defs.BandNames[(int)band] + " band").ToUpperInvariant();
            SetStat(0, score.ToString("0.0"), "100 = band median", Theme.Text);
            SetStat(1, "$" + b.UnitCost.ToString("0.00"), "per unit", Theme.Text);
            SetStat(2, b.Heat.ToString("0.00") + " W", "cooling " + b.Cooling.ToString("0.00") + " W", b.Heat > b.Cooling ? Theme.Warn : Theme.Text);
            SetStat(3, b.Hours.ToString("0.0") + " h", b.Wh.ToString("0.0") + " Wh at " + b.Draw.ToString("0.00") + " W", Theme.Text);
            SetStat(4, b.BatteryCells + " cells", Defs.ChemistryName(_design.CellsTier), Theme.Text);
        }

        private void ShowDelta(TrackId t, int tier)
        {
            _axisRow.Clear();
            _warn.text = "";
            if (_design == null) { ShowDesignOnly(); return; }
            _p = ResearchModel.Compute(G, _design, t, tier);
            var p = _p;
            var td = Defs.Tier(t, tier);
            bool same = p.FromName == td.Name;
            _rightCaps.text = (same ? _design.Name + " already uses " + td.Name : _design.Name + " with " + td.Name + " (vs " + p.FromName + " today)").ToUpperInvariant();

            double ds = p.ScoreAfter - p.ScoreBefore;
            double dc = p.After.UnitCost - p.Before.UnitCost;
            double dh = p.After.Heat - p.Before.Heat;
            double dt = p.After.Hours - p.Before.Hours;
            int dcell = p.After.BatteryCells - p.Before.BatteryCells;
            SetStat(0, Delta(ds, "0.0", ""), p.ScoreBefore.ToString("0.0") + " → " + p.ScoreAfter.ToString("0.0"), Good(ds, 0.05));
            SetStat(1, Delta(dc, "0.00", "$"), "$" + p.Before.UnitCost.ToString("0.00") + " → $" + p.After.UnitCost.ToString("0.00"), Good(-dc, 0.005));
            SetStat(2, Delta(dh, "0.00", "") + " W", p.Before.Heat.ToString("0.00") + " → " + p.After.Heat.ToString("0.00") + " W", Good(-dh, 0.005));
            SetStat(3, Delta(dt, "0.0", "") + " h", p.Before.Hours.ToString("0.0") + " → " + p.After.Hours.ToString("0.0") + " h", Good(dt, 0.05));
            SetStat(4, (dcell == 0 ? "±0" : (dcell > 0 ? "+" : "−") + Math.Abs(dcell)) + " cells", p.Before.BatteryCells + " → " + p.After.BatteryCells + " cells", Good(dcell, 0.5));

            if (p.NoBoardEffect)
            {
                var l = Kit.Text("Assembly changes what you can build (size limits, keypads, miniaturising), not this design as it stands.", Theme.FsTiny, Theme.TextDim);
                _axisRow.Add(l);
            }
            else
            {
                bool any = false;
                for (int k = 0; k < 5; k++)
                {
                    double d = p.After.Axis[k] - p.Before.Axis[k];
                    if (Math.Abs(d) < 0.05) continue;
                    any = true;
                    var chip = Kit.Chip(Defs.AxisNames[k] + " " + Kit.Signed(d, "0.0"), Theme.Axis[k]);
                    chip.style.marginRight = 6;
                    int kk = k;
                    Kit.Tip(chip, () => Defs.AxisNames[kk] + " points: " + p.Before.Axis[kk].ToString("0.0") + " → " + p.After.Axis[kk].ToString("0.0") + ". The Score index weighs each axis against the " + Defs.BandNames[(int)p.Band] + " band median.");
                    _axisRow.Add(chip);
                }
                if (!any) _axisRow.Add(Kit.Text(same ? "This is the tier the design already uses." : "No axis changes on this design.", Theme.FsTiny, Theme.TextDim));
            }

            var warns = new List<string>();
            if (p.Before.Legal && !p.After.Legal) foreach (var i in p.After.Issues) if (i.Severity == Severity.Hard) warns.Add(i.Text);
            if (p.After.ThrottleFactor < p.Before.ThrottleFactor - 0.001) warns.Add("Would run hot: throttles to " + (p.After.ThrottleFactor * 100).ToString("0") + "%");
            _warn.text = warns.Count > 0 ? string.Join(" · ", warns) : "";
        }

        private static string Delta(double v, string fmt, string prefix)
        {
            double lim = fmt == "0.0" ? 0.05 : 0.005;
            if (Math.Abs(v) < lim) return "±" + prefix + 0.ToString(fmt);
            return (v >= 0 ? "+" : "−") + prefix + Math.Abs(v).ToString(fmt);
        }

        private static Color Good(double v, double eps)
        {
            if (v > eps) return Theme.Lime;
            if (v < -eps) return Theme.Red;
            return Theme.TextDim;
        }

        private void SetStat(int i, string value, string sub, Color c)
        {
            _stats[i].Value.text = value;
            _stats[i].Value.style.color = c;
            _stats[i].Sub.text = sub;
        }

        private string StatTip(int i)
        {
            var p = _p;
            if (p == null || G == null) return "";
            bool delta = _track.HasValue;
            switch (i)
            {
                case 0: return "Score index = 100 × Σ weight × min(2, axis / median) for the " + Defs.BandNames[(int)p.Band] + " band at the design's planned price ($" + p.Design.PlannedPrice.ToString("0") + "). 100 means at the band median on what that band values."
                        + (delta ? " Change: " + Kit.Signed(p.ScoreAfter - p.ScoreBefore, "0.0") + "." : "");
                case 1: return "Unit cost from the bench: parts, assembly and the contract maker's 12% markup. New tiers cost more at first and get cheaper every year after their date."
                        + (delta ? " $" + p.Before.UnitCost.ToString("0.00") + " → $" + p.After.UnitCost.ToString("0.00") + "." : "");
                case 2: return "Heat the shell must shed. Cooling here is " + p.After.Cooling.ToString("0.00") + " W; above it the device throttles, above 140% it cannot ship.";
                case 3: return "Stamina hours = battery Wh / draw. " + p.After.Wh.ToString("0.0") + " Wh at " + p.After.Draw.ToString("0.00") + " W. STAMINA scores 4 points per hour.";
                default: return "Battery cells: the free rectangle the battery fills on the board. Cells tiers raise Wh per cell; miniaturising parts frees cells.";
            }
        }

        // ---------------------------------------------------------------- design picker

        private void RefreshDesignChips()
        {
            if (G == null) return;
            var list = new List<Design>();
            for (int i = G.S.Designs.Count - 1; i >= 0 && list.Count < 4; i--) if (G.S.Designs[i].Owner < 0) list.Add(G.S.Designs[i]);
            list.Reverse();
            string key = (_design != null ? _design.Id : -1) + ":";
            foreach (var d in list) key += d.Id + d.Name + ",";
            if (key == _designKey) return;
            _designKey = key;
            _designChips.Clear();
            if (list.Count <= 1) return;
            var lab = Kit.Text("Preview on", Theme.FsTiny, Theme.TextFaint);
            lab.style.marginRight = 8;
            _designChips.Add(lab);
            foreach (var d in list)
            {
                var id = d.Id;
                bool on = _design != null && _design.Id == id;
                var chip = Kit.Chip(d.Name, on ? Theme.Amber : Theme.TextDim, on);
                chip.style.marginLeft = 4;
                Kit.Click(chip, () => { Session.SelectedDesignId = id; Refresh(); });
                if (Layout.Touch || !Layout.Wide) { chip.style.minHeight = Theme.T.MinTarget; chip.style.marginTop = chip.style.marginBottom = -9; }
                Kit.Tip(chip, () => on ? "Previews run on this design (the Bench's current design)." : "Preview on " + d.Name + " instead. This also selects it on the Bench.");
                _designChips.Add(chip);
            }
        }
    }
}
