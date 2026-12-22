using System;
using System.Collections.Generic;
using System.Text;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;
using Axis = DeviceForge.Core.Axis;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// The gauges (docs/VISUAL.md §3.2): six dark wells of a picture and a figure: cost, score, heat, battery hours, space
    /// and what is left to fix. No captions; a tap opens the well's own page (BenchSheets.cs), which starts with pictures and
    /// has the full sums behind its "?". Every figure rides a spring (§14.5). On tablets and desktops each well also has its
    /// bar, and the score its five axes. Marks: a light tick where the design was when it was opened, an amber notch where a
    /// suggestion lands.
    /// </summary>
    public sealed class BenchGauges : VisualElement
    {
        public const int Cost = 0, Score = 1, Heat = 2, Hours = 3, Space = 4, Fix = 5;

        private BenchSnap _s;
        private readonly bool _tall;
        private readonly List<Kit.BenchSpring> _springs = new List<Kit.BenchSpring>();
        private readonly Kit.BenchSpring _cost = new Kit.BenchSpring(), _score = new Kit.BenchSpring(), _heat = new Kit.BenchSpring(), _ratio = new Kit.BenchSpring(),
            _hours = new Kit.BenchSpring(), _bat = new Kit.BenchSpring();
        private readonly Kit.BenchSpring[] _axis = { new Kit.BenchSpring(), new Kit.BenchSpring(), new Kit.BenchSpring(), new Kit.BenchSpring(), new Kit.BenchSpring() };
        private readonly VisualElement[] _well = new VisualElement[6];
        private readonly Picture[] _pic = new Picture[6];
        private readonly Label[] _value = new Label[6];
        private readonly BenchTicks[] _ticks = new BenchTicks[5];
        private readonly Kit.Bar _heatBar, _hoursBar;
        private readonly CostBar _costBar;
        private readonly SpaceBar _spaceBar;
        private readonly Kit.Bar[] _axisBar = new Kit.Bar[5];
        private BenchMarks _open, _target;
        private bool _first = true;
        private int _lastHeatZone = -1;

        private static readonly string[] Pics = { "icons/stat_cost", "icons/stat_score", "icons/stat_heat", "icons/axis_stamina", "icons/stat_space", "icons/state_ok" };
        private static readonly string[] Tips =
        {
            "What one phone costs to make.", "How good it is. 100 is as good as the others at this price.", "Heat. Past the white line the chip slows down.",
            "Hours of battery.", "Battery cells on the board.", "What is left to fix.",
        };

        /// <summary>tall: tablets and desktops, with a bar under every figure. onTap gets the well's index.</summary>
        public BenchGauges(bool tall, bool narrow, Action<int> onTap)
        {
            _tall = tall;
            style.flexDirection = FlexDirection.Row;
            style.flexShrink = 0;
            style.height = tall ? 60 : 44;
            _springs.Add(_cost); _springs.Add(_score); _springs.AddRange(_axis); _springs.Add(_heat); _springs.Add(_ratio); _springs.Add(_hours); _springs.Add(_bat);
            for (int i = 0; i < 6; i++)
            {
                int idx = i;
                var w = Kit.Well(0);
                w.name = "gauge-" + i;
                w.style.flexDirection = FlexDirection.Row;
                w.style.alignItems = Align.Center;
                w.style.justifyContent = tall ? Justify.FlexStart : Justify.Center;
                w.style.flexGrow = i == Fix ? 0.5f : tall && i == Score ? 2.4f : 1;
                w.style.flexShrink = 1;
                w.style.flexBasis = tall ? new StyleLength(0f) : new StyleLength(StyleKeyword.Auto);
                w.style.minWidth = 44;
                w.style.paddingLeft = w.style.paddingRight = tall ? 10 : narrow ? 3 : 6;
                Kit.Radius(w, Theme.T.RadiusCtl);
                if (i > 0) w.style.marginLeft = narrow ? 4 : 6;
                _pic[i] = Kit.Pic(Pics[i], tall ? 32 : narrow ? 22 : 26);
                w.Add(_pic[i]);
                var col = new VisualElement { pickingMode = PickingMode.Ignore };
                col.style.marginLeft = i == Fix ? 2 : 6;
                col.style.flexShrink = 1;
                col.style.minWidth = 0;
                if (tall && i != Fix) { col.style.flexGrow = 1; col.style.flexBasis = 0; }
                w.Add(col);
                bool barOnly = i == Heat && !tall;
                _value[i] = Kit.Display("", tall ? Theme.Fs : Theme.FsSmall, Theme.Text, true);
                _value[i].style.fontSize = tall ? Theme.T.FsBig : Theme.T.FsFigure;
                _value[i].style.whiteSpace = WhiteSpace.NoWrap;
                _value[i].pickingMode = PickingMode.Ignore;
                if (barOnly) _value[i].style.display = DisplayStyle.None;
                col.Add(_value[i]);

                VisualElement bar = null;
                if (i == Heat)
                {
                    _heatBar = new Kit.Bar(Theme.Lime, tall ? 8 : 12, Theme.Raised2);
                    _heatBar.SetMarker(1f / HeatMax);
                    bar = _heatBar;
                    if (barOnly) { bar.style.width = narrow ? 42 : 64; }
                }
                else if (tall && i == Cost) bar = _costBar = new CostBar();
                else if (tall && i == Hours) { _hoursBar = new Kit.Bar(Theme.Blue, 8, Theme.Raised2); _hoursBar.SetMarker(0.5f); bar = _hoursBar; }
                else if (tall && i == Space) bar = _spaceBar = new SpaceBar();
                if (bar != null) { bar.style.height = barOnly ? 12 : 8; bar.pickingMode = PickingMode.Ignore; col.Add(bar); }
                if (tall && i == Score) AddAxes(w, col);
                if (i < 5)
                {
                    _ticks[i] = new BenchTicks(true);
                    _ticks[i].style.left = _ticks[i].style.right = 8;
                    _ticks[i].style.bottom = 1; _ticks[i].style.height = 7;
                    w.Add(_ticks[i]);
                }
                Kit.Click(w, () => onTap?.Invoke(idx));
                Kit.BenchTip(w, () => Tips[idx]);
                _well[i] = w;
                Add(w);
            }
        }

        private const float HeatMax = 1.6f;

        /// <summary>The five axes beside the score: a picture over a small bar; the white line is what the others have.</summary>
        private void AddAxes(VisualElement well, VisualElement figure)
        {
            figure.style.flexGrow = 0;
            figure.style.flexBasis = StyleKeyword.Auto;
            figure.style.minWidth = 44;
            for (int k = 0; k < 5; k++)
            {
                var a = new VisualElement { pickingMode = PickingMode.Ignore };
                a.style.flexGrow = 1; a.style.flexBasis = 0; a.style.minWidth = 0;
                a.style.marginLeft = 8;
                a.style.alignItems = Align.Center;
                a.Add(Kit.Pic(ArtKeys.Axis(k), 24));
                _axisBar[k] = new Kit.Bar(Theme.Axis[k], 6, Theme.Raised2);
                _axisBar[k].style.alignSelf = Align.Stretch;
                _axisBar[k].style.marginTop = 3;
                _axisBar[k].SetMarker(0.5f);
                a.Add(_axisBar[k]);
                well.Add(a);
            }
        }

        /// <summary>A gauge's well (0 cost ... 5 to fix).</summary>
        public VisualElement WellAt(int i) { return _well[Mathf.Clamp(i, 0, 5)]; }

        // ---------------------------------------------------------------- data in

        public void Set(BenchSnap s)
        {
            _s = s;
            var b = s.B;
            _cost.Target = (float)b.UnitCost;
            _score.Target = (float)s.Score;
            for (int k = 0; k < 5; k++) _axis[k].Target = (float)b.Axis[k];
            _heat.Target = (float)b.Heat;
            _ratio.Target = (float)b.HeatRatio;
            _hours.Target = (float)b.Hours;
            _bat.Target = b.BatteryCells;
            if (_first)
            {
                foreach (var sp in _springs) sp.Snap(sp.Target);
                _first = false;
            }
            _costBar?.Set(b.CostLines);
            _spaceBar?.Set(b.BatteryCells, b.PartCells, b.DeadCells, b.Cols * b.Rows);
            double ratio = b.HeatRatio;
            int zone = ratio > 1.4 ? 3 : ratio > 1 ? 2 : b.CoolQuiet ? 0 : 1;
            if (_lastHeatZone >= 0 && zone != _lastHeatZone) Sfx.Tick(zone > _lastHeatZone ? 0.8f : 1.3f);
            _lastHeatZone = zone;

            int hard = 0, soft = 0;
            foreach (var i in b.Issues) { if (i.Severity == Severity.Hard) hard++; else if (i.Severity == Severity.Soft) soft++; }
            _pic[Fix].Key = hard > 0 ? "icons/state_bad" : soft > 0 ? "icons/state_warn" : "icons/state_ok";
            _value[Fix].text = hard + soft > 0 ? (hard > 0 ? hard : soft).ToString() : "";
            _value[Fix].style.display = hard + soft > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            _value[Fix].style.color = hard > 0 ? Theme.Red : Theme.Warn;
            _pic[Heat].Key = b.HotSpots > 0 && ratio <= 1 ? "parts/board_hotspot" : "icons/stat_heat";
            Paint();
        }

        /// <summary>
        /// Marks on every gauge: a light tick where the design was when it was opened (open) and an amber notch where a
        /// suggestion lands (target). Null = none.
        /// </summary>
        public void SetMarks(BenchMarks open, BenchMarks target)
        {
            if (open == null && target == null && _open == null && _target == null) return;
            _open = open;
            _target = target;
            Paint();
        }

        /// <summary>Per frame: advances every spring and repaints the moving figures.</summary>
        public void Step(float dt)
        {
            bool moving = false;
            foreach (var sp in _springs) moving |= sp.Step(dt);
            if (moving) Paint();
        }

        public static Color ScoreColor(double score) { return score >= 100 ? Theme.Lime : score >= 90 ? Theme.Warn : Theme.Hex(0xFF8A3D); }
        public static Color HeatColor(double ratio) { return ratio > 1.4 ? Theme.Red : ratio > 1 ? Theme.Hex(0xFF8A3D) : ratio > 0.8 ? Theme.Warn : Theme.Lime; }

        private void Paint()
        {
            if (_s == null) return;
            var b = _s.B;
            Say(Cost, "$" + _cost.Value.ToString("0"), Theme.Text);
            Say(Score, Mathf.RoundToInt(_score.Value).ToString(), ScoreColor(_score.Value));
            Say(Heat, _heat.Value.ToString("0.0") + " W", HeatColor(_ratio.Value));
            Say(Hours, _hours.Value.ToString("0.0") + " h", _hours.Value >= _s.MedianHours ? Theme.Text : Theme.Warn);
            Say(Space, Mathf.RoundToInt(_bat.Value).ToString(), b.BatteryCells < Defs.MinBatteryCells ? Theme.Red : Theme.Text);
            _heatBar.SetValue(_ratio.Value / HeatMax);
            _heatBar.SetColor(HeatColor(_ratio.Value));
            _hoursBar?.SetValue((float)(_hours.Value / Math.Max(0.1, 2 * _s.MedianHours)));
            if (_tall) for (int k = 0; k < 5; k++) _axisBar[k].SetValue(_axis[k].Value / (float)Math.Max(1e-6, _s.Med[k]) / 2f);
            PaintMarks();
        }

        private void Say(int i, string text, Color c)
        {
            if (_value[i].text != text) _value[i].text = text;
            _value[i].style.color = c;
        }

        /// <summary>Puts the marks on each gauge's own scale, next to the moving value.</summary>
        private void PaintMarks()
        {
            bool any = _open != null || _target != null;
            float costMax = any ? Biggest(_cost.Value, MarkOf(_open, 0), MarkOf(_target, 0)) : Mathf.Max(1e-6f, _cost.Value);
            for (int i = 0; i < 5; i++)
            {
                double max = i == 0 ? costMax : i == 1 ? 150 : i == 2 ? HeatMax : i == 3 ? Math.Max(0.1, 2 * _s.MedianHours) : Math.Max(1, _s.B.Cols * _s.B.Rows);
                double v = i == 0 ? _cost.Value : i == 1 ? _score.Value : i == 2 ? _ratio.Value : i == 3 ? _hours.Value : _bat.Value;
                _ticks[i].Set((float)(v / max), (float)(MarkOf(_open, i) / max), (float)(MarkOf(_target, i) / max));
            }
        }

        // ---------------------------------------------------------------- the full sums (behind the "?" of each page)

        /// <summary>The whole calculation of a gauge, in words.</summary>
        public string Sums(int gauge)
        {
            switch (gauge) { case Cost: return CostWhy(); case Score: return ScoreWhy(); case Heat: return HeatWhy(); case Hours: return PowerWhy(); default: return SpaceWhy(); }
        }

        public string AxisSums(int k) { return AxisWhy(k); }

        private string CostWhy()
        {
            if (_s == null) return "";
            var b = _s.B;
            var sb = new StringBuilder();
            sb.Append("Unit cost = (parts + assembly) × contract maker\n\n");
            foreach (var kv in b.CostLines) sb.Append(kv.Key).Append("   ").Append(Kit.BenchMoney(kv.Value)).Append('\n');
            sb.Append("\nAssembly is $3 + $0.60 for each of ").Append(b.PartCount).Append(" parts.\n");
            sb.Append("Subtotal ").Append(Kit.BenchMoney(b.PartsCost)).Append(" × ").Append((b.PartsCost > 0 ? b.UnitCost / b.PartsCost : 1).ToString("0.00")).Append(" = ").Append(Kit.BenchMoney(b.UnitCost)).Append('\n');
            sb.Append("Parts get 14% cheaper each year after their tier's launch (floor 35%). Shipping volume on a track (mastery) cuts 2% a level.");
            sb.Append(MarkNote(0));
            return sb.ToString();
        }

        private string ScoreWhy()
        {
            if (_s == null) return "";
            var sb = new StringBuilder();
            sb.Append("Score index = 100 × Σ weight × min(2, your points ÷ band median)\n");
            sb.Append(Defs.BandNames[(int)_s.Band]).Append(" buyers in ").Append(_s.Year).Append(":\n\n");
            for (int k = 0; k < 5; k++)
            {
                sb.Append(Defs.AxisNames[k]).Append("  ").Append(_s.B.Axis[k].ToString("0.0")).Append(" ÷ ").Append(_s.Med[k].ToString("0.0"))
                  .Append(" = ").Append(_s.R[k].ToString("0.00")).Append(" × ").Append((_s.Omega[k] * 100).ToString("0")).Append("% = ").Append((_s.R[k] * _s.Omega[k] * 100).ToString("0.0")).Append('\n');
            }
            sb.Append("\nTotal ").Append(_s.Score.ToString("0")).Append(". 100 means the band median on what it values. Medians come from devices launched in this band over the last year.");
            sb.Append(MarkNote(1));
            return sb.ToString();
        }

        private string AxisWhy(int k)
        {
            if (_s == null) return "";
            string[] fed = { "chip (scaled by clock) and 30% of the radio", "display size and tier", "4 points per hour of stamina", "shell, thinness and mass", "radio, audio, extras, input and firmware" };
            return Defs.AxisNames[k] + " " + _s.B.Axis[k].ToString("0.0") + " against a median of " + _s.Med[k].ToString("0.0") + " (" + (_s.R[k] * 100).ToString("0") + "%).\nFed by " + fed[k] + ". Buyers here weight it " + (_s.Omega[k] * 100).ToString("0") + "%.";
        }

        private string HeatWhy()
        {
            if (_s == null) return "";
            var b = _s.B;
            var sb = new StringBuilder();
            sb.Append("Heat = parts + display + hot spots\n\n");
            double partsHeat = 0;
            for (int k = 0; k < 5; k++)
            {
                var bp = _s.Parts[k];
                if (!bp.Placed) continue;
                partsHeat += bp.Heat;
                sb.Append(Defs.Part((PartKind)k).Name).Append("   ").Append(bp.Heat.ToString("0.000")).Append(" W\n");
            }
            double hot = Defs.HotSpotHeat * b.HotSpots;
            double display = Math.Max(0, b.Heat - partsHeat - hot);
            sb.Append("Display   ").Append(display.ToString("0.000")).Append(" W\n");
            if (b.HotSpots > 0) sb.Append("Hot spots   ").Append(hot.ToString("0.00")).Append(" W (chip touching the radio or battery)\n");
            sb.Append("Total ").Append(b.Heat.ToString("0.00")).Append(" W\n\n");
            sb.Append("Cooling = 0.010 W/cm² × ").Append(b.Surface.ToString("0")).Append(" cm² of surface × 0.8 (ABS) = ").Append(b.Cooling.ToString("0.00")).Append(" W\n");
            sb.Append("Under 80% of cooling: cool and quiet (×1.03). Over 100%: PERF throttles. Over 140%: fails certification. A thicker or bigger body cools better.");
            sb.Append(MarkNote(2));
            return sb.ToString();
        }

        private string PowerWhy()
        {
            if (_s == null) return "";
            var b = _s.B;
            var d = _s.D;
            var sb = new StringBuilder();
            sb.Append("Battery = ").Append(b.BatteryCells).Append(" cells × 0.64 cm² × ").Append(Math.Max(0, (d.T - 5) / 10.0).ToString("0.00")).Append(" cm deep (T − 5 mm) × ")
              .Append(Defs.CellDensity(d.CellsTier).ToString("0.00")).Append(" Wh/cm³ (").Append(Defs.ChemistryName(d.CellsTier)).Append(") = ").Append(b.Wh.ToString("0.00")).Append(" Wh\n\n");
            sb.Append("Draw, after firmware:\n");
            double partsDraw = 0;
            for (int k = 0; k < 5; k++)
            {
                var bp = _s.Parts[k];
                if (!bp.Placed) continue;
                partsDraw += bp.Draw;
                sb.Append(Defs.Part((PartKind)k).Name).Append("   ").Append(bp.Draw.ToString("0.000")).Append(" W\n");
            }
            double baseDraw = Defs.BaseDraw * 0.98;
            double display = Math.Max(0, b.Draw - partsDraw - baseDraw);
            sb.Append("Display   ").Append(display.ToString("0.000")).Append(" W\n");
            sb.Append("Base   ").Append(baseDraw.ToString("0.000")).Append(" W\n");
            sb.Append("Total ").Append(b.Draw.ToString("0.000")).Append(" W\n\n");
            sb.Append("Stamina = ").Append(b.Wh.ToString("0.00")).Append(" Wh ÷ ").Append(b.Draw.ToString("0.000")).Append(" W = ").Append(b.Hours.ToString("0.0")).Append(" h, worth 4 STAMINA points an hour.");
            if (b.BatteryHotSpot) sb.Append("\nThe chip touches the battery: −5% STAMINA.");
            sb.Append(MarkNote(3));
            return sb.ToString();
        }

        private string SpaceWhy()
        {
            if (_s == null) return "";
            var b = _s.B;
            var d = _s.D;
            return "Board = floor((W − 6) ÷ 8) × floor((H − 10 − keypad) ÷ 8) = " + b.Cols + " × " + b.Rows + " = " + (b.Cols * b.Rows) + " cells of 8 mm.\n\n" +
                   "The battery fills the largest free rectangle around its anchor: " + b.BatteryCells + " cells (" + b.BatW + " × " + b.BatH + "), at least " + Defs.MinBatteryCells + " needed.\n" +
                   "Parts take " + b.PartCells + " cells. " + b.DeadCells + " free cells sit outside the battery and are wasted.\n\n" +
                   "Mass " + b.Mass.ToString("0") + " g: shell, parts and battery. BUILD loses 1% for every 5 g over the " + Defs.BandNames[(int)_s.Band] + " comfort of " + _s.Comfort.ToString("0") + " g." + MarkNote(4);
        }

        private string MarkNote(int gauge)
        {
            string F(double v)
            {
                switch (gauge) { case 0: return Kit.BenchMoney(v); case 1: return v.ToString("0"); case 2: return (v * 100).ToString("0") + "% of cooling"; case 3: return v.ToString("0.0") + " h"; default: return v.ToString("0") + " cells"; }
            }
            double o = MarkOf(_open, gauge), t = MarkOf(_target, gauge);
            string s = "";
            if (!double.IsNaN(o)) s += "\n\nLight tick: where it was when you opened this design, " + F(o) + ".";
            if (!double.IsNaN(t)) s += (s.Length > 0 ? "\n" : "\n\n") + "Amber notch: where the suggestion lands, " + F(t) + ".";
            return s;
        }

        private static double MarkOf(BenchMarks m, int gauge)
        {
            if (m == null) return double.NaN;
            switch (gauge) { case 0: return m.Cost; case 1: return m.Score; case 2: return m.Heat; case 3: return m.Hours; default: return m.Cells; }
        }

        private static float Biggest(params double[] v)
        {
            double m = 1e-6;
            foreach (var x in v) if (!double.IsNaN(x)) m = Math.Max(m, x);
            return (float)m;
        }

        // ---------------------------------------------------------------- drawn bars

        /// <summary>
        /// Marks over a gauge bar: a light tick from below (the opening value) and an amber notch from above (a suggestion).
        /// Slim: its own thin scale with the value, for the Compact chips. Hidden while there is nothing to mark.
        /// </summary>
        private sealed class BenchTicks : Drawn
        {
            private readonly bool _slim;
            private float _v, _o = float.NaN, _t = float.NaN;

            public BenchTicks(bool slim)
            {
                _slim = slim;
                pickingMode = PickingMode.Ignore;
                style.position = Position.Absolute;
                style.display = DisplayStyle.None;
            }

            public void Set(float value, float open, float target)
            {
                bool on = !float.IsNaN(open) || !float.IsNaN(target);
                style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
                if (!on) return;
                _v = Mathf.Clamp01(value); _o = open; _t = target;
                Redraw();
            }

            protected override void Draw(Painter2D p, Rect r)
            {
                float X(float k) { return Mathf.Lerp(r.xMin + 2, r.xMax - 2, Mathf.Clamp01(k)); }
                if (_slim)
                {
                    var tr = new Rect(r.xMin, r.center.y - 1, r.width, 2);
                    BenchArt.Rect(p, tr, Theme.Hairline);
                    BenchArt.Rect(p, new Rect(tr.x, tr.y, X(_v) - tr.x, 2), Theme.TextDim);
                    if (!float.IsNaN(_o)) Line(p, new Vector2(X(_o), r.yMin + 1), new Vector2(X(_o), r.yMax - 1), Theme.Text, 2);
                    if (!float.IsNaN(_t)) Notch(p, new Vector2(X(_t), r.center.y + 1), -1, 4, Theme.Amber);
                    return;
                }
                if (!float.IsNaN(_o))
                {
                    Line(p, new Vector2(X(_o), r.yMin + 5), new Vector2(X(_o), r.yMax - 4), Theme.Ink, 4);
                    Line(p, new Vector2(X(_o), r.yMin + 5), new Vector2(X(_o), r.yMax - 4), Theme.Text, 1.5f);
                    Notch(p, new Vector2(X(_o), r.yMax - 5), 1, 4, Theme.Text);
                }
                if (!float.IsNaN(_t))
                {
                    Line(p, new Vector2(X(_t), r.yMin + 4), new Vector2(X(_t), r.yMax - 5), Theme.Ink, 4);
                    Line(p, new Vector2(X(_t), r.yMin + 4), new Vector2(X(_t), r.yMax - 5), Theme.Amber, 2);
                    Notch(p, new Vector2(X(_t), r.yMin + 5), -1, 5, Theme.Amber);
                }
            }

            /// <summary>A small triangle whose point is at tip; dir 1 = its base is below, -1 = above.</summary>
            private static void Notch(Painter2D p, Vector2 tip, int dir, float size, Color c)
            {
                p.fillColor = c;
                p.BeginPath();
                p.MoveTo(tip); p.LineTo(tip + new Vector2(size, dir * size)); p.LineTo(tip + new Vector2(-size, dir * size));
                p.ClosePath(); p.Fill();
            }
        }

        /// <summary>The cost composition, each part in the colour of the axis it feeds.</summary>
        internal sealed class CostBar : Drawn
        {
            private readonly List<KeyValuePair<string, double>> _lines = new List<KeyValuePair<string, double>>();

            private float _fill = 1;

            /// <summary>The share of the bar the cost fills (under 1 while a mark is higher than the cost).</summary>
            public void SetFill(float k)
            {
                k = Mathf.Clamp01(k);
                if (Mathf.Abs(k - _fill) < 0.0005f) return;
                _fill = k;
                Redraw();
            }

            public void Set(List<KeyValuePair<string, double>> lines)
            {
                _lines.Clear();
                _lines.AddRange(lines);
                Redraw();
            }

            private static Color ColorOf(string name)
            {
                switch (name)
                {
                    case "SoC": return Theme.Axis[0];
                    case "Display": return Theme.Axis[1];
                    case "Battery": return Theme.Axis[2];
                    case "Shell": return Theme.Axis[3];
                    case "Radio": case "Audio": case "Vibration": case "IR port": case "Input": return Theme.Axis[4];
                    default: return Theme.TextFaint;
                }
            }

            protected override void Draw(Painter2D p, Rect r)
            {
                FillRoundRect(p, r, r.height / 2, Theme.Hairline);
                double total = 0;
                foreach (var kv in _lines) total += kv.Value;
                if (total <= 0) return;
                float x = r.xMin;
                foreach (var kv in _lines)
                {
                    float w = (float)(r.width * _fill * kv.Value / total);
                    if (w < 0.5f) continue;
                    var seg = new Rect(x + 0.5f, r.yMin, Mathf.Max(1, w - 1), r.height);
                    var c = ColorOf(kv.Key);
                    BenchArt.Rect(p, seg, new Color(c.r, c.g, c.b, 0.85f));
                    x += w;
                }
                
            }
        }

        /// <summary>Heat as a share of cooling, with the 80%, 100% and 140% marks.</summary>
        internal sealed class HeatBar : Drawn
        {
            public float Ratio;
            public int Hot;
            private const float Max = 1.6f;

            protected override void Draw(Painter2D p, Rect r)
            {
                var track = new Rect(r.xMin, r.yMin + 2, r.width, 10);
                FillRoundRect(p, track, 5, Theme.Hairline);
                // zones
                ZoneRect(p, track, 0, 0.8f, BenchArt.A(Theme.Lime, 0.10f));
                ZoneRect(p, track, 1f, 1.4f, BenchArt.A(Theme.Hex(0xFF8A3D), 0.16f));
                ZoneRect(p, track, 1.4f, Max, BenchArt.A(Theme.Red, 0.22f));
                float v = Mathf.Clamp(Ratio, 0, Max) / Max;
                var c = Ratio > 1.4f ? Theme.Red : Ratio > 1f ? Theme.Hex(0xFF8A3D) : Ratio > 0.8f ? Theme.Warn : Theme.Lime;
                if (v > 0.005f) FillRoundRect(p, new Rect(track.x, track.y, Mathf.Max(10, track.width * v), track.height), 5, c);
                Mark(p, track, 0.8f, BenchArt.A(Theme.TextDim, 0.7f));
                Mark(p, track, 1.0f, Theme.Text);
                Mark(p, track, 1.4f, Theme.Red);
                // tick labels drawn as tiny tick stubs; the text sits in the status line
                for (int i = 0; i <= 16; i++)
                {
                    float x = track.x + track.width * i / 16f;
                    Line(p, new Vector2(x, track.yMax + 3), new Vector2(x, track.yMax + (i % 4 == 0 ? 9 : 6)), BenchArt.A(Theme.TextFaint, 0.8f), 1);
                }
            }

            private static void ZoneRect(Painter2D p, Rect t, float a, float b, Color c)
            {
                BenchArt.Rect(p, new Rect(t.x + t.width * a / Max, t.y, t.width * (b - a) / Max, t.height), c);
            }

            private static void Mark(Painter2D p, Rect t, float at, Color c)
            {
                float x = t.x + t.width * at / Max;
                Line(p, new Vector2(x, t.yMin - 3), new Vector2(x, t.yMax + 3), c, 2);
            }
        }

        /// <summary>Battery, parts and dead cells as a share of the board.</summary>
        internal sealed class SpaceBar : Drawn
        {
            private int _bat, _parts, _dead, _total;

            public void Set(int bat, int parts, int dead, int total) { _bat = bat; _parts = parts; _dead = dead; _total = Math.Max(1, total); Redraw(); }

            protected override void Draw(Painter2D p, Rect r)
            {
                FillRoundRect(p, r, 4, Theme.Hairline);
                float cw = r.width / _total;
                float x = r.xMin;
                for (int i = 0; i < _total; i++)
                {
                    var cell = new Rect(x + 0.75f, r.yMin, Mathf.Max(0.5f, cw - 1.5f), r.height);
                    if (i < _bat) BenchArt.Rect(p, cell, BenchArt.A(Theme.Blue, 0.85f));
                    else if (i < _bat + _parts) BenchArt.Rect(p, cell, Theme.Hex(0x4A5363));
                    else if (i < _bat + _parts + _dead) { BenchArt.Rect(p, cell, BenchArt.A(Theme.Warn, 0.12f)); BenchArt.Hatch(p, cell, BenchArt.A(Theme.Warn, 0.6f), 4, 1); }
                    x += cw;
                }
            }
        }
    }
}
