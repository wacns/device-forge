using System;
using DeviceForge.Client.App;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// The Research preview drawer for the Compact frame (docs/LAYOUT.md §4.3): a tap on a tile selects it and this
    /// panel slides up over the bottom of the grid. Line 1: the tier, its cost and ETA, Close and the Start commit.
    /// Line 2: what it does to the bench design (score, cost, heat, stamina, battery). Line 3: the gate or effect.
    /// A tap never starts research; only [Start] here does. Locked tiers show the reason and no Start.
    /// </summary>
    public sealed class ResearchDrawer : VisualElement
    {
        public Action OnClose;
        public Action<TrackId, int> OnStart;
        public bool IsOpen { get; private set; }
        public TrackId Track { get; private set; }
        public int Tier { get; private set; }
        public readonly float Height;

        private readonly Label _title, _costs, _gate;
        private readonly Button _start;
        private readonly VisualElement _stats;
        private readonly Label[] _caps = new Label[5], _vals = new Label[5];

        private static Game G { get { return Session.G; } }

        public ResearchDrawer(float height)
        {
            Height = height;
            name = "research-drawer";
            AddToClassList("df-card");
            style.position = Position.Absolute;
            style.left = 0; style.right = 0; style.bottom = 0;
            style.maxHeight = height;   // as tall as its lines, so more of the grid stays in view
            style.backgroundColor = Theme.Raised;
            Kit.Border(this, ResearchModel.A(Theme.Amber, 0.45f));
            Kit.Radius(this, Theme.T.Radius);
            style.paddingLeft = style.paddingRight = Theme.T.CardPad;
            style.paddingTop = 4; style.paddingBottom = 8;
            style.display = DisplayStyle.None;

            // line 1: tier and costs, then Close and Start
            var top = new VisualElement();
            top.style.flexDirection = FlexDirection.Row;
            top.style.alignItems = Align.Center;
            top.style.flexShrink = 0;
            var tcol = new VisualElement();
            tcol.style.flexShrink = 1; tcol.style.flexGrow = 1; tcol.style.minWidth = 0;
            _title = Kit.Display("", Theme.FsBig, Theme.Text, true);
            _title.style.whiteSpace = WhiteSpace.NoWrap;
            _title.style.overflow = Overflow.Hidden;
            _title.style.textOverflow = TextOverflow.Ellipsis;
            _title.AddToClassList("df-ellipsis");
            tcol.Add(_title);
            _costs = Kit.Display("", Theme.FsSmall, Theme.TextDim);
            _costs.style.whiteSpace = WhiteSpace.NoWrap;
            _costs.style.overflow = Overflow.Hidden;
            _costs.style.textOverflow = TextOverflow.Ellipsis;
            _costs.AddToClassList("df-ellipsis");
            tcol.Add(_costs);
            top.Add(tcol);
            var close = Kit.IconButton(IconKind.Close, () => OnClose?.Invoke(), null, Theme.TextDim);
            close.name = "drawer-close";
            close.style.marginLeft = Theme.T.GapS;
            top.Add(close);
            _start = Kit.Button("Start", () => { if (IsOpen) OnStart?.Invoke(Track, Tier); }, Kit.BtnKind.Primary);
            _start.name = "drawer-start";
            _start.style.marginLeft = Theme.T.Gap;
            _start.style.maxWidth = 200;
            _start.style.flexShrink = 0;
            top.Add(_start);
            Add(top);

            // line 2: what it does to the bench design
            _stats = new VisualElement();
            _stats.style.flexDirection = FlexDirection.Row;
            _stats.style.marginTop = 4;
            _stats.style.flexShrink = 0;
            string[] caps = { "Score", "Unit cost", "Heat", "Stamina", "Battery" };
            for (int i = 0; i < 5; i++)
            {
                var c = new VisualElement();
                c.style.flexGrow = 1; c.style.flexBasis = 0; c.style.minWidth = 0;
                if (i > 0) { c.style.paddingLeft = 8; c.style.borderLeftWidth = 1; c.style.borderLeftColor = Theme.Hairline; }
                _caps[i] = Kit.Caps(caps[i]);
                c.Add(_caps[i]);
                _vals[i] = Kit.Display("", Theme.Fs, Theme.Text, true);
                _vals[i].style.fontSize = Theme.T.FsFigure;
                _vals[i].style.whiteSpace = WhiteSpace.NoWrap;
                _vals[i].style.overflow = Overflow.Hidden;
                _vals[i].style.textOverflow = TextOverflow.Ellipsis;
                _vals[i].AddToClassList("df-ellipsis");
                c.Add(_vals[i]);
                _stats.Add(c);
            }
            Add(_stats);

            // line 3: the gate (or why it cannot start), wrapping to at most two lines
            _gate = Kit.Text("", Theme.FsSmall, Theme.TextDim);
            _gate.style.marginTop = 4;
            _gate.style.flexShrink = 1;
            _gate.style.overflow = Overflow.Hidden;
            Add(_gate);
        }

        public void Open(TrackId t, int tier)
        {
            bool was = IsOpen;
            Track = t; Tier = tier;
            IsOpen = true;
            style.display = DisplayStyle.Flex;
            Refresh();
            if (!was)
            {
                Tween.SlideUp(this, 40, 0.22f);
            }
        }

        public void Close()
        {
            IsOpen = false;
            style.display = DisplayStyle.None;
        }

        public void Refresh()
        {
            if (!IsOpen || G == null) return;
            var g = G;
            var t = Track;
            var td = Defs.Tier(t, Tier);
            if (td == null) { Close(); return; }
            var def = Defs.Track(t);
            _title.text = "T" + Tier + " · " + def.Name + " " + td.Name;
            _title.style.color = ResearchModel.TrackColor(t);

            int owned = g.S.Tiers[(int)t];
            double cash = g.ResearchCash(t, Tier);
            string costs;
            if (Tier <= owned) costs = Tier == 1 ? "Starting tech" : "Researched";
            else
            {
                costs = td.Rp + " RP · " + Game.Money(cash);
                double sur = g.Surcharge(t) - 1;
                if (sur > 0.0005) costs += " (+" + (sur * 100).ToString("0") + "% focus)";
                int bay = ResearchModel.BayOf(g, t);
                if (bay >= 0 && g.S.Bays[bay].Tier == Tier)
                {
                    var b = g.S.Bays[bay];
                    costs = "In Bay " + (bay + 1) + ": " + b.RpDone.ToString("0") + " of " + td.Rp + " RP";
                }
                else if (ResearchModel.Startable(g, t, Tier))
                {
                    var sim = ResearchModel.Simulate(g, (int)t, Tier);
                    int eta = sim.Eta[sim.Eta.Length - 1];
                    costs += eta > 0 ? " · ~" + ResearchModel.Weeks(eta) : " · no RP coming in";
                }
                if (td.Year > g.Year) costs += " · from " + td.Year;
            }
            _costs.text = costs;

            bool can = ResearchModel.Startable(g, t, Tier);
            bool afford = g.CanSpend(cash);
            _start.style.display = can ? DisplayStyle.Flex : DisplayStyle.None;
            _start.text = "Start · " + ResearchModel.CompactMoney(cash);
            _start.SetEnabled(afford);

            // the design deltas
            var d = ResearchModel.PreviewDesign(g);
            if (d == null)
            {
                for (int i = 0; i < 5; i++) { _vals[i].text = "—"; _vals[i].style.color = Theme.TextFaint; }
            }
            else
            {
                var p = ResearchModel.Compute(g, d, t, Tier);
                Set(0, p.ScoreBefore.ToString("0") + "→" + p.ScoreAfter.ToString("0"), p.ScoreAfter - p.ScoreBefore, 0.05);
                Set(1, "$" + p.Before.UnitCost.ToString("0") + "→" + p.After.UnitCost.ToString("0"), p.Before.UnitCost - p.After.UnitCost, 0.005);
                Set(2, p.After.Heat.ToString("0.00") + " W", p.Before.Heat - p.After.Heat, 0.005);
                Set(3, p.Before.Hours.ToString("0.0") + "→" + p.After.Hours.ToString("0.0") + "h", p.After.Hours - p.Before.Hours, 0.05);
                Set(4, p.Before.BatteryCells + "→" + p.After.BatteryCells, p.After.BatteryCells - p.Before.BatteryCells, 0.5);
            }

            string gate = ResearchPreviewPanel.GateLine(t, td);
            if (can && !afford) gate = "Not enough cash: spending is blocked below the overdraft floor (" + Game.Money(g.OverdraftFloor) + ").";
            else if (can) gate = td.Effect + (d != null ? ". Numbers above: the " + d.Name + " with it fitted." : "");
            _gate.text = gate;
            _gate.style.color = can && !afford ? Theme.Red : Tier <= owned ? Theme.Lime : Theme.TextDim;
        }

        private void Set(int i, string text, double good, double eps)
        {
            _vals[i].text = text;
            _vals[i].style.color = good > eps ? Theme.Lime : good < -eps ? Theme.Red : Theme.Text;
        }
    }
}
