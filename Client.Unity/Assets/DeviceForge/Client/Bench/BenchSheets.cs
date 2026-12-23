using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.Tutorial;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;
using Axis = DeviceForge.Core.Axis;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// The bench's sheets, one tap behind the pictures: a plain part (what it adds, take it out), why a gauge says what it says,
    /// and the stars. Parts with generations open their line (BenchLine.cs). Each starts with pictures; the full sums and rules are behind the "?".
    /// </summary>
    public sealed partial class BenchScreen
    {
        private static VisualElement Line(Align align = Align.Center)
        {
            var e = new VisualElement();
            e.style.flexDirection = FlexDirection.Row;
            e.style.alignItems = align;
            return e;
        }

        private static VisualElement Wrapped()
        {
            var e = Line();
            e.style.flexWrap = Wrap.Wrap;
            return e;
        }

        private static Kit.StatPill Pill(VisualElement host, string key, string value, string tip, Color? c = null)
        {
            var p = new Kit.StatPill(key, value, () => tip, true);
            p.style.minHeight = 44;
            p.style.marginRight = 8; p.style.marginBottom = 8;
            if (c.HasValue) p.SetColor(c.Value);
            host.Add(p);
            return p;
        }

        // ================================================================ a part

        /// <summary>A part's sheet: what it adds to this phone, where it may lie, take it out. The chip, radio and camera open their line instead.</summary>
        private void OpenPart(int kind)
        {
            if (_d == null || _s == null || _peeking) return;
            var k = (PartKind)kind;
            var line = BenchModel.LineOf(k);
            if (line.HasValue && k != PartKind.Memory && k != PartKind.Storage) { OpenLineSheet(line.Value); return; }
            var body = new VisualElement { name = "part-sheet" };
            VisualElement card = null;
            var top = Line();
            var tile = Kit.PicTile(BenchArt.PartKey(k, _d), Theme.T.CardPic + 24, BenchArt.PartAccent(k));
            tile.style.marginRight = 12;
            top.Add(tile);
            var words = new VisualElement();
            words.style.flexGrow = 1; words.style.flexShrink = 1; words.style.flexBasis = 0;
            words.Add(Kit.Text(BenchModel.PartBlurb[kind], Theme.Fs, Theme.Text));
            words.Add(Kit.Text(BenchModel.PartRule(k) + ".", Theme.FsSmall, Theme.TextDim));
            top.Add(words);
            body.Add(top);
            var facts = Wrapped();
            facts.style.marginTop = 10;
            var bp = _s.Part(kind);
            Pill(facts, "icons/stat_cost", "$" + bp.Cost.ToString("0"), "What it adds to the cost of every phone: " + Kit.BenchMoney(bp.Cost) + ".");
            for (int a = 0; a < 5; a++)
                if (a != (int)Axis.Stamina && bp.Axis[a] >= 0.05) Pill(facts, ArtKeys.Axis(a), "+" + bp.Axis[a].ToString("0.#"), "It adds " + bp.Axis[a].ToString("0.0") + " to " + Defs.AxisNames[a].ToLowerInvariant() + ".", Theme.Lime);
            if (bp.Hours < -0.05) Pill(facts, "icons/axis_stamina", "−" + (-bp.Hours).ToString("0.0") + " h", "It uses battery: " + bp.Draw.ToString("0.00") + " W.", Theme.Warn);
            if (bp.Heat >= 0.05) Pill(facts, "icons/stat_heat", "+" + bp.Heat.ToString("0.0") + " W", "It makes " + bp.Heat.ToString("0.00") + " W of heat.", Theme.Warn);
            Pill(facts, "icons/stat_space", bp.W + "×" + bp.H, "The cells it takes on the board.");
            body.Add(facts);
            if (!_locked)
            {
                var actions = Line();
                actions.style.marginTop = 4;
                bool on = bp.Placed;
                var b = Kit.ActionButton(on ? "Take out" : "Put in", on ? "icons/act_remove" : BenchArt.PartKey(k, _d), () => { Shell.CloseModal(card); if (on) TakeOut(k); else PutIn(k); });
                b.name = on ? "part-out" : "part-in";
                actions.Add(b);
                if (line.HasValue)
                {
                    var better = Kit.ActionButton("Better ones", BenchArt.LineIcon(line.Value), () => { Shell.CloseModal(card); OpenLineSheet(line.Value); });
                    better.name = "part-line";
                    better.style.marginLeft = 8;
                    actions.Add(better);
                }
                body.Add(actions);
            }
            card = Shell.OpenSheet(BenchModel.PartName[kind], body, 680, true);
        }

        // ================================================================ the gauges' pages

        /// <summary>A gauge was tapped: its page, or the Check page for what is left to fix.</summary>
        private void OpenGauge(int i)
        {
            if (_d == null || _s == null || _peeking) return;
            if (i == BenchGauges.Fix) SelectTab(TabCheck); else OpenWhy(i);
        }

        /// <summary>A picture, a plain word, a bar and a figure on a dark well.</summary>
        private static void WhyRow(VisualElement well, string key, string name, float bar, Color c, string value, float marker = -1)
        {
            var row = Line();
            row.style.minHeight = 36;
            row.Add(Kit.Pic(key, 32));
            var n = Kit.Text(name, Theme.FsSmall, Theme.TextDim);
            n.style.width = Layout.Compact ? 96 : 130;
            n.style.flexShrink = 0;
            n.style.marginLeft = 8;
            row.Add(n);
            var b = new Kit.Bar(c, 10, Theme.Raised2);
            b.style.flexGrow = 1;
            b.SetValue(bar);
            if (marker >= 0) b.SetMarker(marker);
            if (bar < 0) b.style.visibility = Visibility.Hidden;
            row.Add(b);
            var v = Kit.Display(value, Theme.FsSmall, Theme.Text, true);
            v.style.width = 64;
            v.style.flexShrink = 0;
            v.style.unityTextAlign = TextAnchor.MiddleRight;
            v.style.whiteSpace = WhiteSpace.NoWrap;
            row.Add(v);
            well.Add(row);
        }

        private void OpenWhy(int gauge)
        {
            if (_s == null) return;
            var b = _s.B;
            var body = new VisualElement();
            var top = Line();
            top.style.marginBottom = 10;
            var well = Kit.Well(10);
            string title, pic, say, value;
            Color color = Theme.Text;
            switch (gauge)
            {
                case BenchGauges.Cost:
                {
                    title = "Cost"; pic = "icons/stat_cost"; value = Kit.BenchMoney(b.UnitCost);
                    double price = _d.PlannedPrice, keep = price - b.UnitCost;
                    say = keep > 0 ? "Of a $" + price.ToString("0") + " phone, $" + keep.ToString("0") + " is left for the shop and you." : "It costs more than its price!";
                    var lines = new List<KeyValuePair<string, double>>(b.CostLines);
                    lines.Sort((x, y) => y.Value.CompareTo(x.Value));
                    double max = Math.Max(0.01, lines.Count > 0 ? lines[0].Value : 1);
                    foreach (var kv in lines)
                    {
                        string p;
                        string n = BenchModel.CostLine(kv.Key, _d, out p);
                        WhyRow(well, p, n, (float)(kv.Value / max), ArtKeys.Money, "$" + kv.Value.ToString("0.0"));
                    }
                    break;
                }
                case BenchGauges.Score:
                {
                    title = "Score"; pic = "icons/stat_score"; value = _s.Score.ToString("0"); color = BenchGauges.ScoreColor(_s.Score);
                    say = "The white line is what other phones at this price have.";
                    string[] names = { "Speed", "Screen", "Battery", "Body", "Extras" };
                    for (int k = 0; k < 5; k++) WhyRow(well, ArtKeys.Axis(k), names[k], (float)_s.R[k] / 2f, Theme.Axis[k], b.Axis[k].ToString("0"), 0.5f);
                    break;
                }
                case BenchGauges.Heat:
                {
                    title = "Heat"; pic = "icons/stat_heat"; value = b.Heat.ToString("0.00") + " W"; color = BenchGauges.HeatColor(b.HeatRatio);
                    say = b.HeatRatio > 1.4 ? "Much too hot. It cannot be sold like this." : b.HeatRatio > 1 ? "Too hot: the chip slows down to cool off." : b.CoolQuiet ? "Nice and cool. That earns a small bonus." : "Fine. A little cooler would earn a bonus.";
                    var bar = new BenchGauges.HeatBar { Ratio = (float)b.HeatRatio };
                    bar.style.height = 26;
                    bar.style.marginBottom = 4;
                    well.Add(bar);
                    for (int k = 0; k < Lines.Count; k++)
                        if (b.LineHeat[k] >= 0.005) WhyRow(well, BenchArt.LineKey((LineId)k, _d.Gen((LineId)k)), Lines.All[k].Name, (float)(b.LineHeat[k] / b.Heat), Theme.Axis[0], b.LineHeat[k].ToString("0.00"));
                    if (b.ExtrasHeat >= 0.005) WhyRow(well, BenchArt.ExtrasIcon, "Extras", (float)(b.ExtrasHeat / b.Heat), Theme.Axis[0], b.ExtrasHeat.ToString("0.00"));
                    double hot = Defs.HotSpotHeat * b.HotSpots;
                    if (b.HotSpots > 0) WhyRow(well, "parts/board_hotspot", "Hot spots", (float)(hot / b.Heat), Theme.Red, hot.ToString("0.00"));
                    break;
                }
                case BenchGauges.Hours:
                {
                    title = "Battery"; pic = BenchArt.LineKey(LineId.Battery, _d.CellsTier); value = b.Hours.ToString("0.0") + " h"; color = b.Hours >= _s.MedianHours ? Theme.Lime : Theme.Warn;
                    say = "Other phones at this price last " + _s.MedianHours.ToString("0.0") + " hours. This is who drinks the battery:";
                    double draw = Math.Max(1e-6, b.Draw), sum = b.ExtrasDraw;
                    for (int k = 0; k < Lines.Count; k++)
                    {
                        sum += b.LineDraw[k];
                        if (b.LineDraw[k] / draw >= 0.005) WhyRow(well, BenchArt.LineKey((LineId)k, _d.Gen((LineId)k)), Lines.All[k].Name, (float)(b.LineDraw[k] / draw), Theme.Axis[2], (100 * b.LineDraw[k] / draw).ToString("0") + "%");
                    }
                    if (b.ExtrasDraw / draw >= 0.005) WhyRow(well, BenchArt.ExtrasIcon, "Extras", (float)(b.ExtrasDraw / draw), Theme.Axis[2], (100 * b.ExtrasDraw / draw).ToString("0") + "%");
                    if (draw - sum > 0.005 * draw) WhyRow(well, "icons/stat_time", "Always on", (float)((draw - sum) / draw), Theme.Axis[2], (100 * (draw - sum) / draw).ToString("0") + "%");
                    if (b.BatteryHotSpot) WhyRow(well, "parts/board_hotspot", "Chip too close", -1, Theme.Red, "−5%");
                    break;
                }
                default:
                {
                    title = "Space"; pic = "icons/stat_space"; value = b.BatteryCells + " cells";
                    say = b.DeadCells > 0 ? "Wasted spots do nothing. Move the parts closer together." : "No spot is wasted. Well packed!";
                    int total = Math.Max(1, b.Cols * b.Rows);
                    WhyRow(well, BenchArt.LineKey(LineId.Battery, _d.CellsTier), "Battery", b.BatteryCells / (float)total, Theme.Blue, b.BatteryCells.ToString());
                    WhyRow(well, BenchArt.LineKey(LineId.Chip, _d.SocTier), "Parts", b.PartCells / (float)total, Theme.Axis[0], b.PartCells.ToString());
                    WhyRow(well, "parts/board_waste", "Wasted", b.DeadCells / (float)total, Theme.Warn, b.DeadCells.ToString());
                    WhyRow(well, "icons/stat_weight", "Weight", (float)(b.Mass / Math.Max(1, 2 * _s.Comfort)), b.Mass > _s.Comfort ? Theme.Warn : Theme.Lime, b.Mass.ToString("0") + " g", 0.5f);
                    break;
                }
            }
            top.Add(Kit.Pic(pic, Theme.T.CardPic));
            var v = Kit.Display(value, Theme.FsTitle, color, true);
            v.style.whiteSpace = WhiteSpace.NoWrap;
            var plate = Kit.Well(8);
            plate.style.marginLeft = 10; plate.style.marginRight = 12;
            plate.style.flexShrink = 0;
            plate.Add(v);
            top.Add(plate);
            var t = Kit.Text(say, Theme.Fs, Theme.Text);
            t.style.flexGrow = 1; t.style.flexShrink = 1; t.style.flexBasis = 0;
            top.Add(t);
            string sums = _gauges.Sums(gauge);
            top.Add(Kit.Why(() => OpenSums(title, sums)));
            body.Add(top);
            body.Add(well);
            Shell.OpenSheet(title, body, 640, true);
            Intro.Show("i_why");
        }

        /// <summary>The whole calculation, for those who want it.</summary>
        private void OpenSums(string title, string text) { Shell.OpenSheet(title + ": the sums", Kit.Text(text, Theme.FsSmall, Theme.Text), 640, true); }

        // ================================================================ the stars

        private void OpenStar()
        {
            if (_d == null || _s == null || _peeking) return;
            var body = new VisualElement();
            var top = Line();
            top.Add(Kit.Pic("icons/star", Theme.T.CardPic));
            var plate = Kit.Well(8);
            plate.style.marginLeft = 10; plate.style.marginRight = 12;
            plate.style.flexShrink = 0;
            plate.Add(Kit.Display(StarRange(), Theme.FsTitle, _s.B.Legal ? Theme.RatingColor(_s.EstMid) : Theme.TextDim, true));
            top.Add(plate);
            var t = Kit.Text(_s.B.Legal || _locked ? "If it came out today, testers would give it about this, out of 10." : "Finish the phone first. Then testers can guess.", Theme.Fs, Theme.Text);
            t.style.flexGrow = 1; t.style.flexShrink = 1; t.style.flexBasis = 0;
            top.Add(t);
            top.Add(Kit.Why(EstimateWhy));
            body.Add(top);

            var who = Line();
            who.style.marginTop = 12;
            who.Add(Kit.Pic(ArtKeys.Band((int)_s.Band), Theme.T.CardPic));
            var price = new Kit.StatPill("icons/stat_price", "$" + _d.PlannedPrice.ToString("0"), PriceWhy, true);
            price.style.minHeight = 44;
            price.style.marginLeft = 10; price.style.marginRight = 10;
            who.Add(price);
            var shown = new HashSet<string>();
            foreach (var m in Rating.MustHaves)
                if (m.Bands[(int)_s.Band] && shown.Count < 3 && shown.Add(m.Name)) who.Add(MustChip(m));
            body.Add(who);
            Shell.OpenSheet("Stars", body, 640, true);
        }
    }
}
