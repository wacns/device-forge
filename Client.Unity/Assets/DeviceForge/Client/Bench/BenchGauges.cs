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
    /// The gauges (§5.4): Unit cost, Score index with the axis stack, Heat vs Cooling, Power and stamina, Space.
    /// Every figure rides a spring (§14.5) and every gauge has a "Why?" with the sums.
    /// Looks (docs/LAYOUT.md §4.2): a strip of five cards (Wide 172 u, Regular 132 u, or 96 u "dense" with the detail
    /// in Why?), or a stack of full-width cards (the Compact Specs tab). <see cref="BuildChips"/> adds the always-visible
    /// Compact gauge chips, fed by the same springs, so every board edit shows its effect without switching tabs.
    /// </summary>
    public sealed class BenchGauges : VisualElement
    {
        public enum Look { Strip, Dense, Stack }

        private BenchSnap _s;
        private readonly Look _look;
        private readonly List<Kit.BenchSpring> _springs = new List<Kit.BenchSpring>();
        private readonly List<VisualElement> _cards = new List<VisualElement>();

        // cost
        private readonly Kit.BenchSpring _cost = new Kit.BenchSpring();
        private Label _costValue, _costSub, _costMargin;
        private CostBar _costBar;
        // score
        private readonly Kit.BenchSpring _score = new Kit.BenchSpring();
        private readonly Kit.BenchSpring[] _axis = { new Kit.BenchSpring(), new Kit.BenchSpring(), new Kit.BenchSpring(), new Kit.BenchSpring(), new Kit.BenchSpring() };
        private Label _scoreValue, _scoreSub;
        private AxisStack _stack;
        private readonly Label[] _axisValue = new Label[5], _axisMed = new Label[5];
        private readonly Kit.Bar[] _axisBar = new Kit.Bar[5];
        // heat
        private readonly Kit.BenchSpring _heat = new Kit.BenchSpring(), _ratio = new Kit.BenchSpring();
        private Label _heatValue, _heatSub, _heatStatus;
        private HeatBar _heatBar;
        // power
        private readonly Kit.BenchSpring _hours = new Kit.BenchSpring(), _wh = new Kit.BenchSpring();
        private Label _hoursValue, _powerSub, _powerStatus;
        private Kit.Bar _hoursBar;
        // space
        private readonly Kit.BenchSpring _bat = new Kit.BenchSpring();
        private Label _spaceValue, _spaceSub, _massLine;
        private SpaceBar _spaceBar;
        // Compact chips: cost, score, heat, stamina, space, issues
        private Label[] _chipValue;
        private VisualElement[] _chip;

        // marks: where the design was when it was opened, and where a suggestion would land
        private BenchMarks _open, _target;
        private readonly BenchTicks[] _ticks = new BenchTicks[5];
        private BenchTicks[] _chipTicks;
        private bool _chipsTight;
        private const float ChipScale = 7;

        private static readonly string[] AxisShort = { "PERF", "SCRN", "STAM", "BUILD", "FEAT" };
        private bool _first = true;
        private int _lastHeatZone = -1;

        public BenchGauges(Look look = Look.Strip)
        {
            _look = look;
            bool stack = look == Look.Stack;
            style.flexDirection = stack ? FlexDirection.Column : FlexDirection.Row;
            if (!stack) style.height = look == Look.Dense ? 96 : Layout.Wide ? 172 : 132;
            style.flexShrink = 0;
            _springs.Add(_cost); _springs.Add(_score); _springs.AddRange(_axis); _springs.Add(_heat); _springs.Add(_ratio);
            _springs.Add(_hours); _springs.Add(_wh); _springs.Add(_bat);
            _cards.Add(BuildCost());
            _cards.Add(BuildScore());
            _cards.Add(BuildHeat());
            _cards.Add(BuildPower());
            _cards.Add(BuildSpace());
            foreach (var c in _cards) Add(c);
            for (int i = 1; i < childCount; i++)
            {
                if (stack) this[i].style.marginTop = Theme.T.Gap;
                else this[i].style.marginLeft = Theme.T.Gap;
            }
        }

        /// <summary>The gauge card for a chip index (0 cost, 1 score, 2 heat, 3 power, 4 space).</summary>
        public VisualElement CardAt(int i) { return _cards[Mathf.Clamp(i, 0, _cards.Count - 1)]; }

        private bool Stacked { get { return _look == Look.Stack; } }
        private bool Dense { get { return _look == Look.Dense; } }
        /// <summary>A Regular strip card is about 170 u wide inside: shorter words, slightly smaller figures.</summary>
        private bool Tight { get { return !Stacked && !Layout.Wide; } }

        private VisualElement GaugeCard(string title, Func<string> why, out VisualElement body, float grow = 1)
        {
            var c = Kit.Card(Layout.Wide ? 14 : 12);
            if (!Stacked)
            {
                c.style.flexGrow = grow;
                c.style.flexBasis = 0;
                c.style.minWidth = 0;
                c.style.overflow = Overflow.Hidden;
            }
            else c.style.flexShrink = 0;
            var head = Kit.Row(8);
            head.Add(Kit.Caps(title));
            head.Add(Kit.Spacer());
            head.Add(Kit.BenchWhy(why));
            c.Add(head);
            body = new VisualElement();
            body.style.flexGrow = Stacked ? 0 : 1;
            body.style.marginTop = 4;
            c.Add(body);
            return c;
        }

        private Label Big(Color c)
        {
            var l = Kit.Display("", Dense ? 26 : Tight ? 30 : 34, c, true);
            l.style.whiteSpace = WhiteSpace.NoWrap;
            return l;
        }

        private Label Small(Color? c = null)
        {
            var l = Kit.Text("", Theme.FsTiny, c ?? Theme.TextDim);
            if (Stacked) l.style.whiteSpace = WhiteSpace.Normal;
            else
            {
                l.style.whiteSpace = WhiteSpace.NoWrap;
                l.style.overflow = Overflow.Hidden;
                l.style.textOverflow = TextOverflow.Ellipsis;
                l.AddToClassList("df-ellipsis");
            }
            if (Dense) l.style.display = DisplayStyle.None;
            return l;
        }

        private Label Aside(Color c)
        {
            var l = Kit.Text("", Theme.FsTiny, c);
            l.style.flexShrink = 1;
            l.style.minWidth = 0;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.overflow = Overflow.Hidden;
            l.style.textOverflow = TextOverflow.Ellipsis;
            l.AddToClassList("df-ellipsis");
            return l;
        }

        // ---------------------------------------------------------------- builders

        private VisualElement BuildCost()
        {
            VisualElement b;
            var card = GaugeCard("Unit cost", CostWhy, out b);
            var row = Kit.Row(10, Align.FlexEnd);
            _costValue = Big(Theme.Text);
            row.Add(_costValue);
            _costMargin = Kit.Display("", Tight ? Theme.FsTiny : Theme.FsSmall, Theme.Lime);
            _costMargin.style.marginBottom = 6;
            _costMargin.style.whiteSpace = WhiteSpace.NoWrap;
            _costMargin.style.flexShrink = 1;
            _costMargin.style.overflow = Overflow.Hidden;
            _costMargin.style.textOverflow = TextOverflow.Ellipsis;
            _costMargin.AddToClassList("df-ellipsis");
            row.Add(_costMargin);
            b.Add(row);
            _costBar = new CostBar();
            _costBar.style.height = Dense ? 10 : 14;
            _costBar.style.marginTop = Dense ? 4 : 8;
            b.Add(_costBar);
            _ticks[0] = Ticks(_costBar);
            _costSub = Small();
            _costSub.style.marginTop = 8;
            b.Add(_costSub);
            if (!Kit.BenchBig) Kit.BenchTip(_costBar, CostWhy);
            return card;
        }

        private VisualElement BuildScore()
        {
            VisualElement b;
            var card = GaugeCard("Score index", ScoreWhy, out b, 1.6f);
            var row = Kit.Row(10, Align.FlexEnd);
            _scoreValue = Big(Theme.Text);
            row.Add(_scoreValue);
            _scoreSub = Aside(Theme.TextDim);
            _scoreSub.style.marginBottom = 7;
            row.Add(_scoreSub);
            b.Add(row);
            var stackHost = new VisualElement();
            stackHost.style.height = 10;
            stackHost.style.marginTop = 6;
            // the Regular strip is 132 u: the axis columns carry the same story there
            if (!Layout.Wide && _look == Look.Strip) stackHost.style.display = DisplayStyle.None;
            _stack = new AxisStack { Total = 1.5f };
            _stack.style.position = Position.Absolute;
            _stack.style.left = 0; _stack.style.right = 0; _stack.style.top = 0; _stack.style.bottom = 0;
            stackHost.Add(_stack);
            var mark = new VisualElement();
            mark.style.position = Position.Absolute;
            mark.style.left = Length.Percent(100f / 1.5f);
            mark.style.top = -3; mark.style.bottom = -3; mark.style.width = 2;
            mark.style.backgroundColor = Theme.Text;
            mark.pickingMode = PickingMode.Ignore;
            stackHost.Add(mark);
            if (!Layout.Wide && _look == Look.Strip)
            {
                // no stack bar in this look: a slim scale at the card's foot, only while there is something to mark
                _ticks[1] = new BenchTicks(true);
                _ticks[1].style.left = _ticks[1].style.right = 12; _ticks[1].style.bottom = 1; _ticks[1].style.height = 9;
                card.Add(_ticks[1]);
            }
            else _ticks[1] = Ticks(stackHost);
            if (!Kit.BenchBig) Kit.BenchTip(stackHost, () => "Each axis adds weight × (your points ÷ median). The white tick is 100: the band median on what it values.");
            b.Add(stackHost);
            if (Stacked)
            {
                // one row per axis: name, value / median, bar
                var list = Kit.Col(0);
                list.style.marginTop = 8;
                for (int k = 0; k < 5; k++)
                {
                    int kk = k;
                    var r = new VisualElement();
                    r.style.flexDirection = FlexDirection.Row;
                    r.style.alignItems = Align.Center;
                    r.style.minHeight = Theme.T.MinTarget;
                    var name = Kit.Caps(AxisShort[k], Theme.Axis[k]);
                    name.style.width = 56;
                    r.Add(name);
                    _axisValue[k] = Kit.Display("", Theme.Fs, Theme.Text, true);
                    _axisValue[k].style.width = 48;
                    _axisValue[k].style.unityTextAlign = TextAnchor.MiddleRight;
                    r.Add(_axisValue[k]);
                    _axisMed[k] = Kit.Display("", Theme.FsTiny, Theme.TextDim);
                    _axisMed[k].style.width = 44;
                    _axisMed[k].style.marginLeft = 4;
                    r.Add(_axisMed[k]);
                    _axisBar[k] = new Kit.Bar(Theme.Axis[k], 6);
                    _axisBar[k].style.flexGrow = 1;
                    _axisBar[k].SetMarker(0.5f);
                    r.Add(_axisBar[k]);
                    Kit.BenchTapTip(r, () => AxisWhy(kk));
                    list.Add(r);
                }
                b.Add(list);
                return card;
            }
            var axes = Kit.Row(0, Align.FlexStart);
            axes.style.marginTop = Layout.Wide ? 10 : 4;
            if (Dense) axes.style.display = DisplayStyle.None;
            for (int k = 0; k < 5; k++)
            {
                int kk = k;
                var col = new VisualElement();
                col.style.flexGrow = 1; col.style.flexBasis = 0; col.style.minWidth = 0;
                if (k > 0) col.style.marginLeft = Layout.Wide ? 10 : 4;
                var name = Kit.Caps(AxisShort[k], Theme.Axis[k]);
                name.style.fontSize = Mathf.Max(12, Theme.T.FsTiny - 1);
                name.style.letterSpacing = 0.5f;
                col.Add(name);
                var vr = Kit.Row(Tight ? 2 : 4, Align.FlexEnd);
                _axisValue[k] = Kit.Display("", Tight ? Theme.FsTiny : Theme.FsSmall, Theme.Text, true);
                _axisValue[k].style.flexShrink = 0;
                _axisMed[k] = Kit.Display("", 12, Theme.TextDim);
                _axisMed[k].style.marginBottom = 1;
                _axisMed[k].style.flexShrink = 1;
                _axisMed[k].style.overflow = Overflow.Hidden;
                _axisMed[k].style.minWidth = 0;
                _axisMed[k].style.whiteSpace = WhiteSpace.NoWrap;
                _axisMed[k].style.textOverflow = TextOverflow.Ellipsis;
                _axisMed[k].AddToClassList("df-ellipsis");
                vr.Add(_axisValue[k]); vr.Add(_axisMed[k]);
                col.Add(vr);
                _axisBar[k] = new Kit.Bar(Theme.Axis[k], 4);
                _axisBar[k].style.marginTop = 4;
                _axisBar[k].SetMarker(0.5f);
                col.Add(_axisBar[k]);
                Kit.BenchTapTip(col, () => AxisWhy(kk));
                axes.Add(col);
            }
            b.Add(axes);
            return card;
        }

        private VisualElement BuildHeat()
        {
            VisualElement b;
            var card = GaugeCard("Heat vs cooling", HeatWhy, out b);
            var row = Kit.Row(8, Align.FlexEnd);
            _heatValue = Big(Theme.Text);
            row.Add(_heatValue);
            _heatSub = Aside(Theme.TextDim);
            _heatSub.style.marginBottom = 7;
            row.Add(_heatSub);
            b.Add(row);
            _heatBar = new HeatBar();
            _heatBar.style.height = Dense ? 18 : Layout.Wide ? 30 : 24;
            _heatBar.style.marginTop = 4;
            b.Add(_heatBar);
            _ticks[2] = Ticks(_heatBar, 2, 10);
            _heatStatus = Small(Theme.TextDim);
            _heatStatus.style.marginTop = 4;
            b.Add(_heatStatus);
            if (!Kit.BenchBig) Kit.BenchTip(_heatBar, HeatWhy);
            return card;
        }

        private VisualElement BuildPower()
        {
            VisualElement b;
            var card = GaugeCard(Layout.Wide ? "Power and stamina" : "Stamina", PowerWhy, out b);
            var row = Kit.Row(8, Align.FlexEnd);
            _hoursValue = Big(Theme.Text);
            row.Add(_hoursValue);
            _powerStatus = Aside(Theme.TextDim);
            _powerStatus.style.marginBottom = 7;
            row.Add(_powerStatus);
            b.Add(row);
            _hoursBar = new Kit.Bar(Theme.Blue, 8);
            _hoursBar.SetMarker(0.5f);
            var hoursHost = new VisualElement();   // the bar clips its children, the marks stand out of it
            hoursHost.style.marginTop = Dense ? 6 : 10;
            hoursHost.style.flexShrink = 0;
            hoursHost.Add(_hoursBar);
            b.Add(hoursHost);
            _ticks[3] = Ticks(hoursHost);
            _powerSub = Small();
            _powerSub.style.marginTop = 10;
            b.Add(_powerSub);
            if (!Kit.BenchBig) Kit.BenchTip(_hoursBar, () => _s == null ? "" : "The tick is the band median: " + _s.MedianHours.ToString("0.0") + " h. Full bar is twice that.");
            return card;
        }

        private VisualElement BuildSpace()
        {
            VisualElement b;
            var card = GaugeCard("Space", SpaceWhy, out b);
            var row = Kit.Row(8, Align.FlexEnd);
            _spaceValue = Big(Theme.Text);
            row.Add(_spaceValue);
            _spaceSub = Aside(Theme.TextDim);
            _spaceSub.style.marginBottom = 7;
            row.Add(_spaceSub);
            b.Add(row);
            _spaceBar = new SpaceBar();
            _spaceBar.style.height = Dense ? 10 : 14;
            _spaceBar.style.marginTop = Dense ? 4 : 8;
            b.Add(_spaceBar);
            _ticks[4] = Ticks(_spaceBar);
            _massLine = Small();
            _massLine.style.marginTop = 8;
            b.Add(_massLine);
            if (!Kit.BenchBig) Kit.BenchTip(_spaceBar, SpaceWhy);
            return card;
        }

        /// <summary>
        /// The Compact gauge chips (LAYOUT §4.2): COST, SCORE, HEAT, STAMINA, SPACE and the issue count, 44 u tall,
        /// coloured as their gauges. tight (the smallest phones): shorter figures, so all six fit. onTap gets 0..4 for a gauge and 5 for issues. They scroll sideways when they do not fit.
        /// </summary>
        public VisualElement BuildChips(bool tight, Action<int> onTap)
        {
            _chipsTight = tight;
            var sv = new ScrollView(ScrollViewMode.Horizontal);
            sv.AddToClassList("df-scroll");
            sv.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            sv.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            sv.style.flexShrink = 0;
            sv.style.height = Theme.T.MinTarget;
            sv.contentContainer.style.flexDirection = FlexDirection.Row;
            string[] names = { "Cost", "Score", "Heat", "Stamina", "Space", "Issues" };
            _chipValue = new Label[names.Length];
            _chip = new VisualElement[names.Length];
            _chipTicks = new BenchTicks[5];
            for (int i = 0; i < names.Length; i++)
            {
                int idx = i;
                var c = new VisualElement();
                c.style.flexDirection = FlexDirection.Column;
                c.style.justifyContent = Justify.Center;
                c.style.height = Theme.T.MinTarget;
                c.style.minWidth = tight ? 0 : 76;
                c.style.flexGrow = 1;
                c.style.flexShrink = 0;
                c.style.paddingLeft = c.style.paddingRight = tight ? 6 : 8;
                c.style.paddingBottom = ChipScale;   // the scale's place, also while it is hidden and on Issues: nothing moves on the first edit
                c.style.backgroundColor = Theme.Panel;
                Kit.Radius(c, Theme.T.RadiusCtl);
                Kit.Border(c, Theme.Hairline);
                if (i > 0) c.style.marginLeft = tight ? 4 : 6;
                var cap = Kit.Caps(names[i]);
                cap.style.height = 15; cap.style.unityTextAlign = TextAnchor.MiddleLeft;
                cap.pickingMode = PickingMode.Ignore;
                c.Add(cap);
                var v = Kit.Display("", Theme.FsSmall, Theme.Text, true);
                v.style.fontSize = Theme.T.FsFigure;
                v.style.height = 18; v.style.unityTextAlign = TextAnchor.MiddleLeft;
                v.style.whiteSpace = WhiteSpace.NoWrap;
                v.pickingMode = PickingMode.Ignore;
                c.Add(v);
                _chipValue[i] = v;
                if (i < 5)
                {
                    var tk = new BenchTicks(true);
                    tk.style.left = tk.style.right = tight ? 5 : 7; tk.style.bottom = 0; tk.style.height = ChipScale;
                    c.Add(tk);
                    _chipTicks[i] = tk;
                }
                _chip[i] = c;
                Kit.Click(c, () => onTap?.Invoke(idx));
                sv.Add(c);
            }
            if (_s != null) Paint();
            return sv;
        }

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
            _wh.Target = (float)b.Wh;
            _bat.Target = b.BatteryCells;
            if (_first)
            {
                foreach (var sp in _springs) sp.Snap(sp.Target);
                _first = false;
            }

            // static text (no motion needed)
            double price = s.D.PlannedPrice;
            double margin = price > 0 ? (price - b.UnitCost) / price : 0;
            _costMargin.text = (margin * 100).ToString("0") + "% margin";
            _costMargin.style.color = margin >= 0.45 ? Theme.Lime : margin >= 0.25 ? Theme.Warn : Theme.Red;
            if (Tight) _costSub.text = Kit.BenchMoney(b.PartsCost - b.AssemblyCost) + " parts + " + Kit.BenchMoney(b.AssemblyCost) + " build";
            else _costSub.text = "Parts " + Kit.BenchMoney(b.PartsCost - b.AssemblyCost) + "  ·  assembly " + Kit.BenchMoney(b.AssemblyCost) + "  ·  contract ×" + (b.PartsCost > 0 ? b.UnitCost / b.PartsCost : 1).ToString("0.00");
            _costBar.Set(b.CostLines);

            _scoreSub.text = "vs " + Defs.BandNames[(int)s.Band] + " medians";
            for (int k = 0; k < 5; k++) _axisMed[k].text = "/" + s.Med[k].ToString("0");

            _heatSub.text = "/ " + b.Cooling.ToString("0.00") + (Tight ? " W" : " W cooling");
            _heatBar.Hot = b.HotSpots;
            double ratio = b.HeatRatio;
            if (ratio > 1.4) { _heatStatus.text = "Fails heat certification: over 140% of cooling"; _heatStatus.style.color = Theme.Red; }
            else if (ratio > 1) { _heatStatus.text = "Runs hot: PERF throttles to " + (b.ThrottleFactor * 100).ToString("0") + "%"; _heatStatus.style.color = Theme.Hex(0xFF8A3D); }
            else if (b.CoolQuiet) { _heatStatus.text = "Cool and quiet: ×1.03 on every axis"; _heatStatus.style.color = Theme.Lime; }
            else { _heatStatus.text = "Margin " + ((1 / Math.Max(0.01, ratio) - 1) * 100).ToString("0") + "%: under 80% earns cool and quiet"; _heatStatus.style.color = Theme.TextDim; }
            if (Tight)
                _heatStatus.text = ratio > 1.4 ? "Fails heat certification" : ratio > 1 ? "Hot: PERF at " + (b.ThrottleFactor * 100).ToString("0") + "%"
                    : b.CoolQuiet ? "Cool and quiet: ×1.03" : "Margin " + ((1 / Math.Max(0.01, ratio) - 1) * 100).ToString("0") + "%";
            if (b.HotSpots > 0) _heatStatus.text += "  ·  " + b.HotSpots + " hot spot" + (b.HotSpots > 1 ? "s" : "");
            int zone = ratio > 1.4 ? 3 : ratio > 1 ? 2 : b.CoolQuiet ? 0 : 1;
            if (_lastHeatZone >= 0 && zone != _lastHeatZone) Sfx.Tick(zone > _lastHeatZone ? 0.8f : 1.3f);
            _lastHeatZone = zone;

            _powerSub.text = "Draw " + b.Draw.ToString("0.000") + " W · " + b.Axis[(int)Axis.Stamina].ToString("0.0") + " pts · median " + s.MedianHours.ToString("0.0") + " h";   // fits the gauge at 1080p; the tip has the full sum
            if (Tight) _powerSub.text = "Draw " + b.Draw.ToString("0.00") + " W · median " + s.MedianHours.ToString("0.0") + " h";
            _powerStatus.style.color = b.BatteryHotSpot ? Theme.Warn : Theme.TextDim;

            int total = b.Cols * b.Rows;
            _spaceSub.text = "battery cells of " + total;
            _spaceBar.Set(b.BatteryCells, b.PartCells, b.DeadCells, total);
            bool heavy = b.Mass > s.Comfort;
            _massLine.text = b.PartCells + " in parts  ·  " + b.DeadCells + " dead  ·  " + b.Mass.ToString("0") + " g" + (heavy ? " (over " + s.Comfort.ToString("0") + " g)" : " of " + s.Comfort.ToString("0") + " g comfort");
            if (Tight) _massLine.text = b.DeadCells + " dead · " + b.Mass.ToString("0") + " g " + (heavy ? "(over " : "of ") + s.Comfort.ToString("0") + " g" + (heavy ? ")" : "");
            _massLine.style.color = heavy ? Theme.Warn : Theme.TextDim;
            Paint();
        }

        // ---------------------------------------------------------------- marks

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

        private static double MarkOf(BenchMarks m, int gauge)
        {
            if (m == null) return double.NaN;
            switch (gauge) { case 0: return m.Cost; case 1: return m.Score; case 2: return m.Heat; case 3: return m.Hours; default: return m.Cells; }
        }

        private static BenchTicks Ticks(VisualElement host, float top = 0, float height = -1)
        {
            var t = new BenchTicks(false);
            t.style.left = 0; t.style.right = 0; t.style.top = top - 5;
            if (height > 0) t.style.height = height + 10; else t.style.bottom = -5;
            host.Add(t);
            return t;
        }

        private static float Biggest(params double[] v)
        {
            double m = 1e-6;
            foreach (var x in v) if (!double.IsNaN(x)) m = Math.Max(m, x);
            return (float)m;
        }

        /// <summary>Puts the marks on each gauge's own scale, next to the moving value.</summary>
        private void PaintMarks()
        {
            bool any = _open != null || _target != null;
            float costMax = any ? Biggest(_cost.Value, MarkOf(_open, 0), MarkOf(_target, 0)) : Mathf.Max(1e-6f, _cost.Value);
            _costBar.SetFill(_cost.Value / costMax);
            for (int i = 0; i < 5; i++)
            {
                double max = i == 0 ? costMax : i == 1 ? 150 : i == 2 ? 1.6 : i == 3 ? Math.Max(0.1, 2 * _s.MedianHours) : Math.Max(1, _s.B.Cols * _s.B.Rows);
                double v = i == 0 ? _cost.Value : i == 1 ? _score.Value : i == 2 ? _ratio.Value : i == 3 ? _hours.Value : _bat.Value;
                double o = MarkOf(_open, i), t = MarkOf(_target, i);
                _ticks[i]?.Set((float)(v / max), (float)(o / max), (float)(t / max));
                _chipTicks?[i].Set((float)(v / max), (float)(o / max), (float)(t / max));
            }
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

        /// <summary>Per frame: advances every spring and repaints the moving figures.</summary>
        public void Step(float dt)
        {
            bool moving = false;
            foreach (var sp in _springs) moving |= sp.Step(dt);
            if (moving) Paint();
        }

        private void Paint()
        {
            if (_s == null) return;
            var b = _s.B;
            _costValue.text = Kit.BenchMoney(_cost.Value);

            float score = _score.Value;
            _scoreValue.text = Mathf.RoundToInt(score).ToString();
            var scoreC = score >= 100 ? Theme.Lime : score >= 90 ? Theme.Warn : Theme.Hex(0xFF8A3D);
            _scoreValue.style.color = scoreC;
            float total = 0;
            for (int k = 0; k < 5; k++)
            {
                float med = (float)Math.Max(1e-6, _s.Med[k]);
                float r = Mathf.Min(2f, _axis[k].Value / med);
                _stack.Parts[k] = (float)_s.Omega[k] * Mathf.Max(0, r);
                total += _stack.Parts[k];
                _axisValue[k].text = _axis[k].Value.ToString("0.0");
                _axisValue[k].style.color = r >= 1 ? Theme.Text : Theme.Warn;
                _axisBar[k].SetValue(r / 2f);
            }
            _stack.Redraw();

            _heatValue.text = _heat.Value.ToString("0.00") + " W";
            float ratio = _ratio.Value;
            var heatC = ratio > 1.4f ? Theme.Red : ratio > 1f ? Theme.Hex(0xFF8A3D) : Theme.Text;
            _heatValue.style.color = heatC;
            _heatBar.Ratio = ratio;
            _heatBar.Redraw();

            _hoursValue.text = _hours.Value.ToString("0.0") + " h";
            var hoursC = _hours.Value >= _s.MedianHours ? Theme.Text : Theme.Warn;
            _hoursValue.style.color = hoursC;
            _hoursBar.SetValue((float)(_hours.Value / Math.Max(0.1, 2 * _s.MedianHours)));
            _powerStatus.text = _wh.Value.ToString("0.0") + " Wh " + Defs.ChemistryName(_s.D.CellsTier) + (b.BatteryHotSpot ? "  ·  −5% (SoC heat)" : "");

            _spaceValue.text = Mathf.RoundToInt(_bat.Value).ToString();
            var spaceC = b.BatteryCells < Defs.MinBatteryCells ? Theme.Red : Theme.Blue;
            _spaceValue.style.color = spaceC;

            PaintMarks();
            if (_chipValue != null)
            {
                _chipValue[0].text = Kit.BenchMoney(_cost.Value);
                _chipValue[1].text = Mathf.RoundToInt(score).ToString();
                _chipValue[1].style.color = scoreC;
                _chipValue[2].text = _chipsTight ? (100 * _ratio.Value).ToString("0") + "%" : _heat.Value.ToString("0.00") + "/" + b.Cooling.ToString("0.00") + " W";
                _chipValue[2].style.color = heatC;
                _chipValue[3].text = _hours.Value.ToString("0.0") + " h";
                _chipValue[3].style.color = hoursC;
                _chipValue[4].text = Mathf.RoundToInt(_bat.Value) + " cells";
                _chipValue[4].style.color = spaceC;
                int hard = 0, soft = 0;
                foreach (var i in b.Issues) { if (i.Severity == Severity.Hard) hard++; else if (i.Severity == Severity.Soft) soft++; }
                _chipValue[5].text = hard > 0 ? hard + " to fix" : soft > 0 ? soft + " to watch" : "All clear";
                _chipValue[5].style.color = hard > 0 ? Theme.Red : soft > 0 ? Theme.Warn : Theme.Lime;
                Kit.Border(_chip[5], hard > 0 ? BenchArt.A(Theme.Red, 0.6f) : Theme.Hairline);
            }
        }

        // ---------------------------------------------------------------- explanations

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
            string[] fed = { "SoC (scaled by clock) and 30% of the radio", "display size and tier", "4 points per hour of stamina", "shell, thinness and mass", "radio, audio, extras, input and firmware" };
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
            if (b.HotSpots > 0) sb.Append("Hot spots   ").Append(hot.ToString("0.00")).Append(" W (SoC touching the radio or battery)\n");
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
            if (b.BatteryHotSpot) sb.Append("\nThe SoC touches the battery: −5% STAMINA.");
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
        private sealed class CostBar : Drawn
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
                StrokeRoundRect(p, r, r.height / 2, Theme.Panel, 2);
            }
        }

        /// <summary>Heat as a share of cooling, with the 80%, 100% and 140% marks.</summary>
        private sealed class HeatBar : Drawn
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
        private sealed class SpaceBar : Drawn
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
