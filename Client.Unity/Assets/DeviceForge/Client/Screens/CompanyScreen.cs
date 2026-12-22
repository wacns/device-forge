using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.SetPieces;
using DeviceForge.Client.Tutorial;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// COMPANY (GAME_DESIGN §11, docs/VISUAL.md §3.7), picture first: the team as a row of faces with a plus on the empty
    /// chair, the two lead seats, three people to hire, the house now and next, and the lab as a shelf of machines. On a phone
    /// these are three tabs (Team, Hire, House); where there is room they are one page. Formulas, salaries and rules are in
    /// sheets and tips.
    /// </summary>
    public sealed class CompanyScreen : Instrument
    {
        public override string Title { get { return "Company"; } }

        private bool _page;            // everything on one page (no tabs)
        private bool _narrow;
        private Vector2 _builtArea;
        private int _tab;
        private VisualElement _tabs;
        private readonly List<VisualElement> _panes = new List<VisualElement>();
        private VisualElement _team, _leads, _hire, _house, _lab;
        private Kit.StatPill _mood, _rp, _pay;
        private string _teamSig, _leadSig, _hireSig, _houseSig, _labSig;
        private Label _newFaces;
        private Kit.PicProgress _goal;
        private RpCurve _curve;
        private ResearchRpCard _curveParts;

        // ---------------------------------------------------------------- figures (mirror Core's formulas)

        private double MoraleEff { get { return G.S.Morale - (G.S.CrunchWeeks > 0 ? 0.1 : 0); } }
        private double NewHireSkill { get { return Math.Min(10, 4 + 0.1 * (G.Year - Defs.StartYear)); } }

        /// <summary>Team skill if the engineer count became n (hiring blends in new people; letting go keeps the average).</summary>
        private double SkillAt(int n)
        {
            int e = G.S.Engineers;
            if (n <= e) return G.S.Skill;
            return (G.S.Skill * (e + 1) + NewHireSkill * (n - e)) / (n + 1);
        }

        private double RpAt(int n) { return Defs.RpPerWeek(n + 1, SkillAt(n), MoraleEff, G.S.LabLevel, G.LeadIn(0) != null); }
        private double PayAt(int n) { return n * Defs.EngineerSalary * (1 + 0.12 * (SkillAt(n) - 4)) * Math.Pow(1.03, G.Year - Defs.StartYear); }
        private int LabCap { get { return 2 * G.S.Facility + 2; } }
        private FacilityDef NextHouse { get { return G.S.Facility < Defs.Facilities.Length ? Defs.Facilities[G.S.Facility] : null; } }

        private string MoodWord()
        {
            double m = MoraleEff;
            return m >= 1.03 ? "Great" : m >= 0.96 ? "Good" : m >= 0.88 ? "Tired" : "Bad";
        }

        // ---------------------------------------------------------------- build

        public override void Build(VisualElement root)
        {
            _panes.Clear();
            _tabs = null; _curve = null; _curveParts = null; _goal = null; _newFaces = null;
            _teamSig = _leadSig = _hireSig = _houseSig = _labSig = null;
            var t = Theme.T;
            var area = _builtArea = Shell.ContentSize;
            _page = area.x >= 880 && area.y >= 540;
            _narrow = area.x < 660;
            root.style.flexDirection = FlexDirection.Column;

            _team = Card("company-team");
            _leads = Card("company-leads");
            _hire = new VisualElement();
            _house = Card(_page ? "company-facility" : "company-house");
            _lab = Card("company-lab");

            var top = Row();
            top.style.flexShrink = 0;
            if (!_page)
            {
                _tabs = Kit.PicTabs(new[] { new PicTab("icons/nav_company", "Team"), new PicTab("people/lead_05", "Hire"), new PicTab("research/facility_1", "House") }, _tab, SelectTab);
                _tabs[2].name = "company-facility";   // the goal "move house" points here
                top.Add(_tabs);
            }
            top.Add(Kit.Spacer());
            _mood = Pill(top, "icons/fx_morale", () => G == null ? "" : "Mood " + MoraleEff.ToString("0.00") + ". It runs from 0.70 to 1.10, drifts back to 1.00, and multiplies the research points." + (G.S.CrunchWeeks > 0 ? " Overtime takes 0.10 off for " + G.S.CrunchWeeks + " more weeks." : ""));
            _rp = Pill(top, "icons/rp", () => G == null ? "" : "Research points made every week. Each launch also brings 10.");
            _pay = Pill(top, "icons/cash", () => G == null ? "" : "Everyone's pay each week: you " + Game.Money(Defs.FounderSalary) + ", " + G.S.Engineers + " engineers " + Game.Money(PayAt(G.S.Engineers)) + ", and your leads.");
            if (_narrow) _pay.style.display = DisplayStyle.None;
            var why = Kit.Why(OpenTeamSheet);
            why.name = "company-why";
            top.Add(why);
            root.Add(top);

            if (_page)
            {
                var scroll = Kit.Scroll();
                scroll.style.marginTop = t.Gap;
                root.Add(scroll);
                var r1 = Pair(_team, _leads);
                scroll.Add(r1);
                _hire.style.marginTop = t.Gap;
                scroll.Add(_hire);
                var r3 = Pair(_house, _lab);
                r3.style.marginTop = t.Gap;
                scroll.Add(r3);
                return;
            }
            var host = new VisualElement();
            host.style.flexGrow = 1;
            host.style.minHeight = 0;
            host.style.marginTop = t.Gap;
            root.Add(host);
            AddPane(host, Pair(_team, _leads));
            AddPane(host, _hire);
            AddPane(host, Pair(_house, _lab));
            ShowPane();
        }

        private static VisualElement Card(string name)
        {
            var c = Kit.Card();
            c.name = name;
            c.style.minWidth = 0;
            return c;
        }

        private static VisualElement Row()
        {
            var r = new VisualElement();
            r.style.flexDirection = FlexDirection.Row;
            r.style.alignItems = Align.Center;
            return r;
        }

        private static VisualElement Pair(VisualElement a, VisualElement b)
        {
            var r = Row();
            r.style.alignItems = Align.Stretch;
            r.style.flexShrink = 0;
            a.style.flexGrow = 1; a.style.flexShrink = 1; a.style.flexBasis = 0;
            b.style.marginLeft = Theme.T.Gap;
            b.style.flexShrink = 0;
            r.Add(a); r.Add(b);
            return r;
        }

        private static Kit.StatPill Pill(VisualElement row, string key, Func<string> tip)
        {
            var p = new Kit.StatPill(key, "", tip, true);
            p.style.minHeight = Theme.T.MinTarget;
            p.style.marginLeft = 6;
            row.Add(p);
            return p;
        }

        private void AddPane(VisualElement host, VisualElement content)
        {
            var pane = Kit.Scroll();
            pane.style.position = Position.Absolute;
            pane.style.left = pane.style.right = pane.style.top = pane.style.bottom = 0;
            pane.contentContainer.style.flexGrow = 1;
            content.style.flexGrow = 1;
            pane.Add(content);
            _panes.Add(pane);
            host.Add(pane);
        }

        /// <summary>Selects a tab (0 Team, 1 Hire, 2 House); nothing where everything is on one page. The smoke runner may call it.</summary>
        public void SelectTab(int i)
        {
            _tab = Mathf.Clamp(i, 0, 2);
            if (_tabs == null) return;
            Kit.SelectTab(_tabs, _tab);
            ShowPane();
            if (_tab == 1) Intro.Show("i_lead");
        }

        private void ShowPane()
        {
            for (int i = 0; i < _panes.Count; i++) _panes[i].style.display = i == _tab ? DisplayStyle.Flex : DisplayStyle.None;
            if (_tab < _panes.Count) Tween.FadeIn(_panes[_tab], 0.14f);
        }

        public override void OnLayout()
        {
            if (Root == null || (Shell.ContentSize - _builtArea).sqrMagnitude < 1) return;
            Root.Clear();
            Build(Root);
            Refresh();
        }

        public override void OnShow() { _teamSig = _leadSig = _hireSig = _houseSig = _labSig = null; }

        public override void Refresh()
        {
            if (G == null || _team == null) return;
            var s = G.S;
            _mood.Set(MoodWord());
            _mood.Picture.style.opacity = MoraleEff < 0.98 ? 0.5f : 1;
            _mood.SetColor(MoraleEff < 0.98 ? Theme.Warn : MoraleEff > 1.02 ? Theme.Lime : Theme.Text);
            _rp.Set("+" + G.RpPerWeek().ToString("0.0") + (_narrow ? "" : " / wk"));
            _pay.Set("−" + Game.Money(G.WeeklyPayroll()) + " / wk");

            string leads = "", cands = "";
            foreach (var l in s.Leads) leads += l.Seat + l.Name + ";";
            foreach (var l in s.Candidates) cands += l.Seat + l.Name + ";";
            string frozen = G.BelowFloor ? "!" : "";
            string why;
            Rebuild(ref _teamSig, s.Engineers + "|" + s.Facility + "|" + s.LabLevel + "|" + MoraleEff.ToString("0.00") + "|" + s.Skill.ToString("0.0") + "|" + G.Year + leads + frozen, BuildTeam);
            Rebuild(ref _leadSig, leads + "|" + s.Facility, BuildLeads);
            Rebuild(ref _hireSig, leads + cands + frozen, BuildHire);
            Rebuild(ref _houseSig, s.Facility + "|" + G.CanUpgradeFacility(out why) + "|" + (s.Life.Revenue >= 1e6), BuildHouse);
            bool canLab = s.LabLevel < LabCap && G.CanSpend(Defs.LabCost(s.LabLevel));
            Rebuild(ref _labSig, s.LabLevel + "|" + s.Facility + "|" + canLab + s.Engineers + MoraleEff.ToString("0.00"), BuildLab);

            int weeks = Math.Max(0, s.CandidatesRefresh - s.Week);
            if (_newFaces != null) _newFaces.text = "New in " + weeks + " wk";
            if (_goal != null) _goal.Set((float)(s.Life.Revenue / 1e6), Game.Money(Math.Min(s.Life.Revenue, 1e6)) + " / $1M");
            if (_curveParts != null && _curveParts.panel != null) { _curveParts.Apply(ResearchModel.Simulate(G)); FillCurve(); }
        }

        private static void Rebuild(ref string sig, string now, Action build)
        {
            if (sig == now) return;
            sig = now;
            build();
        }

        // ---------------------------------------------------------------- the team

        private float FaceSize { get { return Layout.Compact ? (_narrow ? 60 : _builtArea.y > 325 ? (_builtArea.x > 740 ? 86 : 78) : 66) : Theme.T.CardPic; } }
        private float LeadsW { get { return 2 * (FaceSize + (Layout.Compact ? 14 : 26)) + 2 * Theme.T.CardPad + 4; } }

        private static VisualElement Face(VisualElement picture, string label, bool dim = false)
        {
            var f = new VisualElement();
            f.style.alignItems = Align.Center;
            f.style.flexShrink = 0;
            f.Add(picture);
            var l = Kit.Display(label, Theme.FsSmall, Theme.Text, true);
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.marginTop = 2;
            if (dim) l.style.color = Theme.TextDim;
            f.Add(l);
            return f;
        }

        private void BuildTeam()
        {
            _team.Clear();
            var t = Theme.T;
            int e = G.S.Engineers, cap = G.Facility.StaffCap;
            float size = FaceSize, step = size + 8;
            float w = _builtArea.x - 2 * t.Pad - t.Gap - LeadsW - 2 * t.CardPad;
            int room = Mathf.Max(3, Mathf.FloorToInt((w + 8) / step));

            var row = Row();
            row.style.alignItems = Align.FlexStart;
            Action<VisualElement> add = f => { f.style.width = size; f.style.marginRight = 8; row.Add(f); };
            var you = Face(Kit.Portrait("people/founder", size, Theme.Company(G.S.CompanyColor)), "You");
            Kit.Tip(you, () => "You work too, for " + Game.Money(Defs.FounderSalary) + " a week.");
            add(you);
            int free = e < cap ? 1 : 0;
            int shown = Math.Min(e, room - 1 - free);
            bool more = shown < e;
            for (int i = 0; i < shown; i++)
            {
                bool rest = more && i == shown - 1;   // the last face stands for everyone who does not fit
                var f = Face(Kit.Portrait(i % 2 == 0 ? "people/engineer_1" : "people/engineer_2", size), rest ? "+" + (e - shown + 1) : _narrow ? "" : "Engineer");
                Kit.Tip(f, () => e + " engineers, skill " + G.S.Skill.ToString("0.0") + " of 10. Each earns about " + Game.Money(PayAt(e) / Math.Max(1, e)) + " a week.");
                add(f);
            }
            int seats = Math.Min(cap - e, room - 1 - shown);
            for (int i = 0; i < seats; i++)
            {
                bool next = i == 0;
                var pic = Kit.Portrait("people/seat_empty", size, null, null, Theme.W.CardLight);
                if (next)
                {
                    var plus = new Icon(IconKind.Plus, size * 0.36f, Theme.Amber);
                    plus.pickingMode = PickingMode.Ignore;
                    plus.style.position = Position.Absolute;
                    plus.style.right = 0; plus.style.top = 0;
                    pic.Add(plus);
                }
                else pic.style.opacity = 0.4f;
                var f = Face(pic, next ? "Hire" : "", true);
                if (next) { f.name = "hire-engineer"; Kit.Click(f, () => Step(1)); f.SetEnabled(!G.BelowFloor); }
                add(f);
            }
            bool roomy = Layout.Compact && _builtArea.y > 325;
            if (roomy) _team.Add(Kit.Spacer());
            _team.Add(row);
            _team.Add(Kit.Spacer());
            if (roomy) { _team.Add(SkillRow()); _team.Add(Kit.Spacer()); }

            // [−] 2 of 4 [+], and what the next one brings and costs
            var line = Row();
            line.style.flexWrap = Wrap.Wrap;
            line.style.marginTop = t.GapS;
            var seg = Row();
            seg.AddToClassList("df-seg");
            seg.style.marginRight = t.Gap;
            var minus = DeskUi.Round(false, () => Step(-1));
            minus.name = "engineers-less";
            minus.SetEnabled(e > 0);
            seg.Add(DeskUi.Wrap(minus, () => e == 0 ? "" : "Let one engineer go. It costs 4 weeks of pay (" + Game.Money(4 * Defs.EngineerSalary) + "), and points drop to " + RpAt(e - 1).ToString("0.0") + " a week."));
            var count = Kit.Display(e + " / " + cap, Theme.FsBig, Theme.Text, true);
            count.style.minWidth = Layout.Compact ? 62 : 84;
            count.style.unityTextAlign = TextAnchor.MiddleCenter;
            seg.Add(count);
            var plusB = DeskUi.Round(true, () => Step(1));
            plusB.name = "engineers-more";
            plusB.SetEnabled(e < cap && !G.BelowFloor);
            seg.Add(DeskUi.Wrap(plusB, () => e >= cap ? "The " + G.Facility.Name + " is full. A bigger house makes room." : G.BelowFloor ? "No hiring while money is below the lowest allowed." : "Hiring is free. A new engineer has skill " + NewHireSkill.ToString("0.0") + "."));
            line.Add(seg);
            if (e < cap)
            {
                line.Add(Chip("icons/rp", "+" + (RpAt(e + 1) - RpAt(e)).ToString("0.0"), Theme.Lime));
                line.Add(Chip("icons/cash", "−" + Game.Money(PayAt(e + 1) - PayAt(e)) + " / wk", Theme.Warn));
            }
            else line.Add(Chip(ArtKeys.Facility(G.S.Facility), "Full house", Theme.Warn));
            if (_page) { line.Add(Kit.Spacer()); line.Add(SkillRow()); }
            _team.Add(line);
        }

        /// <summary>How good the engineers are, in stars.</summary>
        private VisualElement SkillRow()
        {
            var r = Row();
            r.style.minHeight = Theme.T.MinTarget;
            r.style.alignSelf = Align.FlexStart;
            r.style.flexShrink = 0;
            r.Add(Kit.Pic("icons/fx_skill", 28));
            var l = Kit.Display("Skill", Theme.Fs, Theme.Text, true);
            l.style.marginLeft = 6; l.style.marginRight = 8;
            r.Add(l);
            r.Add(Kit.PicRow("icons/star", (float)G.S.Skill / 2f, 5, 24, 1));
            Kit.Tip(r, () => "Your engineers have skill " + G.S.Skill.ToString("0.0") + " of 10. More skill makes more research points.");
            return r;
        }

        private static VisualElement Chip(string key, string text, Color c)
        {
            var x = Kit.Chip(key, text, c);
            x.style.marginRight = 6;
            return x;
        }

        private void Step(int d)
        {
            int n = G.S.Engineers + d;
            if (n < 0 || n > G.Facility.StaffCap || (d > 0 && G.BelowFloor)) { Sfx.Error(); return; }
            double before = G.RpPerWeek();
            G.SetEngineers(n);
            Sfx.Tick(d > 0 ? 1.1f : 0.9f);
            double diff = G.RpPerWeek() - before;
            Session.Changed();
            Reward.Pop(_team, "icons/rp", Kit.Signed(diff, "0.0") + " a week", diff >= 0 ? Theme.Lime : Theme.Warn);
            if (d < 0) Shell.Toast("One engineer left: " + Game.Money(4 * Defs.EngineerSalary) + " paid", Theme.Warn, "icons/cash");
        }

        // ---------------------------------------------------------------- the leads

        /// <summary>One face for each lead and candidate; hired leads choose first, so no two share one.</summary>
        private Dictionary<Lead, string> Faces()
        {
            var taken = new HashSet<string>();
            var map = new Dictionary<Lead, string>();
            foreach (var l in G.S.Leads) map[l] = ArtKeys.Lead(l.Name, taken);
            foreach (var l in G.S.Candidates) map[l] = ArtKeys.Lead(l.Name, taken);
            return map;
        }

        private void BuildLeads()
        {
            _leads.Clear();
            _leads.style.width = LeadsW;
            var faces = Faces();
            var row = Row();
            row.style.alignItems = Align.FlexStart;
            row.style.justifyContent = Justify.SpaceAround;
            for (int i = 0; i < Defs.LeadSeats.Length; i++)
            {
                int seat = i;
                var l = G.LeadIn(i);
                var info = LeadInfo.Seats[i];
                VisualElement pic;
                if (l != null) pic = Kit.Portrait(faces[l], FaceSize, Theme.Lime, info.Icon);
                else
                {
                    pic = Kit.Portrait("people/seat_empty", FaceSize, null, info.Icon, Theme.W.CardLight);
                    var plus = new Icon(IconKind.Plus, FaceSize * 0.36f, Theme.Amber);
                    plus.pickingMode = PickingMode.Ignore;
                    plus.style.position = Position.Absolute;
                    plus.style.right = 0; plus.style.top = 0;
                    pic.Add(plus);
                }
                var f = Face(pic, info.Short);
                f.name = "lead-seat-" + i;
                f.style.minWidth = FaceSize + 12;
                Kit.Click(f, () => { if (G.LeadIn(seat) != null) OpenLead(seat); else OpenPicker(seat); });
                row.Add(f);
            }
            if (Layout.Compact && _builtArea.y > 325) _leads.Add(Kit.Spacer());
            _leads.Add(row);
            _leads.Add(Kit.Spacer());
            var all = Kit.ActionButton("All seats", null, OpenSeats);
            all.name = "company-seats";
            all.style.marginTop = Theme.T.GapS;
            _leads.Add(all);
        }

        private void OpenLead(int seat)
        {
            var l = G.LeadIn(seat);
            if (l == null) return;
            var t = Theme.T;
            var body = Row();
            body.style.alignItems = Align.FlexStart;
            body.Add(Kit.Portrait(Faces()[l], t.Hero * 0.8f, Theme.Lime, LeadInfo.Seats[seat].Icon));
            var col = new VisualElement();
            col.style.flexGrow = 1; col.style.flexShrink = 1; col.style.minWidth = 0;
            col.style.marginLeft = t.Pad * 1.5f;
            var stars = Kit.PicRow("icons/star", l.Skill / 2f, 5, 26);
            col.Add(stars);
            col.Add(Kit.Text(LeadInfo.SeatName(seat) + ": " + LeadInfo.SeatEffect(seat, l) + ".", Theme.Fs));
            col.Add(TraitRow(l));
            Label v;
            col.Add(DeskUi.PicLine("icons/cash", "Pay each week", out v, () => "$1,500 and $250 more for each skill point. Skill " + l.Skill + " of 10."));
            v.text = Game.Money(LeadInfo.Salary(l));
            col.Add(DeskUi.PicLine("icons/calendar", "Here since", out v));
            v.text = Game.DateString(l.HiredWeek);
            VisualElement sheet = null;
            var b = Kit.ActionButton("Find another", "icons/nav_company", () => { Shell.CloseModal(sheet); OpenPicker(seat); });
            b.style.marginTop = t.Gap;
            b.style.alignSelf = Align.FlexStart;
            col.Add(b);
            body.Add(col);
            sheet = Shell.OpenSheet(l.Name, body, 640);
        }

        private static VisualElement TraitRow(Lead l)
        {
            var row = Row();
            row.style.marginTop = row.style.marginBottom = Theme.T.GapS;
            if (string.IsNullOrEmpty(l.Trait)) return row;
            bool active;
            string te = LeadInfo.TraitEffect(l, out active);
            row.Add(Kit.Chip(LeadInfo.TraitIcon(l.Trait), l.Trait));
            var x = Kit.Dim(te + (active ? "." : ". Comes in a later update."));
            x.style.flexShrink = 1;
            x.style.marginLeft = 8;
            row.Add(x);
            return row;
        }

        /// <summary>All six seats: what each does, who sits there, or the house it needs.</summary>
        private void OpenSeats()
        {
            var body = new VisualElement();
            var faces = Faces();
            for (int i = 0; i < LeadInfo.Seats.Length; i++)
            {
                var info = LeadInfo.Seats[i];
                bool open = LeadInfo.SeatOpen(i);
                var l = open ? G.LeadIn(i) : null;
                var row = Row();
                row.style.minHeight = 60;
                row.Add(Kit.Portrait(l != null ? faces[l] : "people/seat_empty", 52, null, info.Icon));
                var col = new VisualElement();
                col.style.flexShrink = 1; col.style.flexGrow = 1;
                col.style.marginLeft = 12;
                col.Add(Kit.Strong(info.Name + (l != null ? ": " + l.Name : "")));
                col.Add(Kit.Dim(LeadInfo.SeatEffect(i, l) + "."));
                row.Add(col);
                if (!open) row.Add(Kit.Chip("icons/state_lock", info.Opens > 1 ? Defs.Facilities[info.Opens - 1].Name : "Later"));
                body.Add(row);
            }
            Shell.OpenSheet("Lead seats", body, 640);
        }

        // ---------------------------------------------------------------- hiring

        private void BuildHire()
        {
            _hire.Clear();
            var t = Theme.T;
            _hire.Add(Candidates(-1, null));
            var foot = Row();
            foot.style.marginTop = t.GapS + 2;
            foot.style.flexShrink = 0;
            foot.style.justifyContent = Justify.Center;
            var next = Kit.Chip("icons/calendar", "");
            _newFaces = next.Q<Label>("text");
            foot.Add(next);
            _hire.Add(foot);
            foot.style.minHeight = t.MinTarget;
            Kit.Tip(foot, () => "Three people are open to joining. New ones come every 13 weeks, next on " + Game.DateString(G.S.CandidatesRefresh) + ". Hiring is free; pay starts this week.");
        }

        /// <summary>The people who want to join; seat -1: all, else only those for that seat.</summary>
        private VisualElement Candidates(int seat, Action after)
        {
            var faces = Faces();
            var list = new List<int>();
            for (int i = 0; i < G.S.Candidates.Count; i++) if (seat < 0 || G.S.Candidates[i].Seat == seat) list.Add(i);
            if (list.Count == 0) return Kit.Empty("people/seat_empty", "Nobody yet. New faces soon.");
            // the amber button goes to the most skilled person for an empty seat
            int best = -1;
            foreach (int i in list)
            {
                var c = G.S.Candidates[i];
                if ((c.Seat >= Defs.LeadSeats.Length || G.LeadIn(c.Seat) != null)) continue;
                if (best < 0 || c.Skill > G.S.Candidates[best].Skill) best = i;
            }
            var row = Row();
            row.style.alignItems = Align.Stretch;
            row.style.flexGrow = 1;
            row.style.flexShrink = 0;
            for (int k = 0; k < list.Count; k++)
            {
                var c = Candidate(list[k], faces, list[k] == best, after);
                c.style.flexGrow = 1; c.style.flexShrink = 1; c.style.flexBasis = 0;
                c.style.minWidth = 0;
                if (list.Count == 1) c.style.maxWidth = 420;
                c.style.marginLeft = k == 0 ? 0 : Theme.T.Gap;
                row.Add(c);
                Tween.PopIn(c, 0.22f, 0.05f * k);
            }
            return row;
        }

        private VisualElement Candidate(int index, Dictionary<Lead, string> faces, bool best, Action after)
        {
            var l = G.S.Candidates[index];
            var t = Theme.T;
            var info = LeadInfo.Seats[Mathf.Clamp(l.Seat, 0, LeadInfo.Seats.Length - 1)];
            var cur = l.Seat < Defs.LeadSeats.Length ? G.LeadIn(l.Seat) : null;
            var card = Kit.Card();
            card.name = "candidate-" + index;
            var top = Row();
            float size = _narrow ? 64 : Layout.Compact ? 92 : t.CardPic;
            top.Add(Kit.Portrait(faces[l], size, null, info.Icon));
            var col = new VisualElement();
            col.style.flexShrink = 1; col.style.flexGrow = 1; col.style.minWidth = 0;
            col.style.marginLeft = _narrow ? 6 : t.Gap + 2;
            var name = Kit.Display(_narrow ? l.Name.Split(' ')[0] : l.Name, Theme.Fs, Theme.Text, true);
            col.Add(name);
            col.Add(Kit.Dim(info.Short));
            col.Add(Kit.PicRow("icons/star", l.Skill / 2f, 5, _narrow ? 14 : Layout.Compact ? 18 : 22, 1));
            top.Add(col);
            Kit.Tip(top, () => l.Name + ", " + LeadInfo.SeatName(l.Seat) + ", skill " + l.Skill + " of 10. " + LeadInfo.SeatEffect(l.Seat, l) + "." + (cur != null ? " Now: " + cur.Name + ", skill " + cur.Skill + "." : ""));
            card.Add(top);

            var trait = Row();
            trait.style.minHeight = t.MinTarget;
            trait.style.justifyContent = Justify.Center;
            if (_narrow) { trait.Add(Kit.Pic(LeadInfo.TraitIcon(l.Trait), 24)); }
            else trait.Add(Kit.Chip(LeadInfo.TraitIcon(l.Trait), l.Trait));
            bool active;
            string te = LeadInfo.TraitEffect(l, out active);
            Kit.Tip(trait, () => l.Trait + ": " + te + (active ? "." : ". This starts in a later update."));
            card.Add(trait);
            card.Add(Kit.Spacer());

            bool frozen = G.BelowFloor;
            var b = Kit.ActionButton(cur == null ? "Hire" : "Swap", null, () => Hire(l, after), best ? Kit.BtnKind.Primary : Kit.BtnKind.Normal, Game.Money(LeadInfo.Salary(l)) + (_narrow ? "" : " / wk"));
            b.name = "hire-" + index;
            b.SetEnabled(!frozen);
            var wrap = DeskUi.Wrap(b, () => frozen ? "No hiring while money is below the lowest allowed." : cur == null ? "Hiring is free. The price is the pay each week." : l.Name + " would take the seat of " + cur.Name + ".");
            card.Add(wrap);
            return card;
        }

        private void Hire(Lead l, Action after)
        {
            int index = G.S.Candidates.IndexOf(l);
            if (index < 0) return;
            var cur = l.Seat < Defs.LeadSeats.Length ? G.LeadIn(l.Seat) : null;
            string face = Faces()[l];
            Action go = () =>
            {
                string err;
                int at = G.S.Candidates.IndexOf(l);
                if (at >= 0 && G.HireLead(at, out err))
                {
                    Sfx.Stamp();
                    Shell.Toast(l.Name.Split(' ')[0] + " joined!", Theme.Lime, face);
                    after?.Invoke();
                    Session.Changed();
                    if (Shell.TopModal == null) Reward.Pop(_page ? _leads : _hire, face, "Welcome!", Theme.Lime, 56);
                }
                else { Sfx.Error(); Shell.Toast("That did not work", Theme.Red, "icons/state_warn"); }
            };
            if (cur == null) { go(); return; }
            Shell.Alert("Replace " + cur.Name + "?",
                l.Name + " has skill " + l.Skill + ", " + cur.Name + " has " + cur.Skill + ". The pay goes from " + Game.Money(LeadInfo.Salary(cur)) + " to " + Game.Money(LeadInfo.Salary(l)) + " a week.",
                "Replace", go, "Keep " + cur.Name.Split(' ')[0]);
        }

        private void OpenPicker(int seat)
        {
            VisualElement card = null;
            var body = new VisualElement();
            var info = LeadInfo.Seats[seat];
            var say = Row();
            say.Add(Kit.Pic(info.Icon, 40));
            var x = Kit.Text(info.Effect + ".", Theme.Fs);
            x.style.marginLeft = 10; x.style.flexShrink = 1;
            say.Add(x);
            body.Add(say);
            var people = Candidates(seat, () => Shell.CloseModal(card));
            people.style.marginTop = Theme.T.Gap;
            body.Add(people);
            var next = Kit.Chip("icons/calendar", "New faces " + Game.DateString(G.S.CandidatesRefresh));
            next.style.alignSelf = Align.Center;
            next.style.marginTop = Theme.T.Gap;
            body.Add(next);
            card = Shell.OpenSheet(info.Name, body, 900);
            Intro.Show("i_lead");
        }

        // ---------------------------------------------------------------- the house

        private void BuildHouse()
        {
            _house.Clear();
            _goal = null;
            var t = Theme.T;
            var cur = G.Facility;
            var next = NextHouse;
            float pic = _narrow || _builtArea.y < 325 ? 62 : Layout.Compact ? 92 : t.CardPic + 16;

            var row = Row();
            row.style.justifyContent = Justify.Center;
            row.Add(Face(Kit.Pic(ArtKeys.Facility(cur.Tier), pic), cur.Name));
            if (next == null) { _house.Add(row); return; }
            var arrow = new Icon(IconKind.Arrow, 30, Theme.Amber);
            arrow.style.marginLeft = arrow.style.marginRight = _narrow ? 4 : t.Pad;
            row.Add(arrow);
            string why;
            bool can = G.CanUpgradeFacility(out why);
            bool first = G.S.Facility == 1;    // the only move this part of the game has
            var np = Kit.Pic(ArtKeys.Facility(next.Tier), pic);
            var nf = Face(np, next.Name);
            if (!can) np.style.opacity = 0.55f;
            row.Add(nf);
            _house.Add(row);

            var gains = Row();
            gains.style.justifyContent = Justify.Center;
            gains.style.marginTop = t.GapS;
            gains.Add(Chip("icons/nav_company", cur.StaffCap + "→" + next.StaffCap, Theme.Lime));
            gains.Add(Chip("research/bay_busy", cur.Bays + "→" + next.Bays, Theme.Lime));
            if (!_narrow) gains.Add(Chip(ArtKeys.LabLevel(3), (2 * cur.Tier + 2) + "→" + (2 * next.Tier + 2), Theme.Lime));
            var tip = new VisualElement();
            tip.style.minHeight = t.MinTarget;
            tip.style.justifyContent = Justify.Center;
            tip.Add(gains);
            Kit.Tip(tip, () => "More engineers, more desks and more lab levels.");
            _house.Add(tip);

            if (first)
            {
                _goal = new Kit.PicProgress("icons/stat_sales", Theme.Amber, "");
                _goal.style.minHeight = 28;
                if (G.S.Life.Revenue >= 1e6) _goal.SetColor(Theme.Lime);
                _house.Add(_goal);
            }
            _house.Add(Kit.Spacer());
            var act = Row();
            act.style.marginTop = t.GapS;
            var move = Kit.ActionButton(can || first ? "Move" : "Later", can ? null : "icons/state_lock", Move, can ? Kit.BtnKind.Primary : Kit.BtnKind.Normal, first ? Game.Money(next.Cost) : null);
            move.name = "company-move";
            move.style.flexGrow = 1;
            move.SetEnabled(can);
            var wrap = DeskUi.Wrap(move, () => { string w; return G.CanUpgradeFacility(out w) ? "" : first ? w + "." : "The next house comes in a later update."; });
            wrap.style.flexGrow = 1;
            act.Add(wrap);
            act.Add(Kit.Why(OpenHouseSheet));
            _house.Add(act);
            if (can) Tween.Pulse(move, 0.05f, 0.5f);
        }

        private void OpenHouseSheet()
        {
            var cur = G.Facility;
            var next = NextHouse;
            var body = new VisualElement();
            Label v;
            body.Add(DeskUi.PicLine(ArtKeys.Facility(cur.Tier), cur.Name + (cur.Tier == 1 ? ", rent" : ", upkeep"), out v, null, 48));
            v.text = Game.Money(cur.WeeklyCost) + " / wk";
            if (next != null)
            {
                body.Add(DeskUi.PicLine(ArtKeys.Facility(next.Tier), next.Name + ", upkeep", out v, null, 48));
                v.text = Game.Money(next.WeeklyCost) + " / wk";
                body.Add(DeskUi.PicLine("icons/cash", "Price", out v)); v.text = Game.Money(next.Cost);
                body.Add(DeskUi.PicLine("icons/stat_sales", "It opens at", out v)); v.text = next.Unlock;
                body.Add(DeskUi.PicLine("icons/nav_company", "Engineers", out v)); v.text = cur.StaffCap + " → " + next.StaffCap;
                body.Add(DeskUi.PicLine("research/bay_busy", "Research desks", out v)); v.text = cur.Bays + " → " + next.Bays;
                body.Add(DeskUi.PicLine(ArtKeys.LabLevel(3), "Lab levels", out v)); v.text = (2 * cur.Tier + 2) + " → " + (2 * next.Tier + 2);
                for (int i = 0; i < Defs.Venues.Length; i++)
                    if (Defs.Venues[i].MinFacility == next.Tier)
                    {
                        body.Add(DeskUi.PicLine(ArtKeys.Venue(i), "New show: " + Defs.Venues[i].Name, out v, null, 48));
                        v.text = Game.Money(Defs.Venues[i].Cost);
                    }
            }
            Shell.OpenSheet("Your house", body, 560);
        }

        private void Move()
        {
            int from = G.S.Facility;
            string err;
            if (!G.UpgradeFacility(out err)) { Sfx.Error(); Shell.Toast(Words.Short(err), Theme.Red, "icons/state_warn"); return; }
            Session.Changed();
            TierUp.Play(Shell, from, G.S.Facility, null);
        }

        // ---------------------------------------------------------------- the lab shelf

        private void BuildLab()
        {
            _lab.Clear();
            var t = Theme.T;
            int lvl = G.S.LabLevel, cap = LabCap;
            float total = _builtArea.x - 2 * t.Pad;
            float w = Mathf.Floor(total * (_narrow ? 0.42f : 0.44f));
            _lab.style.width = w;
            float inner = w - 2 * t.CardPad;
            int perRow = cap <= 4 ? (Layout.Compact ? 2 : 4) : cap <= 6 ? 3 : 6;
            float pic = Mathf.Clamp(Mathf.Floor(inner / perRow) - 12, 36, Layout.Compact ? (cap <= 4 ? Mathf.Clamp((_builtArea.y - 159) / 2 - 10, 50, 74) : _builtArea.y < 325 ? 56 : 62) : t.CardPic);

            var shelf = new VisualElement();
            shelf.style.flexDirection = FlexDirection.Row;
            shelf.style.flexWrap = Wrap.Wrap;
            shelf.style.justifyContent = Justify.Center;
            shelf.style.alignSelf = Align.Center;
            shelf.style.maxWidth = perRow * (pic + 12) + 2;    // full rows, no single one left over
            for (int i = 1; i <= cap; i++)
            {
                bool own = i <= lvl, next = i == lvl + 1;
                var cell = new VisualElement();
                cell.style.width = pic + 6; cell.style.height = pic + 6;
                cell.style.marginLeft = cell.style.marginRight = 3;
                cell.style.marginBottom = 4;
                cell.style.alignItems = Align.Center;
                cell.style.justifyContent = Justify.Center;
                Kit.Radius(cell, 14);
                cell.style.backgroundColor = ArtKeys.LabLevelGold(i) ? ArtKeys.Money : own || next ? Theme.W.CardLight : Theme.Well;
                if (next) Kit.Border(cell, Theme.W.Accent, 3);
                var p = Kit.Pic(ArtKeys.LabLevel(i), pic - 4);
                p.style.opacity = own ? 1 : next ? 0.8f : 0.5f;
                cell.Add(p);
                if (!next)
                {
                    var c = Kit.Pic(own ? "icons/state_ok" : "icons/state_lock", 20);
                    c.style.position = Position.Absolute;
                    c.style.right = -3; c.style.bottom = -3;
                    cell.Add(c);
                }
                shelf.Add(cell);
            }
            Kit.Tip(shelf, () => "Lab level " + G.S.LabLevel + " of " + LabCap + ". Each level adds 5% to research for good. A bigger house has room for 2 more.");
            _lab.Add(shelf);
            _lab.Add(Kit.Spacer());

            var row = Row();
            row.style.marginTop = t.GapS;
            if (lvl < cap)
            {
                double cost = Defs.LabCost(lvl);
                double gain = Defs.RpPerWeek(G.S.Engineers + 1, G.S.Skill, MoraleEff, lvl + 1, G.LeadIn(0) != null) - G.RpPerWeek();
                bool can = G.CanSpend(cost);
                row.Add(Chip("icons/rp", "+" + gain.ToString("0.0"), Theme.Lime));
                string s;
                bool moveIsAmber = G.CanUpgradeFacility(out s);
                var b = Kit.ActionButton(_narrow ? "Buy" : "Upgrade", null, BuyLab, can && !moveIsAmber && !_page ? Kit.BtnKind.Primary : Kit.BtnKind.Normal, Game.Money(cost));
                b.name = "company-lab-buy";
                b.SetEnabled(can);
                var wrap = DeskUi.Wrap(b, () => can ? "" : "Not enough money.");
                wrap.style.flexGrow = 1;
                row.Add(wrap);
            }
            else row.Add(Chip("icons/state_ok", "Full lab", Theme.Lime));
            _lab.Add(row);
        }

        private void BuyLab()
        {
            string err;
            if (!G.BuyLabLevel(out err)) { Sfx.Error(); Shell.Toast(Words.Short(err), Theme.Red, "icons/state_warn"); return; }
            int lvl = G.S.LabLevel;
            Sfx.Coin();
            Session.Changed();
            Reward.Pop(_lab, ArtKeys.LabLevel(lvl), "+5%", Theme.Lime, 56);
        }

        // ---------------------------------------------------------------- "?": points and people

        /// <summary>Where the points come from, and how much each extra engineer adds (the curve bends, the hatched part needs a bigger house).</summary>
        private void OpenTeamSheet()
        {
            var body = new VisualElement();
            _curveParts = new ResearchRpCard();
            _curveParts.Apply(ResearchModel.Simulate(G));
            body.Add(_curveParts);
            var well = Kit.Well(10);
            well.style.marginTop = Theme.T.Gap;
            _curve = new RpCurve();
            _curve.style.height = Layout.Compact ? 150 : 200;
            _curve.style.marginLeft = _curve.style.marginRight = 10;
            well.Add(_curve);
            var ends = Row();
            ends.style.justifyContent = Justify.SpaceBetween;
            int max = CurveMax();
            ends.Add(Kit.Chip("people/founder", "only you"));
            ends.Add(Kit.Chip("icons/nav_company", max + " engineers"));
            well.Add(ends);
            body.Add(well);
            var line = Kit.Dim("Points a week for each team size. Every new engineer adds a little less.");
            line.style.marginTop = 6;
            body.Add(line);
            Label v;
            body.Add(DeskUi.PicLine("icons/fx_skill", "Team skill", out v, () => "The average of you and your engineers, 1 to 10. New people bring " + NewHireSkill.ToString("0.0") + " this year."));
            v.text = G.S.Skill.ToString("0.0");
            body.Add(DeskUi.PicLine("icons/cash", "Everyone's pay", out v, () => "An engineer earns $900 a week at skill 4, 12% more per skill point, and 3% more every year."));
            v.text = Game.Money(G.WeeklyPayroll()) + " / wk";
            FillCurve();
            Shell.OpenSheet("Your team", body, 640);
            _curve.Animate();
            Intro.Show("i_why");
        }

        private int CurveMax()
        {
            var next = NextHouse;
            int cap = G.Facility.StaffCap;
            return Math.Max(G.S.Engineers, next != null ? Math.Min(next.StaffCap, cap + 8) : cap);
        }

        private void FillCurve()
        {
            if (_curve == null) return;
            var rp = new List<float>();
            for (int n = 0; n <= CurveMax(); n++) rp.Add((float)RpAt(n));
            _curve.Set(rp, G.Facility.StaffCap, G.S.Engineers);
        }
    }
}
