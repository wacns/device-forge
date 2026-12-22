using System;
using DeviceForge.Client.App;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>A step's picture inside its progress ring, or the empty desk.</summary>
    public sealed class ResearchRing : VisualElement
    {
        private readonly Ring _ring;
        private readonly Picture _pic;
        private readonly float _size;
        private float _shown = -1;
        private int _key = -1;

        public ResearchRing(float size)
        {
            _size = size;
            pickingMode = PickingMode.Ignore;
            style.width = size; style.height = size;
            style.flexShrink = 0;
            style.alignItems = Align.Center;
            style.justifyContent = Justify.Center;
            _ring = new Ring { Width = Mathf.Max(5, size * 0.1f), Track = Theme.Well };
            _ring.pickingMode = PickingMode.Ignore;
            _ring.style.position = Position.Absolute;
            _ring.style.left = _ring.style.right = _ring.style.top = _ring.style.bottom = 0;
            Add(_ring);
            _pic = Kit.Pic("research/bay_idle", size);
            Add(_pic);
        }

        /// <summary>track -1: a free desk (done: with the gift of the step that was just finished).</summary>
        public void Set(int track, int tier, float progress, bool done = false)
        {
            bool busy = track >= 0;
            int key = busy ? track * 16 + tier : done ? 1000 : 1001;
            _ring.style.display = busy ? DisplayStyle.Flex : DisplayStyle.None;
            if (key != _key)
            {
                bool first = _key < 0;
                _key = key;
                _shown = -1;
                _pic.Key = busy ? ArtKeys.Tier(track, tier) : done ? "research/bay_done" : "research/bay_idle";
                _pic.style.width = _pic.style.height = busy ? _size * 0.66f : _size;
                _ring.Color = Theme.Lime;
                if (!first) Tween.PopIn(_pic, 0.25f);
            }
            float to = Mathf.Clamp01(progress);
            if (_shown < 0 || panel == null) { _shown = to; Tween.Cancel(_ring); _ring.Value = to; _ring.Redraw(); return; }
            if (Mathf.Abs(_shown - to) < 0.0005f) return;
            float from = _shown;
            _shown = to;
            Tween.To(0.7f, k => { _ring.Value = Mathf.Lerp(from, to, k); _ring.Redraw(); }, Tween.OutCubic, null, 0, _ring);
        }
    }

    /// <summary>
    /// One desk on top of the Research screen: the empty desk with Pick, or the step's picture in its ring with the weeks
    /// left. A tap on a busy desk opens its sheet (pace and stop).
    /// </summary>
    public sealed class ResearchDesk : VisualElement
    {
        private readonly int _index;
        private readonly ResearchRing _ring;
        private readonly Label _title;
        private readonly VisualElement _weeks;
        private readonly Label _weeksText;
        private readonly Button _pick;
        private bool _done, _quiet;

        public ResearchDesk(int index, float height, Action onPick, Action onOpen)
        {
            _index = index;
            var t = Theme.T;
            name = index == 0 ? "research-bays" : "research-desk-" + (index + 1);
            AddToClassList("df-card");
            AddToClassList("df-card--hover");
            Kit.Pad(this, 0);
            Kit.Radius(this, t.Radius);
            style.height = height;
            style.flexDirection = FlexDirection.Row;
            style.alignItems = Align.Center;
            style.flexShrink = 1; style.flexGrow = 1; style.flexBasis = 0;
            style.minWidth = 0;
            style.maxWidth = Layout.Compact ? 300 : 380;
            style.marginRight = t.Gap;
            style.paddingLeft = 4; style.paddingRight = 6;
            _ring = new ResearchRing(height - 8);
            Add(_ring);
            var words = new VisualElement();
            words.pickingMode = PickingMode.Ignore;
            words.style.flexShrink = 1; words.style.flexGrow = 1; words.style.minWidth = 0;
            words.style.marginLeft = 6;
            _title = Kit.Display("", Theme.FsSmall, Theme.Text, true);
            _title.style.whiteSpace = WhiteSpace.NoWrap;
            _title.style.overflow = Overflow.Hidden;
            _title.style.textOverflow = TextOverflow.Ellipsis;
            _title.AddToClassList("df-ellipsis");
            words.Add(_title);
            _weeks = new VisualElement();
            _weeks.style.flexDirection = FlexDirection.Row;
            _weeks.style.alignItems = Align.Center;
            _weeks.Add(Kit.Pic("icons/stat_time", 18));
            _weeksText = Kit.Display("", Theme.FsSmall, Theme.Text);
            _weeksText.style.marginLeft = 4;
            _weeksText.style.whiteSpace = WhiteSpace.NoWrap;
            _weeks.Add(_weeksText);
            words.Add(_weeks);
            Add(words);
            _pick = Kit.Button("Pick", onPick, Kit.BtnKind.Primary);
            _pick.name = "desk-pick";
            _pick.style.flexShrink = 0;
            _pick.RegisterCallback<ClickEvent>(e => e.StopPropagation());   // the desk around it has a tap of its own
            Add(_pick);
            Kit.Click(this, () => { if (Bay != null && Bay.Track < 0) onPick(); else onOpen(); });
        }

        private Bay Bay { get { var g = Session.G; return g != null && _index < g.S.Bays.Count ? g.S.Bays[_index] : null; } }

        /// <summary>A step was finished here this week: the gift stays on the desk until the next one starts.</summary>
        public void MarkDone() { _done = true; }

        /// <summary>One amber button at a time: Pick steps back while the drawer shows Start.</summary>
        public void Quiet(bool quiet) { _quiet = quiet; _pick.EnableInClassList("df-btn--primary", !quiet); }

        public void Apply(ResearchModel.BaySim sim, bool canPick)
        {
            var bay = Bay;
            if (bay == null) return;
            bool idle = bay.Track < 0;
            if (!idle) _done = false;
            var td = idle ? null : Defs.Tier((TrackId)bay.Track, bay.Tier);
            _ring.Set(bay.Track, bay.Tier, td != null && td.Rp > 0 ? (float)(bay.RpDone / td.Rp) : 0, _done);
            _title.text = idle ? "Free desk" : ResearchModel.PlainName((TrackId)bay.Track, bay.Tier);
            _pick.style.display = idle && canPick ? DisplayStyle.Flex : DisplayStyle.None;
            _weeks.style.display = idle ? DisplayStyle.None : DisplayStyle.Flex;
            int eta = !idle && sim != null && _index < sim.Eta.Length ? sim.Eta[_index] : -1;
            _weeksText.text = eta > 0 ? eta + (eta == 1 ? " week" : " weeks") : "stuck";
            // a short desk (two of them on the smallest phones) shows the empty desk and Pick, no words
            _title.style.display = idle && canPick && layout.width > 1 && layout.width < 170 ? DisplayStyle.None : DisplayStyle.Flex;
            Quiet(_quiet);
        }
    }

    /// <summary>A desk in the desks sheet: the ring, weeks left, points, the pace (slow, normal, fast) and Stop.</summary>
    public sealed class ResearchBayCard : VisualElement
    {
        private static readonly string[] Pace = { "Slow", "Normal", "Fast" };
        private readonly int _index;
        private readonly Shell _shell;
        private readonly ResearchRing _ring;
        private readonly Label _title;
        private readonly VisualElement _figures, _controls;
        private readonly Kit.StatPill _weeks, _points, _rate;
        private readonly Button[] _prio = new Button[3];
        private ResearchModel.BaySim _sim;

        private static Game G { get { return Session.G; } }
        private Bay Bay { get { return G != null && _index < G.S.Bays.Count ? G.S.Bays[_index] : null; } }

        public ResearchBayCard(int index, Shell shell)
        {
            _index = index;
            _shell = shell;
            var t = Theme.T;
            AddToClassList("df-card");
            Kit.Pad(this, t.CardPad - 2);
            Kit.Radius(this, t.Radius);
            style.flexDirection = FlexDirection.Row;
            style.alignItems = Align.Center;
            style.flexShrink = 0;
            _ring = new ResearchRing(Layout.Compact ? 96 : 120);
            Add(_ring);
            var info = new VisualElement();
            info.style.flexGrow = 1; info.style.flexShrink = 1; info.style.minWidth = 0;
            info.style.marginLeft = t.Pad;
            _title = Kit.Display("", Theme.FsBig, Theme.Text, true);
            info.Add(_title);
            _figures = new VisualElement();
            _figures.style.flexDirection = FlexDirection.Row;
            _figures.style.flexWrap = Wrap.Wrap;
            _weeks = Fig("icons/stat_time", () => "Weeks left with today's team and paces. When another desk finishes, its points move here and this gets shorter.");
            _points = Fig("icons/rp", () => "Research points done and needed. One desk uses at most a third of a step in a week, so every step takes 3 weeks or more.");
            _rate = Fig("icons/stat_profit", RateTip);
            info.Add(_figures);
            _controls = new VisualElement();
            _controls.style.flexDirection = FlexDirection.Row;
            _controls.style.flexWrap = Wrap.Wrap;
            _controls.style.marginTop = t.GapS;
            var seg = new VisualElement();
            seg.AddToClassList("df-seg");
            seg.style.flexDirection = FlexDirection.Row;
            seg.style.marginRight = t.Pad;
            for (int i = 0; i < 3; i++)
            {
                int p = i;
                var b = Kit.Button(Pace[i], () => { if (G == null) return; G.SetBayPriority(_index, p); Session.Changed(); }, Kit.BtnKind.Normal, true);
                b.style.marginRight = 4;
                Kit.Tip(b, () => PaceTip(p));
                _prio[i] = b;
                seg.Add(b);
            }
            _controls.Add(seg);
            var stop = Kit.ActionButton("Stop", "icons/act_remove", ConfirmCancel);
            stop.name = "desk-stop";
            _controls.Add(stop);
            info.Add(_controls);
            Add(info);
        }

        private Kit.StatPill Fig(string key, Func<string> tip)
        {
            var s = new Kit.StatPill(key, "", tip);
            s.style.minHeight = Theme.T.MinTarget;
            s.style.marginRight = Theme.T.Pad;
            _figures.Add(s);
            return s;
        }

        public void Apply(ResearchModel.BaySim sim)
        {
            _sim = sim;
            var bay = Bay;
            if (bay == null) return;
            bool idle = bay.Track < 0;
            _controls.style.display = _figures.style.display = idle ? DisplayStyle.None : DisplayStyle.Flex;
            var td = idle ? null : Defs.Tier((TrackId)bay.Track, bay.Tier);
            _ring.Set(bay.Track, bay.Tier, td != null && td.Rp > 0 ? (float)(bay.RpDone / td.Rp) : 0);
            _title.text = idle ? "Free desk" : ResearchModel.PlainName((TrackId)bay.Track, bay.Tier);
            if (idle) return;
            int eta = _index < sim.Eta.Length ? sim.Eta[_index] : -1;
            _weeks.Set(eta > 0 ? eta + " wk" : "stuck");
            _points.Set(bay.RpDone.ToString("0") + " / " + td.Rp);
            _rate.Set("+" + (_index < sim.FirstWeek.Length ? sim.FirstWeek[_index] : 0).ToString("0.0") + " / wk");
            for (int i = 0; i < 3; i++) _prio[i].EnableInClassList("df-btn--selected", i == bay.Priority);
        }

        private void ConfirmCancel()
        {
            var bay = Bay;
            if (bay == null || bay.Track < 0) return;
            int track = bay.Track, tier = bay.Tier;
            string what = ResearchModel.PlainName((TrackId)track, tier);
            _shell.Alert("Stop " + what + "?",
                "You get " + Game.Money(G.CancelRefund(_index)) + " back, half of what you paid. The " + bay.RpDone.ToString("0") + " points already done are kept.",
                "Stop it", () =>
                {
                    var b = Bay;
                    if (b == null || b.Track != track || b.Tier != tier) return;
                    double back = G.CancelRefund(_index);
                    G.CancelResearch(_index);
                    Sfx.Thump();
                    _shell.Toast(what + " stopped: " + Game.Money(back) + " back", Theme.Warn, "research/bay_idle");
                    Session.Changed();
                }, "Keep going", true);
        }

        private string RateTip()
        {
            var bay = Bay;
            if (bay == null || bay.Track < 0 || _sim == null) return "";
            double cap = Defs.Tier((TrackId)bay.Track, bay.Tier).Rp / 3.0;
            double take = _index < _sim.FirstWeek.Length ? _sim.FirstWeek[_index] : 0;
            return "Next week this desk gets " + take.ToString("0.0") + " of the " + _sim.Pool.ToString("0.0") + " points made. The desks share by pace: fast 50, normal 30, slow 20."
                + (take >= cap - 0.05 ? " It is at its limit of " + cap.ToString("0.0") + " a week; the rest goes to other desks." : "");
        }

        private string PaceTip(int p)
        {
            if (G == null) return "";
            double sum = 0;
            int busy = 0;
            for (int i = 0; i < G.S.Bays.Count; i++)
            {
                var b = G.S.Bays[i];
                if (b.Track < 0) continue;
                busy++;
                sum += ResearchModel.PriorityWeights[i == _index ? p : b.Priority];
            }
            if (busy <= 1) return Pace[p] + ": with one busy desk it gets all the points anyway.";
            return Pace[p] + ": this desk would get " + (ResearchModel.PriorityWeights[p] / sum * 100).ToString("0") + "% of the points.";
        }
    }

    /// <summary>Where research points come from: the total, then people, skill, mood, lab and chief, each as a picture line.</summary>
    public sealed class ResearchRpCard : VisualElement
    {
        private readonly Label _total, _lost, _next;
        private readonly VisualElement _lostRow;
        private readonly Label[] _vals = new Label[5];
        private double _shown = -1;
        private ResearchModel.BaySim _sim;
        private static Game G { get { return Session.G; } }

        public ResearchRpCard()
        {
            var t = Theme.T;
            style.flexDirection = FlexDirection.Row;
            style.flexShrink = 0;
            var left = Kit.Card();
            left.style.alignItems = Align.Center;
            left.style.justifyContent = Justify.Center;
            left.style.width = Layout.Compact ? 170 : 220;
            left.style.flexShrink = 0;
            left.style.marginRight = t.Gap;
            left.Add(Kit.Pic("icons/rp", Layout.Compact ? 72 : 96));
            _total = Kit.Display("", Theme.FsTitle, Theme.Text, true);
            left.Add(_total);
            left.Add(Kit.Dim("each week"));
            _lostRow = Kit.Chip("icons/state_warn", "", Theme.Warn);
            _lost = _lostRow.Q<Label>("text");
            _lostRow.style.marginTop = 6;
            left.Add(_lostRow);
            var next = Kit.Chip("icons/nav_company", "");
            _next = next.Q<Label>("text");
            next.style.marginTop = 6;
            left.Add(next);
            Kit.Tip(left, () => LostTip() + "One more engineer would add " + ResearchModel.Breakdown(G).NextEngineer.ToString("0.0") + " a week. Hire on the Company screen.");
            Add(left);
            var right = new VisualElement();
            right.style.flexGrow = 1; right.style.flexShrink = 1; right.style.minWidth = 0;
            string[] keys = { "icons/nav_company", "icons/fx_skill", "icons/fx_morale", ArtKeys.LabLevel(Math.Max(1, G.S.LabLevel)), "people/seat_empty" };
            string[] words = { "People", "Skill", "Mood", "Lab", "Chief" };
            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                right.Add(DeskUi.PicLine(keys[i], words[i], out _vals[i], () => LineTip(idx)));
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
            _vals[0].text = b.Heads + "  =  " + b.Base.ToString("0.0");
            _vals[1].text = "×" + b.SkillF.ToString("0.00");
            _vals[2].text = "×" + b.Morale.ToString("0.00");
            _vals[2].style.color = b.Morale < 0.995 ? Theme.Warn : b.Morale > 1.005 ? Theme.Lime : Theme.Text;
            _vals[3].text = "×" + b.LabF.ToString("0.00");
            _vals[4].text = b.Chief ? "×1.10" : "none";
            bool lost = sim != null && sim.Lost > 0.05;
            _lostRow.style.display = lost ? DisplayStyle.Flex : DisplayStyle.None;
            if (lost) _lost.text = sim.Lost.ToString("0.0") + " wasted";
            _next.text = b.AtCap ? "Full" : "+" + b.NextEngineer.ToString("0.0");
        }

        private string LostTip()
        {
            if (_sim == null || _sim.Lost <= 0.05) return "";
            foreach (var b in G.S.Bays) if (b.Track >= 0) return _sim.Lost.ToString("0.0") + " points have nowhere to go next week: the busy desks are at their limit. ";
            return "No desk is busy, so all " + _sim.Pool.ToString("0.0") + " points are wasted next week. ";
        }

        private static string LineTip(int i)
        {
            if (G == null) return "";
            var b = ResearchModel.Breakdown(G);
            switch (i)
            {
                case 0: return "Your " + G.S.Engineers + " engineers and you: 4 × " + b.Heads + "^0.55 = " + b.Base.ToString("0.00") + ". Each new person adds a little less than the one before.";
                case 1: return "Average skill " + G.S.Skill.ToString("0.0") + " of 10: 0.5 + 0.1 × skill.";
                case 2: return "Mood runs from 0.7 to 1.1 and drifts back to 1.0." + (b.Crunch ? " Overtime takes 0.10 off for " + G.S.CrunchWeeks + " more weeks." : "") + " Trophies and phones rated 8 or more lift it.";
                case 3: return "Lab level " + G.S.LabLevel + ": 5% more per level. The next one costs " + Game.Money(Defs.LabCost(G.S.LabLevel)) + " on the Company screen.";
                default: return b.Chief ? "Your Chief Engineer adds 10%." : "No Chief Engineer yet. One adds 10%.";
            }
        }
    }

    /// <summary>Balance between the six tracks: each one's share of the last year's research money against a fair share.</summary>
    public sealed class ResearchFocusCard : VisualElement
    {
        private readonly Kit.Bar[] _bars = new Kit.Bar[6];
        private readonly Label[] _sur = new Label[6];
        private static Game G { get { return Session.G; } }

        public ResearchFocusCard()
        {
            var t = Theme.T;
            style.flexDirection = FlexDirection.Row;
            style.alignItems = Align.Center;
            style.flexShrink = 0;
            var pic = Kit.Pic("research/surcharge", Layout.Compact ? 130 : 180);
            pic.style.marginRight = t.Pad;
            Add(pic);
            var well = Kit.Well();
            well.style.flexGrow = 1; well.style.flexShrink = 1; well.style.minWidth = 0;
            for (int i = 0; i < 6; i++)
            {
                var tr = (TrackId)i;
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.height = Theme.T.MinTarget;
                row.Add(Kit.Pic(ArtKeys.Track(tr), 36));
                _bars[i] = new Kit.Bar(ArtKeys.TrackColor(tr), 14, Theme.Hex(0x2C2950));
                _bars[i].style.flexGrow = 1;
                _bars[i].style.marginLeft = 8;
                row.Add(_bars[i]);
                _sur[i] = Kit.Display("", Theme.Fs, Theme.Text, true);
                _sur[i].style.width = 60;
                _sur[i].style.unityTextAlign = TextAnchor.MiddleRight;
                row.Add(_sur[i]);
                Kit.Tip(row, () => G == null ? "" : ResearchModel.SurchargeLine(G, tr));
                well.Add(row);
            }
            Add(well);
        }

        public void Apply()
        {
            if (G == null) return;
            int open = G.OpenTracks();
            for (int i = 0; i < 6; i++)
            {
                double total;
                var t = (TrackId)i;
                _bars[i].SetValue((float)ResearchModel.FocusShare(G, t, out total));
                _bars[i].SetMarker(1f / open);
                double sur = G.Surcharge(t) - 1;
                _sur[i].text = sur > 0.0005 ? "+" + (sur * 100).ToString("0") + "%" : "+0%";
                _sur[i].style.color = sur > 0.0005 ? Theme.Warn : Theme.TextDim;
            }
        }
    }
}
