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
    /// The bench's sheets, one tap behind the pictures: a part (its versions, what it adds, the chip's speed), why a gauge says
    /// what it says, the stars, and the build question. Each starts with pictures; the full sums and rules are behind the "?".
    /// </summary>
    public sealed partial class BenchScreen
    {
        /// <summary>Slots of OpenPart after the five part kinds.</summary>
        private const int SlotBattery = 5, SlotDisplay = 6;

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

        /// <summary>A part's sheet: what it adds now, the versions you have invented (tap one to put it in) and the next one.</summary>
        private void OpenPart(int slot)
        {
            if (_d == null || _s == null || _peeking) return;
            var body = new VisualElement();
            VisualElement card = null;
            Action fill = null;
            fill = () => { body.Clear(); FillPart(body, slot, fill, () => Shell.CloseModal(card)); };
            fill();
            string title = slot == SlotBattery ? "Battery" : slot == SlotDisplay ? "Screen" : BenchModel.PartName[slot];
            card = Shell.OpenSheet(title, body, 680, true);
        }

        private void FillPart(VisualElement body, int slot, Action again, Action close)
        {
            int t = slot == (int)PartKind.Soc ? TierChip : slot == (int)PartKind.Radio ? TierRadio : slot == SlotDisplay ? TierDisplay : slot == SlotBattery ? TierCells : -1;
            string key = t >= 0 ? ArtKeys.Tier(TierTracks[t], TierOf(t)) : PartKey(slot);
            var head = new VisualElement();
            body.Add(head);
            FillFacts(head, slot, key);

            if (t >= 0)
            {
                var row = Wrapped();
                row.style.alignItems = Align.Stretch;
                row.style.marginTop = 12;
                var track = TierTracks[t];
                int cur = TierOf(t), max = G.S.Tiers[(int)track], from = Mathf.Max(1, Mathf.Min(cur, max - 4));
                for (int v = from; v <= max; v++)
                {
                    int tier = v;
                    var c = VersionCard(track, tier, () => { if (_locked || tier == TierOf(t)) return; SetTier(t, tier); again(); });
                    c.Selected = tier == cur;
                    if (tier == max && cur < max) Kit.BenchCorner(c, "new", "icons/state_new", 24, true);
                    row.Add(c);
                }
                if (Defs.Tier(track, max + 1) != null)
                {
                    var next = VersionCard(track, max + 1, () => { close(); Shell.Show(ScreenId.Research); });
                    next.SetLock("icons/nav_research", "Invent");
                    row.Add(next);
                }
                body.Add(row);
            }
            if (_locked) return;

            if (slot == (int)PartKind.Soc)
            {
                // slow and cool, or fast and hot
                var speed = Line();
                speed.style.marginTop = 12;
                speed.Add(Kit.Pic("parts/clock_slow", 56));
                var st = new Kit.Stepper((float)(_d.Clock * 100), (float)(Defs.MinClock * 100), (float)(Defs.MaxClock * 100), 5, v => v.ToString("0") + "%", v => { Edit("chip speed", () => _d.Clock = Math.Round(v) / 100.0); FillFacts(head, slot, key); });
                st.name = "chip-speed";
                st.style.marginLeft = 8; st.style.marginRight = 8;
                speed.Add(st);
                speed.Add(Kit.Pic("parts/clock_fast", 56));
                speed.Add(Kit.Why("How fast the chip runs. Faster scores more, but the heat grows with the square of the speed and it uses more battery. The cost stays the same."));
                body.Add(speed);
            }
            var actions = Line();
            actions.style.marginTop = 12;
            if (slot == SlotBattery) actions.Add(Kit.ActionButton("Move it", key, () => { close(); if (!_board.BatteryTool) _board.ToggleBatteryTool(); RefreshBinOnly(); }));
            else if (slot < 5 && _s.Parts[slot].Placed)
                actions.Add(Kit.ActionButton("Take out", "icons/act_remove", () =>
                {
                    close();
                    for (int i = 0; i < _d.Parts.Count; i++) if (_d.Parts[i].Kind == slot) { _board.FlashPart(i); _board.RemoveSelected(); return; }
                }));
            if (actions.childCount > 0) body.Add(actions);
        }

        /// <summary>The part's picture and what it adds to this phone now; filled again after a change.</summary>
        private void FillFacts(VisualElement host, int slot, string key)
        {
            host.Clear();
            var top = Line();
            var tile = Kit.PicTile(key, Theme.T.CardPic + 24, slot == SlotBattery ? ArtKeys.CellsC : slot == SlotDisplay ? ArtKeys.DisplayC : BenchArt.PartAccent((PartKind)slot));
            tile.style.marginRight = 12;
            top.Add(tile);
            var facts = Wrapped();
            facts.style.flexGrow = 1; facts.style.flexShrink = 1; facts.style.flexBasis = 0;
            top.Add(facts);
            string why;
            if (slot == SlotBattery)
            {
                var b = _s.B;
                Pill(facts, "icons/axis_stamina", b.Hours.ToString("0.0") + " h", "How long it lasts.");
                Pill(facts, "parts/cell_tile", b.BatteryCells + " cells", "How much room the battery has on the board.");
                Pill(facts, "icons/stat_cost", "$" + CostOf("Battery").ToString("0"), "What the battery costs in every phone.");
                why = "The battery fills the biggest free rectangle on the board, at least " + Defs.MinBatteryCells + " cells. Every cell a part takes, the battery loses.\n\n" + _gauges.Sums(BenchGauges.Hours);
            }
            else if (slot == SlotDisplay)
            {
                Pill(facts, ArtKeys.Axis((int)Axis.Screen), _s.B.Axis[(int)Axis.Screen].ToString("0"), "How nice the screen is.");
                Pill(facts, "parts/size_screen", _d.Diagonal.ToString("0.0") + "\"", "Its size, corner to corner.");
                Pill(facts, "icons/stat_cost", "$" + CostOf("Display").ToString("0"), "What the screen costs in every phone.");
                why = DiagWhy();
            }
            else
            {
                var bp = _s.Parts[slot];
                Pill(facts, "icons/stat_cost", "$" + bp.Cost.ToString("0"), "What it adds to the cost of every phone: " + Kit.BenchMoney(bp.Cost) + ".");
                for (int k = 0; k < 5; k++)
                    if (k != (int)Axis.Stamina && bp.Axis[k] >= 0.05) Pill(facts, ArtKeys.Axis(k), "+" + bp.Axis[k].ToString("0"), "It adds " + bp.Axis[k].ToString("0.0") + " to " + Defs.AxisNames[k].ToLowerInvariant() + ".", Theme.Lime);
                if (bp.Hours < -0.05) Pill(facts, "icons/axis_stamina", "−" + (-bp.Hours).ToString("0.0") + " h", "It uses battery: " + bp.Draw.ToString("0.00") + " W.", Theme.Warn);
                if (bp.Heat >= 0.05) Pill(facts, "icons/stat_heat", "+" + bp.Heat.ToString("0.0") + " W", "It makes " + bp.Heat.ToString("0.00") + " W of heat.", Theme.Warn);
                Pill(facts, "icons/stat_space", bp.W + "×" + bp.H, "The cells it takes on the board.");
                why = BenchModel.PartBlurb[slot] + "\n" + BenchModel.PartRule[slot] + ".";
                foreach (var i in _s.B.Issues) if (i.Part >= 0 && i.Part < _d.Parts.Count && _d.Parts[i.Part].Kind == slot) why += "\n• " + i.Text + ".";
            }
            facts.Add(Kit.Why(why.Replace("SoC", "chip")));
            host.Add(top);
        }

        private static Kit.PicCard VersionCard(TrackId track, int tier, Action onClick)
        {
            var td = Defs.Tier(track, tier);
            string name = track == TrackId.Cells ? BenchModel.CellName(tier) : td != null ? td.Name : tier.ToString();
            var c = new Kit.PicCard(ArtKeys.Tier(track, tier), name, null, onClick);
            c.style.width = Theme.T.CardPic + 40;
            c.style.marginRight = 8; c.style.marginBottom = 8;
            if (!Layout.Touch && td != null) Kit.BenchTip(c, () => name + ": " + td.Effect + ".");
            return c;
        }

        private double CostOf(string line)
        {
            foreach (var kv in _s.B.CostLines) if (kv.Key == line) return kv.Value * (_s.B.PartsCost > 0 ? _s.B.UnitCost / _s.B.PartsCost : 1);
            return 0;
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
                        string n = BenchModel.CostLine(kv.Key, _d, G.S.Tiers[(int)TrackId.Assembly], out p);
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
                    double parts = 0;
                    for (int k = 0; k < 5; k++)
                    {
                        if (!_s.Parts[k].Placed) continue;
                        parts += _s.Parts[k].Heat;
                        if (_s.Parts[k].Heat >= 0.005) WhyRow(well, PartKey(k), BenchModel.PartName[k], (float)(_s.Parts[k].Heat / b.Heat), Theme.Axis[0], _s.Parts[k].Heat.ToString("0.00"));
                    }
                    double hot = Defs.HotSpotHeat * b.HotSpots, disp = Math.Max(0, b.Heat - parts - hot);
                    WhyRow(well, ArtKeys.Display(_d.DisplayTier), "Screen", (float)(disp / b.Heat), Theme.Axis[0], disp.ToString("0.00"));
                    if (b.HotSpots > 0) WhyRow(well, "parts/board_hotspot", "Hot spots", (float)(hot / b.Heat), Theme.Red, hot.ToString("0.00"));
                    break;
                }
                case BenchGauges.Hours:
                {
                    title = "Battery"; pic = ArtKeys.Cells(_d.CellsTier); value = b.Hours.ToString("0.0") + " h"; color = b.Hours >= _s.MedianHours ? Theme.Lime : Theme.Warn;
                    say = "Other phones at this price last " + _s.MedianHours.ToString("0.0") + " hours. This is who drinks the battery:";
                    double parts = 0, draw = Math.Max(1e-6, b.Draw), rest = Defs.BaseDraw * 0.98;
                    for (int k = 0; k < 5; k++)
                    {
                        if (!_s.Parts[k].Placed) continue;
                        parts += _s.Parts[k].Draw;
                        WhyRow(well, PartKey(k), BenchModel.PartName[k], (float)(_s.Parts[k].Draw / draw), Theme.Axis[2], (100 * _s.Parts[k].Draw / draw).ToString("0") + "%");
                    }
                    double disp = Math.Max(0, b.Draw - parts - rest);
                    WhyRow(well, ArtKeys.Display(_d.DisplayTier), "Screen", (float)(disp / draw), Theme.Axis[2], (100 * disp / draw).ToString("0") + "%");
                    if (b.BatteryHotSpot) WhyRow(well, "parts/board_hotspot", "Chip too close", -1, Theme.Red, "−5%");
                    break;
                }
                default:
                {
                    title = "Space"; pic = "icons/stat_space"; value = b.BatteryCells + " cells";
                    say = b.DeadCells > 0 ? "Wasted spots do nothing. Move the parts closer together." : "No spot is wasted. Well packed!";
                    int total = Math.Max(1, b.Cols * b.Rows);
                    WhyRow(well, ArtKeys.Cells(_d.CellsTier), "Battery", b.BatteryCells / (float)total, Theme.Blue, b.BatteryCells.ToString());
                    WhyRow(well, ArtKeys.Soc(_d.SocTier), "Parts", b.PartCells / (float)total, Theme.Axis[0], b.PartCells.ToString());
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

        // ================================================================ the build question

        /// <summary>The phone, what building the first one costs, and one amber button.</summary>
        private void OpenBuild()
        {
            var body = Line();
            body.Add(BenchArt.Phone(_d, Mathf.Max(130, Theme.T.Hero * 0.8f)));
            var right = new VisualElement();
            right.style.flexGrow = 1; right.style.flexShrink = 1; right.style.flexBasis = 0;
            right.style.marginLeft = 16;
            var facts = Wrapped();
            Pill(facts, "icons/cash", Game.Money(_s.Tooling), ToolingWhy());
            Pill(facts, "icons/stat_time", _s.ProtoWeeks + " wk", "Ready around " + Game.DateString(G.S.Week + _s.ProtoWeeks) + ".");
            Pill(facts, "icons/star", StarRange(), EstimateWhy(), Theme.RatingColor(_s.EstMid));
            Pill(facts, "icons/stat_cost", "$" + _s.B.UnitCost.ToString("0"), "What each phone costs to make.");
            right.Add(facts);
            var note = Line();
            note.Add(Kit.Pic("icons/state_lock", 28));
            var l = Kit.Text("After this it cannot be changed.", Theme.FsSmall, Theme.TextDim);
            l.style.marginLeft = 6;
            l.style.flexShrink = 1;
            note.Add(l);
            right.Add(note);
            body.Add(right);
            VisualElement card = null;
            var yes = new SheetAction("Build it", () => { Shell.CloseModal(card); BuildNow(); }, Kit.BtnKind.Primary);
            card = Shell.OpenSheet(_d.Name, body, 640, true, yes);
            yes.Button.name = "build-commit";
        }
    }
}
