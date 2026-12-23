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
    /// The whole story in money (docs/DEPTH.md 5.3): one column a year, sales as the wide bar and what was left as the narrow
    /// one, up to 27 years. A tap on a year shows its figures and its report; under it the verdicts of the finished chapters.
    /// </summary>
    public sealed class MoneyYears : VisualElement
    {
        private readonly Shell _shell;
        private readonly bool _narrow;
        private readonly VisualElement _info, _verdicts;
        private readonly ScrollView _scroll;
        private readonly float _barH;
        private int _year = -1;
        private string _sig;

        private static Game G { get { return Session.G; } }

        public MoneyYears(Shell shell, bool narrow, float height)
        {
            _shell = shell; _narrow = narrow;
            name = "money-years";
            var t = Theme.T;
            _info = Kit.Card();
            Kit.Pad(_info, 5);
            _info.style.flexDirection = FlexDirection.Row;
            _info.style.flexWrap = Wrap.Wrap;
            _info.style.alignItems = Align.Center;
            _info.style.minHeight = 58;
            _info.style.flexShrink = 0;
            Add(_info);
            _barH = Mathf.Clamp(height - 58 - 62 - 34 - 2 * t.Gap, 80, 320);
            var well = Kit.Well(6);
            well.style.marginTop = t.Gap;
            well.style.flexShrink = 0;
            _scroll = new ScrollView(ScrollViewMode.Horizontal);
            _scroll.AddToClassList("df-scroll");
            _scroll.horizontalScrollerVisibility = Layout.Touch ? ScrollerVisibility.Hidden : ScrollerVisibility.Auto;
            _scroll.contentContainer.style.alignItems = Align.FlexEnd;
            _scroll.contentContainer.style.minWidth = Length.Percent(100);
            well.Add(_scroll);
            Add(well);
            _verdicts = TeamKit.Row();
            _verdicts.style.marginTop = t.Gap;
            _verdicts.style.flexWrap = Wrap.Wrap;
            _verdicts.style.flexShrink = 0;
            Add(_verdicts);
        }

        private struct Bar { public int Year, Index; public double Sales, Left, Cash; public long Units; public int House; public bool Now; }

        private static List<Bar> Bars()
        {
            var l = new List<Bar>();
            for (int i = 0; i < G.S.Years.Count; i++)
            {
                var y = G.S.Years[i];
                l.Add(new Bar { Year = y.Year, Index = i, Sales = y.Revenue, Left = y.Profit, Cash = y.CashEnd, Units = y.Units, House = Math.Max(1, y.Facility) });
            }
            var s = G.S.Year0;
            l.Add(new Bar { Year = G.Year, Index = -1, Sales = s.Revenue, Left = s.Revenue - s.Expenses, Cash = G.S.Cash, House = G.S.Facility, Now = true });
            return l;
        }

        public void Refresh()
        {
            if (G == null) return;
            var bars = Bars();
            var now = bars[bars.Count - 1];
            string sig = G.S.RunId + G.S.Seed + "|" + bars.Count + "|" + G.S.EraResults.Count + "|" + ResearchModel.CompactMoney(now.Sales) + "|" + ResearchModel.CompactMoney(now.Left);
            if (sig == _sig) return;
            bool first = _sig == null;
            _sig = sig;
            if (bars.FindIndex(b => b.Year == _year) < 0) _year = -1;

            double most = 1, least = 0;
            foreach (var b in bars) { most = Math.Max(most, Math.Max(b.Sales, b.Left)); least = Math.Min(least, b.Left); }
            float up = (float)(most / (most - least)) * _barH, down = _barH - up;
            _scroll.contentContainer.Clear();
            foreach (var x in bars)
            {
                var b = x;
                var c = new VisualElement();
                c.name = "year-" + b.Year;
                c.style.width = _narrow ? 44 : 50;
                c.style.height = _barH + 22;
                c.style.flexShrink = 0;
                c.style.marginRight = 2;
                Kit.Radius(c, 8);
                if (b.Year == _year || _year < 0 && b.Now) c.style.backgroundColor = new Color(1, 1, 1, 0.12f);
                float w = _narrow ? 26 : 30;
                float sales = Mathf.Max(2, (float)(b.Sales / most) * up), left = (float)(Math.Abs(b.Left) / most) * up;
                Piece(c, ((_narrow ? 44 : 50) - w) / 2, w, up - sales, sales, Theme.Company(G.S.CompanyColor), b.Now ? 0.6f : 1);
                Piece(c, ((_narrow ? 44 : 50) - 12) / 2, 12, b.Left >= 0 ? up - left : up, Mathf.Max(2, Mathf.Min(left, b.Left >= 0 ? up : down)), b.Left >= 0 ? Theme.Lime : Theme.Red, 1);
                var l = Kit.Display("'" + (b.Year % 100).ToString("00"), Theme.FsTiny, Theme.Text, true);
                l.style.position = Position.Absolute;
                l.style.left = 0; l.style.right = 0; l.style.bottom = 1;
                l.style.unityTextAlign = TextAnchor.MiddleCenter;
                l.pickingMode = PickingMode.Ignore;
                c.Add(l);
                int chapter = Array.IndexOf(Game.ChapterEnds, b.Year) + 1;
                if (chapter > 0 && !b.Now && G.ResultOf(chapter) != null)
                {
                    var star = Kit.Pic("icons/star", 20);
                    star.style.position = Position.Absolute;
                    star.style.right = 0; star.style.top = 0;
                    c.Add(star);
                }
                Kit.Click(c, () => { _year = b.Year; _sig = null; Refresh(); });
                _scroll.contentContainer.Add(c);
            }
            Tell(bars.Find(b => _year < 0 ? b.Now : b.Year == _year));
            Verdicts();
            if (first) _scroll.schedule.Execute(() => _scroll.scrollOffset = new Vector2(99999, 0)).StartingIn(60);
        }

        private static void Piece(VisualElement host, float x, float w, float top, float h, Color c, float a)
        {
            var e = new VisualElement();
            e.pickingMode = PickingMode.Ignore;
            e.style.position = Position.Absolute;
            e.style.left = x; e.style.width = w; e.style.top = top; e.style.height = h;
            e.style.backgroundColor = c;
            e.style.opacity = a;
            Kit.Radius(e, Mathf.Min(4, h / 2));
            host.Add(e);
        }

        private void Tell(Bar b)
        {
            _info.Clear();
            _info.Add(Kit.Pic(ArtKeys.Facility(b.House), 44));
            var y = Kit.Display(b.Year + (b.Now ? " so far" : ""), Theme.FsBig, Theme.Text, true);
            y.style.marginLeft = 6; y.style.marginRight = 10;
            _info.Add(y);
            Chip("icons/stat_sales", ResearchModel.CompactMoney(b.Sales) + " sales", Theme.Text);
            Chip("icons/stat_profit", (b.Left > 0 ? "+" : "") + ResearchModel.CompactMoney(b.Left), b.Left >= 0 ? Theme.Lime : Theme.Red);
            if (!_narrow) Chip("icons/cash", ResearchModel.CompactMoney(b.Cash) + (b.Now ? "" : " at the end"), Theme.Text);
            if (b.Units > 0 && !_narrow) Chip("icons/nav_products", Game.Units(b.Units), Theme.Text);
            _info.Add(Kit.Spacer());
            if (b.Index < 0) return;
            int index = b.Index;
            var open = Kit.ActionButton("Report", "icons/calendar", () => YearEnd.Open(_shell, index));
            open.name = "year-report";
            _info.Add(open);
        }

        private void Chip(string key, string text, Color c)
        {
            var x = Kit.Chip(key, text, c);
            x.style.marginRight = 6;
            _info.Add(x);
        }

        /// <summary>The finished chapters with their grade; a tap plays the last page again.</summary>
        private void Verdicts()
        {
            _verdicts.Clear();
            for (int i = 1; i <= Defs.Chapters.Length; i++)
            {
                var r = G.ResultOf(i);
                if (r == null) continue;
                int chapter = i;
                var b = Kit.ActionButton(Defs.Chapters[i - 1].Name + "  " + r.Grade, "icons/star", () => Ending.Play(_shell, null, chapter));
                b.name = "chapter-" + i;
                b.style.marginRight = 6; b.style.marginBottom = 4;
                _verdicts.Add(b);
            }
            // what the running chapter is judged by
            if (G.Year > Game.ChapterEnds[Game.ChapterEnds.Length - 1]) return;
            double goal = Defs.Chapters[G.Chapter - 1].NetWorthGoal, worth = G.NetWorth();
            var p = new Kit.PicProgress("icons/trophy_value", worth >= goal ? Theme.Lime : Theme.Amber, ResearchModel.CompactMoney(worth) + " of " + ResearchModel.CompactMoney(goal));
            p.name = "worth-goal";
            p.style.minHeight = Theme.T.MinTarget;
            p.style.flexGrow = 1;
            p.style.minWidth = 220;
            p.Set((float)Math.Max(0, worth / goal));
            string end = Game.ChapterEnds[G.Chapter - 1].ToString();
            Kit.Tip(p, () => "What the company is worth. This chapter is judged at the end of " + end + ".");
            _verdicts.Add(p);
        }
    }
}
