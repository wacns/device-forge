using System;
using System.Collections.Generic;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// The piggy bank between its pipes (docs/VISUAL.md §3.8): on the left what brings money in, on the right what takes it
    /// out, each with its picture and amount; a pipe is as thick as its amount, and coins roll along it.
    /// </summary>
    public sealed class MoneyFlow : VisualElement
    {
        private static readonly string[] OutKeys = { "research/batch_medium", "icons/nav_company", "icons/nav_research", "icons/stat_reach", "icons/nav_home" };
        private static readonly string[] OutWords = { "Factory", "Team", "Research", "Ads", "House" };
        private static readonly string[] OutTips =
        {
            "What the sold phones cost to build. Boxes are paid when you order them and when they come; this counts them as they sell.",
            "Pay for you and everybody beside you, new people's first pay, and school.", "The cash a breakthrough costs when it starts.", "Weekly ads, launch shows, test groups and the Expo.", "",
        };

        private readonly Label[] _in = new Label[2], _out = new Label[5];
        private readonly VisualElement[] _rows = new VisualElement[7];
        private readonly VisualElement _phoneArt;
        private readonly Pipes _left, _right;
        private readonly Label _cash, _profit;
        private readonly VisualElement _profitWell, _investor;   // an investor's money: cash, but no profit
        private readonly Picture _pig;
        private int _phoneId = -2;
        private double _shown = double.NaN;
        private string _tip = "", _other = "";

        public MoneyFlow(bool narrow, bool page, Action onPig)
        {
            var t = Theme.T;
            name = "money-flow";
            style.flexDirection = FlexDirection.Row;
            style.alignItems = Align.Stretch;
            style.minHeight = page ? (Layout.Wide ? 400 : 290) : 5 * 44;
            float pic = Layout.Wide ? 48 : page ? 40 : 36;

            var ins = Col(narrow ? 106 : Layout.Compact ? 126 : page && !Layout.Wide ? 112 : 146);
            _phoneArt = new VisualElement();
            _phoneArt.style.width = pic; _phoneArt.style.height = pic * 1.35f;
            _phoneArt.style.alignItems = Align.Center;
            _phoneArt.style.justifyContent = Justify.Center;
            _phoneArt.style.flexShrink = 0;
            _rows[0] = Item(ins, _phoneArt, "Sales", out _in[0], () => "Phones sold, after the shops keep their 25%. " + _tip);
            _rows[1] = Item(ins, Kit.Pic("icons/nav_deals", pic), "Deals", out _in[1], () => "Money from deals. " + _tip);
            Add(ins);

            _left = new Pipes(2, true);
            Add(_left);

            var mid = new VisualElement();
            mid.style.alignItems = Align.Center;
            mid.style.justifyContent = Justify.Center;
            mid.style.flexShrink = 0;
            var pig = new VisualElement();
            pig.name = "money-pig";
            pig.style.alignItems = Align.Center;
            float hero = narrow ? 112 : Layout.Compact ? Mathf.Min(t.Hero, 140) : page && !Layout.Wide ? 112 : t.Hero * 0.8f;
            _pig = Kit.Pic("icons/nav_money", hero);
            Kit.Bob(_pig, 2);
            pig.Add(_pig);
            _cash = Kit.Display("", Theme.FsTitle, Theme.Text, true);
            pig.Add(_cash);
            _profitWell = Kit.Well(3);
            _profitWell.style.paddingLeft = _profitWell.style.paddingRight = 10;
            _profitWell.style.marginTop = 2;
            _profit = Kit.Display("", Theme.Fs, Theme.Lime, true);
            _profitWell.Add(_profit);
            pig.Add(_profitWell);
            _investor = Kit.Chip("research/loan_investor", "");
            _investor.style.marginTop = 3;
            pig.Add(_investor);
            Kit.Click(pig, onPig);
            mid.Add(pig);
            Add(mid);

            _right = new Pipes(5, false);
            Add(_right);

            var outs = Col(narrow ? 122 : Layout.Compact ? 170 : page && !Layout.Wide ? 130 : 210);
            for (int i = 0; i < 5; i++)
            {
                int k = i;
                _rows[2 + i] = Item(outs, Kit.Pic(OutKeys[i], pic), narrow ? null : OutWords[i], out _out[i], () => (k == 4 ? _other : OutTips[k]) + " " + _tip);
            }
            Add(outs);
        }

        private static VisualElement Col(float w)
        {
            var c = new VisualElement();
            c.style.width = w;
            c.style.flexShrink = 0;
            return c;
        }

        private static VisualElement Item(VisualElement col, VisualElement pic, string words, out Label value, Func<string> tip)
        {
            var r = new VisualElement();
            r.style.flexDirection = FlexDirection.Row;
            r.style.alignItems = Align.Center;
            r.style.flexGrow = 1; r.style.flexBasis = 0;
            r.style.minHeight = 44;
            r.Add(pic);
            var x = new VisualElement();
            x.style.marginLeft = 8;
            x.style.flexShrink = 1;
            value = Kit.Display("", Theme.Fs, Theme.Text, true);
            value.style.whiteSpace = WhiteSpace.NoWrap;
            x.Add(value);
            if (words != null) x.Add(Kit.Dim(words, Theme.FsTiny));
            r.Add(x);
            Kit.Tip(r, tip);
            col.Add(r);
            return r;
        }

        /// <param name="outs">Phones, team, research, ads, house and the rest.</param>
        public void Set(double phones, double deals, double[] outs, double cash, bool alarm, string tip, string other, Product best, double invested = 0)
        {
            _tip = tip ?? "";
            _other = other ?? "";
            int id = best != null ? best.Id : -1;
            if (id != _phoneId)
            {
                _phoneId = id;
                _phoneArt.Clear();
                float w = _phoneArt.style.width.value.value;
                _phoneArt.Add(best != null ? ProductThumb.Make(best.Design, w, w * 1.35f) : Kit.Pic("icons/nav_products", w));
            }
            _investor.style.display = invested > 0.5 ? DisplayStyle.Flex : DisplayStyle.None;
            _investor.Q<Label>("text").text = "+" + ResearchModel.CompactMoney(invested);
            double profit = phones + deals, max = Math.Max(1, Math.Max(phones, deals));
            foreach (var o in outs) { profit -= o; max = Math.Max(max, o); }
            Put(0, _in[0], phones); Put(1, _in[1], deals);
            _left.Set(new[] { (float)(phones / max), (float)(deals / max) });
            var f = new float[5];
            for (int i = 0; i < 5; i++) { f[i] = (float)(outs[i] / max); Put(2 + i, _out[i], outs[i]); }
            _right.Set(f);
            if (double.IsNaN(_shown)) _cash.text = ResearchModel.CompactMoney(cash);
            else if (Math.Abs(_shown - cash) > 0.5) Tween.Count(_cash, _shown, cash, v => ResearchModel.CompactMoney(v), _cash);
            _shown = cash;
            _pig.Key = alarm || cash < 0 ? "research/overdraft" : "icons/nav_money";
            _profit.text = Math.Abs(profit) < 0.5 ? "$0" : (profit > 0 ? "+" : "−") + ResearchModel.CompactMoney(Math.Abs(profit));
            _profit.style.color = profit >= 0 ? Theme.Lime : Theme.Red;
        }

        private void Put(int row, Label l, double v)
        {
            l.text = ResearchModel.CompactMoney(Math.Max(0, v));
            _rows[row].style.opacity = v < 0.5 ? 0.5f : 1;
        }

        /// <summary>The pipes on one side. Row i of n sits in the middle of its n-th of the height, like the rows beside it.</summary>
        private sealed class Pipes : Drawn
        {
            private readonly int _n;
            private readonly bool _in;
            private float[] _v;

            public Pipes(int n, bool toPig)
            {
                _n = n;
                _in = toPig;
                _v = new float[n];
                pickingMode = PickingMode.Ignore;
                style.flexGrow = 1; style.flexShrink = 1; style.flexBasis = 0;
                style.minWidth = 24;
                schedule.Execute(() => { if (!Tween.ReduceMotion && panel != null && worldBound.width > 1) Redraw(); }).Every(50);
            }

            public void Set(float[] v) { _v = v; Redraw(); }

            protected override void Draw(Painter2D p, Rect r)
            {
                float most = Mathf.Min(30, r.height / _n * 0.6f);
                var color = _in ? Theme.Lime : Theme.Hex(0xFF8A6B);
                float pigY = r.center.y;
                var pts = new List<KeyValuePair<Vector2, Vector2>>();
                var full = new List<int>();
                // first the empty pipes, then the full ones over them, then the coins
                for (int i = 0; i < _n; i++)
                {
                    float y = r.yMin + r.height * (i + 0.5f) / _n;
                    // they meet at the pig a little apart, so that thick ones do not hide the others
                    float at = pigY + (i - (_n - 1) / 2f) * Mathf.Min(14, r.height * 0.05f);
                    var row = new Vector2(_in ? r.xMin : r.xMax, y);
                    var pig = new Vector2(_in ? r.xMax : r.xMin, at);
                    var a = _in ? row : pig; var b = _in ? pig : row;
                    pts.Add(new KeyValuePair<Vector2, Vector2>(a, b));
                    bool on = _v[i] > 0.0001f;
                    if (!on) Curve(p, a, b, new Color(Theme.Well.r, Theme.Well.g, Theme.Well.b, 0.5f), 8);
                    if (on) full.Add(i);
                }
                foreach (int i in full)
                {
                    float w = Mathf.Lerp(5, most, Mathf.Sqrt(_v[i]));
                    Curve(p, pts[i].Key, pts[i].Value, Theme.Well, w + 5);
                    Curve(p, pts[i].Key, pts[i].Value, color, w);
                }
                if (Tween.ReduceMotion) return;
                for (int i = 0; i < _n; i++)
                {
                    if (_v[i] <= 0.0001f) continue;
                    float size = Mathf.Lerp(3, 6, Mathf.Sqrt(_v[i]));
                    for (int k = 0; k < 2; k++)
                    {
                        float u = Mathf.Repeat(Time.unscaledTime * 0.35f + k * 0.5f + i * 0.17f, 1);
                        Circle(p, Point(pts[i].Key, pts[i].Value, u), size + 1.5f, Theme.AmberDeep);
                        Circle(p, Point(pts[i].Key, pts[i].Value, u), size, Theme.Hex(0xFFD76A));
                    }
                }
            }

            private static void Curve(Painter2D p, Vector2 a, Vector2 b, Color c, float w)
            {
                // round ends that stay inside the box
                float m = (a.x + b.x) / 2, inset = Mathf.Min(18, (b.x - a.x) * 0.2f);
                p.strokeColor = c; p.lineWidth = w; p.lineCap = LineCap.Round;
                p.BeginPath(); p.MoveTo(new Vector2(a.x + inset, a.y));
                p.BezierCurveTo(new Vector2(m, a.y), new Vector2(m, b.y), new Vector2(b.x - inset, b.y));
                p.Stroke();
            }

            private static Vector2 Point(Vector2 a, Vector2 b, float t)
            {
                float m = (a.x + b.x) / 2, inset = Mathf.Min(18, (b.x - a.x) * 0.2f), u = 1 - t;
                a.x += inset; b.x -= inset;
                return u * u * u * a + 3 * u * u * t * new Vector2(m, a.y) + 3 * u * t * t * new Vector2(m, b.y) + t * t * t * b;
            }
        }
    }
}
