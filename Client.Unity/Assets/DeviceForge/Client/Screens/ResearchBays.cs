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
    /// One research bay (§6.2): the project, a progress ring, the RP a week it gets, its ETA,
    /// priority (Low / Normal / High) and Cancel. An idle bay warns that RP is being lost.
    /// </summary>
    public sealed class ResearchBayCard : VisualElement
    {
        private readonly int _index;
        private readonly Shell _shell;
        private readonly Ring _ring;
        private readonly Label _pct, _caps, _title, _line1, _line2, _idleHint;
        private readonly VisualElement _controls, _info;
        private readonly Button[] _prio = new Button[3];
        private float _shownRing = -1;
        private bool _idle;
        private readonly bool _inSheet;
        private IVisualElementScheduledItem _breathe;
        private int _lastTrack = -2, _lastTier;

        private static Game G { get { return Session.G; } }

        /// <param name="inSheet">In the Compact sheet: the sheet itself has the button that starts a project, so no hint line here.</param>
        public ResearchBayCard(int index, Shell shell, bool inSheet = false)
        {
            _inSheet = inSheet;
            _index = index;
            _shell = shell;
            AddToClassList("df-card");
            Kit.Pad(this, Layout.Wide ? 16 : Theme.T.CardPad);
            Kit.Radius(this, Theme.T.Radius);
            style.flexDirection = FlexDirection.Row;
            style.alignItems = Align.Center;
            style.flexGrow = 1;
            style.flexBasis = 0;
            style.minWidth = Layout.Wide ? 340 : 0;
            style.marginRight = Layout.Wide ? 12 : Theme.T.Gap;

            float ringSize = Layout.Wide ? 100 : Layout.Regular ? 84 : 72;
            var ringHost = new VisualElement();
            ringHost.style.width = ringSize; ringHost.style.height = ringSize;
            ringHost.style.flexShrink = 0;
            _ring = new Ring { Width = 9 };
            _ring.style.position = Position.Absolute;
            _ring.style.left = 0; _ring.style.right = 0; _ring.style.top = 0; _ring.style.bottom = 0;
            ringHost.Add(_ring);
            _pct = Kit.Display("", 22, Theme.Text, true);
            _pct.style.position = Position.Absolute;
            _pct.style.left = 0; _pct.style.right = 0; _pct.style.top = 0; _pct.style.bottom = 0;
            _pct.style.unityTextAlign = TextAnchor.MiddleCenter;
            ringHost.Add(_pct);
            Kit.Tip(ringHost, RingTip);
            Add(ringHost);

            _info = new VisualElement();
            _info.style.flexGrow = 1;
            _info.style.flexShrink = 1;
            _info.style.marginLeft = Theme.T.Pad;
            _info.style.minWidth = 0;
            _caps = Kit.Caps("Bay " + (index + 1));
            _info.Add(_caps);
            _title = Kit.Display("", 20, Theme.Text, true);
            _title.style.marginTop = 2;
            _title.style.whiteSpace = WhiteSpace.NoWrap;
            _title.style.overflow = Overflow.Hidden;
            _title.style.textOverflow = TextOverflow.Ellipsis;
            _info.Add(_title);
            _line1 = Kit.Text("", Theme.FsSmall, Theme.TextDim);
            _line1.style.marginTop = 4;
            Kit.Tip(_line1, RateTip);
            _info.Add(_line1);
            _line2 = Kit.Text("", Theme.FsSmall, Theme.TextDim);
            Kit.Tip(_line2, EtaTip);
            _info.Add(_line2);
            _idleHint = Kit.Text("", Theme.FsSmall, Theme.TextDim);
            _idleHint.style.marginTop = 4;
            _info.Add(_idleHint);

            _controls = new VisualElement();
            _controls.style.flexDirection = FlexDirection.Row;
            _controls.style.alignItems = Align.Center;
            _controls.style.marginTop = Theme.Sp(10);
            _controls.style.flexWrap = Wrap.Wrap;
            var seg = new VisualElement();
            seg.AddToClassList("df-seg");
            seg.style.flexDirection = FlexDirection.Row;
            for (int i = 0; i < 3; i++)
            {
                int p = i;
                var b = Kit.Button(ResearchModel.PriorityNames[i], () => SetPriority(p), Kit.BtnKind.Normal, true);
                b.style.marginRight = Layout.Wide ? 4 : 0;
                b.style.paddingLeft = b.style.paddingRight = 10;
                Kit.Tip(b, () => PriorityTip(p));
                _prio[i] = b;
                seg.Add(b);
            }
            _controls.Add(seg);
            _controls.Add(Kit.Spacer());
            var cancel = Kit.Button("Cancel", ConfirmCancel, Kit.BtnKind.Danger, true);
            Kit.Tip(cancel, () =>
            {
                var bay = Bay;
                return bay == null || bay.Track < 0 ? "" : "Stop this project and get " + Game.Money(bay.CashPaid * 0.5) + " back (half of the " + Game.Money(bay.CashPaid) + " paid).";
            });
            _controls.Add(cancel);
            _info.Add(_controls);
            Add(_info);
        }

        private Bay Bay { get { return G != null && _index < G.S.Bays.Count ? G.S.Bays[_index] : null; } }

        private ResearchModel.BaySim _sim;

        public void Apply(ResearchModel.BaySim sim)
        {
            _sim = sim;
            var bay = Bay;
            if (bay == null) return;
            bool idle = bay.Track < 0;
            if (idle != _idle || _lastTrack == -2) SetIdle(idle);
            _idle = idle;
            if (idle)
            {
                _caps.text = ("Bay " + (_index + 1) + " · idle").ToUpperInvariant();
                _caps.style.color = Theme.Warn;
                _title.text = "Idle: RP is being lost";
                _title.style.color = Theme.Warn;
                double rp = G.RpPerWeek();
                _line1.text = rp.ToString("0.0") + " RP a week goes nowhere until this bay has a project.";
                _line2.text = "";
                _idleHint.text = _inSheet ? "" : Layout.Touch ? "Tap a bright tile, then Start." : "Click a bright tile below to start one.";
                _pct.text = "—";
                _pct.style.color = Theme.Warn;
                _ring.Color = Theme.Warn;
                _ring.Track = ResearchModel.A(Theme.Warn, 0.18f);
                AnimateRing(0);
                _lastTrack = -1;
                return;
            }
            var t = (TrackId)bay.Track;
            var td = Defs.Tier(t, bay.Tier);
            var tc = ResearchModel.TrackColor(t);
            _caps.text = ("Bay " + (_index + 1) + " · " + ResearchModel.PriorityNames[bay.Priority] + " priority").ToUpperInvariant();
            _caps.style.color = Theme.TextDim;
            _title.text = Defs.Track(t).Name + " · " + td.Name;
            _title.style.color = Theme.Text;
            double take = sim != null && _index < sim.FirstWeek.Length ? sim.FirstWeek[_index] : 0;
            int eta = sim != null && _index < sim.Eta.Length ? sim.Eta[_index] : -1;
            _line1.text = bay.RpDone.ToString("0") + " of " + td.Rp + " RP · " + take.ToString("0.0") + " RP/wk here";
            _line2.text = eta > 0 ? "Done in about " + ResearchModel.Weeks(eta) + " (" + Game.DateString(G.S.Week + eta) + ")" : "Stalled: no RP is reaching this bay";
            _line2.style.color = eta > 0 ? Theme.Text : Theme.Warn;
            _idleHint.text = "";
            float v = td.Rp > 0 ? (float)(bay.RpDone / td.Rp) : 0;
            _pct.text = (v * 100).ToString("0") + "%";
            _pct.style.color = Theme.Text;
            _ring.Color = tc;
            _ring.Track = Theme.Hairline;
            if (_lastTrack != bay.Track || _lastTier != bay.Tier) _shownRing = 0;
            AnimateRing(v);
            _lastTrack = bay.Track; _lastTier = bay.Tier;
            for (int i = 0; i < 3; i++) _prio[i].EnableInClassList("df-btn--selected", i == bay.Priority);
        }

        private void SetIdle(bool idle)
        {
            _controls.style.display = idle ? DisplayStyle.None : DisplayStyle.Flex;
            _breathe?.Pause();
            _breathe = null;
            if (idle)
            {
                _breathe = schedule.Execute(() =>
                {
                    float k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2.6f);
                    Kit.Border(this, ResearchModel.A(Theme.Warn, Tween.ReduceMotion ? 0.6f : 0.25f + 0.5f * k));
                }).Every(33);
                style.backgroundColor = ResearchModel.A(Theme.Warn, 0.05f);
            }
            else
            {
                Kit.Border(this, Theme.Hairline);
                style.backgroundColor = Theme.Panel;
                Tween.PopIn(_info, 0.3f);
            }
        }

        private void AnimateRing(float to)
        {
            if (_shownRing < 0) { _shownRing = to; _ring.Value = to; _ring.Redraw(); return; }
            float from = _shownRing;
            _shownRing = to;
            if (Mathf.Abs(from - to) < 0.0005f) { _ring.Value = to; _ring.Redraw(); return; }
            Tween.To(0.7f, k => { _ring.Value = Mathf.Lerp(from, to, k); _ring.Redraw(); }, Tween.OutCubic, null, 0, _ring);
        }

        private void SetPriority(int p)
        {
            if (G == null) return;
            G.SetBayPriority(_index, p);
            Session.Changed();
        }

        private void ConfirmCancel()
        {
            var bay = Bay;
            if (bay == null || bay.Track < 0) return;
            var t = (TrackId)bay.Track;
            var td = Defs.Tier(t, bay.Tier);
            int track = bay.Track, tier = bay.Tier;
            // a small confirm: an Alert on every class (LAYOUT §4.9), the commit (danger) on the right
            _shell.Alert("Stop " + Defs.Track(t).Name + " " + td.Name + "?",
                "You get " + Game.Money(G.CancelRefund(_index)) + " back, half of the " + Game.Money(bay.CashPaid) + " paid at the start. The " + bay.RpDone.ToString("0") + " RP already put into it is kept: starting this tier again resumes from there. The bay goes idle.",
                "Cancel project", () =>
            {
                var b = Bay;
                if (b == null || b.Track != track || b.Tier != tier) return;
                double back = G.CancelRefund(_index), kept = b.RpDone;
                G.CancelResearch(_index);
                Sfx.Thump();
                _shell.Toast(Defs.Track(t).Name + " " + td.Name + " paused. " + Game.Money(back) + " refunded" + (kept > 0 ? ", " + kept.ToString("0") + " RP kept." : "."), Theme.Warn, IconKind.Flask);
                Session.Changed();
            }, "Keep researching", true);
        }

        // ---------------------------------------------------------------- tips

        private string RingTip()
        {
            var bay = Bay;
            if (bay == null) return "";
            if (bay.Track < 0) return "This bay has no project. Research points only count in a bay with a project; the rest of the week's RP is lost.";
            var td = Defs.Tier((TrackId)bay.Track, bay.Tier);
            return bay.RpDone.ToString("0.0") + " of " + td.Rp + " RP done. A project takes at most a third of its RP in one week, so every tier takes 3 weeks or more.";
        }

        private string RateTip()
        {
            var bay = Bay;
            if (bay == null || bay.Track < 0 || _sim == null || G == null) return "";
            var td = Defs.Tier((TrackId)bay.Track, bay.Tier);
            double take = _index < _sim.FirstWeek.Length ? _sim.FirstWeek[_index] : 0;
            double cap = td.Rp / 3.0;
            string s = "Next week this bay gets " + take.ToString("0.0") + " of the " + _sim.Pool.ToString("0.0") + " RP made. Bays split RP by priority: High 50%, Normal 30%, Low 20%, scaled to the bays that are busy.";
            if (take >= cap - 0.05) s += " It is at its cap of " + cap.ToString("0.0") + " RP a week (a third of " + td.Rp + "); the excess spills to other bays.";
            return s;
        }

        private string EtaTip()
        {
            var bay = Bay;
            if (bay == null || bay.Track < 0) return "";
            return "Assumes today's RP a week and priorities stay as they are. When another bay finishes, its share moves here and this ETA shortens.";
        }

        private string PriorityTip(int p)
        {
            if (G == null) return "";
            double wsum = 0;
            int busy = 0;
            for (int i = 0; i < G.S.Bays.Count; i++)
            {
                var b = G.S.Bays[i];
                if (b.Track < 0) continue;
                busy++;
                wsum += ResearchModel.PriorityWeights[i == _index ? p : b.Priority];
            }
            double share = wsum > 0 ? ResearchModel.PriorityWeights[p] / wsum : 1;
            string w = p == 2 ? "50%" : p == 1 ? "30%" : "20%";
            if (busy <= 1) return ResearchModel.PriorityNames[p] + " priority (weight " + w + "). With one busy bay it gets all the RP up to its weekly cap, whatever the priority.";
            return ResearchModel.PriorityNames[p] + " priority (weight " + w + "): this bay would get " + (share * 100).ToString("0") + "% of the RP split.";
        }
    }

    /// <summary>The RP generation card: RP a week and every factor of §6.4.</summary>
    public sealed class ResearchRpCard : VisualElement
    {
        private readonly Label _total, _lost;
        private readonly Label[] _vals = new Label[5];
        private readonly Label[] _keys = new Label[5];
        private readonly Label _next;
        private double _shown = -1;
        private ResearchModel.BaySim _sim;
        private static Game G { get { return Session.G; } }

        /// <param name="fill">In a sheet: take the width given instead of the strip's fixed width.</param>
        public ResearchRpCard(bool fill = false)
        {
            AddToClassList("df-card");
            Kit.Pad(this, Layout.Wide ? 16 : Theme.T.CardPad);
            Kit.Radius(this, Theme.T.Radius);
            if (fill) style.flexGrow = 1;
            else style.width = Layout.Wide ? 420 : 340;
            style.flexShrink = 0;
            style.marginRight = fill ? 0 : Layout.Wide ? 12 : Theme.T.Gap;
            style.flexDirection = FlexDirection.Row;

            var left = new VisualElement();
            left.style.width = Layout.Wide ? 150 : fill ? 150 : 132;
            left.style.flexShrink = 0;
            left.Add(Kit.Caps("RP a week"));
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.marginTop = 6;
            row.style.flexShrink = 0;   // the card is shorter than its neighbour's content: never squash the number
            row.Add(new Icon(IconKind.Flask, 22, Theme.Teal));
            _total = Kit.Display("", 34, Theme.Teal, true);
            _total.style.marginLeft = 6;
            row.Add(_total);
            left.Add(row);
            Kit.Tip(row, () => "RP a week = 4 × heads^0.55 × (0.5 + 0.1 × skill) × morale × (1 + 0.05 × lab level), ×1.10 with a Chief Engineer. " + (Layout.Touch ? "Tap each line for its part." : "Hover each line for its part."));
            _lost = Kit.Text("", Theme.FsTiny, Theme.Warn);
            _lost.style.marginTop = 6;
            _lost.style.flexShrink = 0;
            Kit.Tip(_lost, LostTip);
            left.Add(_lost);
            _next = Kit.Text("", Theme.FsTiny, Theme.TextDim);
            _next.style.marginTop = 4;
            _next.style.flexShrink = 0;
            Kit.Tip(_next, () => "Headcount has diminishing returns (heads^0.55): each engineer adds a little less than the last. Hire on the Company screen.");
            left.Add(_next);
            Add(left);

            var right = new VisualElement();
            right.style.flexGrow = 1;
            right.style.marginLeft = Layout.Wide ? 14 : 10;
            right.style.borderLeftWidth = 1;
            right.style.borderLeftColor = Theme.Hairline;
            right.style.paddingLeft = Layout.Wide ? 14 : 10;
            string[] keys = { "Team", "Skill", "Morale", "Lab level", "Chief Engineer" };
            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                var r = new VisualElement();
                r.style.flexDirection = FlexDirection.Row;
                r.style.alignItems = Align.Center;
                r.style.height = fill && Layout.Touch ? 36 : Layout.Compact ? 26 : 23;   // a sheet has the room for finger-sized rows
                _keys[i] = Kit.Text(keys[i], Theme.FsTiny, Theme.TextDim);
                r.Add(_keys[i]);
                r.Add(Kit.Spacer());
                _vals[i] = Kit.Display("", 14, Theme.Text);
                r.Add(_vals[i]);
                Kit.Tip(r, () => LineTip(idx));
                right.Add(r);
            }
            Add(right);
        }

        public void Apply(ResearchModel.BaySim sim)
        {
            if (G == null) return;
            _sim = sim;
            var b = ResearchModel.Breakdown(G);
            if (_shown < 0) _total.text = b.Total.ToString("0.0");
            else if (Math.Abs(_shown - b.Total) > 0.01) Tween.Count(_total, _shown, b.Total, v => v.ToString("0.0"), _total);
            _shown = b.Total;
            _keys[0].text = "Team · " + b.Heads + (b.Heads == 1 ? " head" : " heads");
            _vals[0].text = b.Base.ToString("0.00") + " RP";
            _keys[1].text = "Skill · " + G.S.Skill.ToString("0.0");
            _vals[1].text = "×" + b.SkillF.ToString("0.00");
            _keys[2].text = "Morale" + (b.Crunch ? " · crunch" : "");
            _vals[2].text = "×" + b.Morale.ToString("0.00");
            _vals[2].style.color = b.Morale < 0.995 ? Theme.Warn : b.Morale > 1.005 ? Theme.Lime : Theme.Text;
            _keys[3].text = "Lab level · " + G.S.LabLevel;
            _vals[3].text = "×" + b.LabF.ToString("0.00");
            _keys[4].text = "Chief Engineer";
            _vals[4].text = b.Chief ? "×1.10" : "none";
            _vals[4].style.color = b.Chief ? Theme.Lime : Theme.TextFaint;
            if (sim != null && sim.Lost > 0.05)
            {
                _lost.text = sim.Lost.ToString("0.0") + " RP lost next week";
                _lost.style.display = DisplayStyle.Flex;
            }
            else _lost.style.display = DisplayStyle.None;
            _next.text = b.AtCap ? "Staff at the " + G.Facility.Name + "'s cap" : "Next hire: " + Kit.Signed(b.NextEngineer, "0.0") + " RP/wk";
        }

        private string LostTip()
        {
            if (_sim == null || G == null) return "";
            bool anyBusy = false;
            foreach (var b in G.S.Bays) if (b.Track >= 0) anyBusy = true;
            if (!anyBusy) return "No bay has a project, so all " + _sim.Pool.ToString("0.0") + " RP made next week is lost. Start a project.";
            return "Every busy bay is at its weekly cap (a third of its project's RP), so " + _sim.Lost.ToString("0.0") + " RP has nowhere to go. Start a project in a free bay to use it.";
        }

        private string LineTip(int i)
        {
            if (G == null) return "";
            var b = ResearchModel.Breakdown(G);
            switch (i)
            {
                case 0: return "4 × heads^0.55 = 4 × " + b.Heads + "^0.55 = " + b.Base.ToString("0.00") + ". Heads are your " + G.S.Engineers + " engineers plus you, the founder. Leads are not counted here.";
                case 1: return "Pool skill " + G.S.Skill.ToString("0.0") + " (head-weighted average, 1 to 10): 0.5 + 0.1 × skill = ×" + b.SkillF.ToString("0.00") + ". New hires this year join at skill " + Math.Min(10, 4 + 0.1 * (G.Year - Defs.StartYear)).ToString("0.0") + ".";
                case 2: return "Morale runs 0.7 to 1.1 and drifts back toward 1.0 by 1% a week." + (b.Crunch ? " Crunch takes 0.10 off for " + G.S.CrunchWeeks + " more weeks." : "") + " Awards and products rated 8 or more lift it.";
                case 3: return "Lab level " + G.S.LabLevel + ": +5% RP per level. The next level costs " + Game.Money(Defs.LabCost(G.S.LabLevel)) + " (Company screen); this facility allows up to level " + (2 * G.S.Facility + 2) + ".";
                default: return b.Chief ? "Your Chief Engineer adds 10% to RP a week (and a small bonus on every axis)." : "No Chief Engineer. Hiring one adds 10% to RP a week (Company screen).";
            }
        }
    }

    /// <summary>The focus surcharge meter (§6.5): each track's share of the last 52 weeks' research cash against a fair share.</summary>
    public sealed class ResearchFocusCard : VisualElement
    {
        private readonly Kit.Bar[] _bars = new Kit.Bar[6];
        private readonly Label[] _share = new Label[6];
        private readonly Label[] _sur = new Label[6];
        private readonly Label _caption;
        private readonly bool _short;   // the narrow tablet card: the total is in the tip
        private static Game G { get { return Session.G; } }

        /// <param name="fill">In a sheet: as tall as its rows (never squashed), with taller rows for a finger.</param>
        public ResearchFocusCard(bool fill = false)
        {
            AddToClassList("df-card");
            Kit.Pad(this, Layout.Wide ? 14 : Theme.T.CardPad);
            Kit.Radius(this, Theme.T.Radius);
            if (fill) style.flexShrink = 0;   // a zero basis here would flatten the card to nothing in the sheet's column
            else { style.flexGrow = 1; style.flexBasis = 0; }
            style.minWidth = fill ? 0 : Layout.Wide ? 380 : 260;
            _short = !fill && !Layout.Wide;
            var head = new VisualElement();
            head.style.flexDirection = FlexDirection.Row;
            head.style.alignItems = Align.Center;
            var cap = Kit.Caps(fill ? "Share of research cash" : "Focus surcharge");
            cap.style.flexShrink = 0;
            head.Add(cap);
            head.Add(Kit.Spacer());
            _caption = Kit.Text("", Theme.FsTiny, Theme.TextFaint);
            _caption.style.whiteSpace = WhiteSpace.NoWrap;
            head.Add(_caption);
            Kit.Tip(head, () => G == null ? "" : "Research cash costs more on a track that takes more than its fair share: 1 + (share − 1 / open tracks). Share is over the last 52 weeks; open tracks are those with a tier you could start. RP is never surcharged.");
            Add(head);
            for (int i = 0; i < 6; i++)
            {
                var t = (TrackId)i;
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.height = fill && Layout.Touch ? 30 : Layout.Compact ? 24 : Layout.Regular ? 20 : 18;
                row.style.marginTop = i == 0 ? 6 : 0;
                var name = Kit.Display(Defs.Track(t).Name, 13, Theme.TextDim);
                name.style.width = Layout.Wide ? 74 : 80;
                row.Add(name);
                _bars[i] = new Kit.Bar(ResearchModel.TrackColor(t), 6);
                _bars[i].style.flexGrow = 1;
                row.Add(_bars[i]);
                _share[i] = Kit.Display("", 13, Theme.TextDim);
                _share[i].style.width = 46;
                _share[i].style.unityTextAlign = TextAnchor.MiddleRight;
                row.Add(_share[i]);
                _sur[i] = Kit.Display("", 13, Theme.Warn, true);
                _sur[i].style.width = 52;
                _sur[i].style.unityTextAlign = TextAnchor.MiddleRight;
                row.Add(_sur[i]);
                Kit.Tip(row, () => G == null ? "" : ResearchModel.SurchargeLine(G, t));
                Add(row);
            }
        }

        public void Apply()
        {
            if (G == null) return;
            int open = G.OpenTracks();
            double total = 0;
            for (int i = 0; i < 6; i++)
            {
                var t = (TrackId)i;
                double share = ResearchModel.FocusShare(G, t, out total);
                _bars[i].SetValue((float)share);
                _bars[i].SetMarker(1f / open);
                _share[i].text = total > 0 ? (share * 100).ToString("0") + "%" : "—";
                double sur = G.Surcharge(t) - 1;
                _sur[i].text = sur > 0.0005 ? "+" + (sur * 100).ToString("0") + "%" : "0%";
                _sur[i].style.color = sur > 0.0005 ? Theme.Warn : Theme.TextFaint;
            }
            _caption.text = total > 0 && _short ? "fair share " + (100.0 / open).ToString("0") + "%" : total > 0 ? Game.Money(total) + " in 52 wks · fair share " + (100.0 / open).ToString("0") + "%" : "Nothing spent yet";
        }
    }
}
