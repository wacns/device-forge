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
    /// COMPANY (docs/DEPTH.md 1 and 7.4), picture first. Team: a card for everybody with face, job, energy and skills, a plus on
    /// the free desk, and the two badges. Door: who would like to work here. Building: now and next with what it adds, and the
    /// lab. Tabs on a phone; one page where there is room.
    /// </summary>
    public sealed class CompanyScreen : Instrument
    {
        public override string Title { get { return "Company"; } }

        private bool _page, _narrow;
        private Vector2 _builtArea;
        private static int _tab;
        private VisualElement _tabs, _team, _door, _building, _doorDot;
        private ScrollView _scroll;
        private readonly List<ScrollView> _panes = new List<ScrollView>();
        private Kit.StatPill _mood, _rp, _pay;
        private string _teamSig, _doorSig, _buildSig;
        private Game _builtFor;

        private double Mood { get { return G.S.Morale - (G.S.CrunchWeeks > 0 ? G.CrunchRpMorale : 0); } }
        private static int LabCapOf(int building) { return 2 * building + 2; }   // docs/DEPTH.md 1.7; Game.BuyLabLevel checks it

        /// <summary>Opens Company on a tab: 0 Team, 1 Door, 2 Building.</summary>
        public static void Focus(Shell shell, int tab)
        {
            if (shell == null) return;
            _tab = Mathf.Clamp(tab, 0, 2);
            shell.Show(ScreenId.Company);
            var s = shell.CurrentScreen as CompanyScreen;
            if (s != null) s.SelectTab(tab);
        }

        // ---------------------------------------------------------------- build

        public override void Build(VisualElement root)
        {
            _panes.Clear();
            _tabs = null; _scroll = null;
            _teamSig = _doorSig = _buildSig = null;
            var t = Theme.T;
            var area = _builtArea = Shell.ContentSize;
            _page = area.x >= 1100 && area.y >= 620;
            _narrow = area.x < 660;
            root.style.flexDirection = FlexDirection.Column;
            _team = Named("company-team"); _door = Named("company-door"); _building = Named("company-building");

            var top = TeamKit.Row();
            top.style.flexShrink = 0;
            if (!_page)
            {
                _tabs = Kit.PicTabs(new[] { new PicTab("icons/nav_company", "Team"), new PicTab("icons/act_ask", "Door"), new PicTab("research/facility_2", "Building") }, _tab, SelectTab);
                string[] names = { "company-tab-team", "company-tab-door", "company-tab-building" };
                for (int i = 0; i < 3; i++) _tabs[i].name = names[i];
                _doorDot = Dot();
                _tabs[1].Add(_doorDot);
                top.Add(_tabs);
            }
            else _doorDot = null;
            top.Add(Kit.Spacer());
            _mood = Pill(top, "icons/fx_morale", () => G == null ? "" : "Mood x" + Mood.ToString("0.00") + ". It multiplies the points and drifts back to 1.00." + (G.S.CrunchWeeks > 0 ? " Overtime costs mood for " + G.S.CrunchWeeks + " more weeks." : ""));
            _rp = Pill(top, "icons/rp", () => G == null ? "" : "Points a week from everybody on Ideas.");
            _pay = Pill(top, "icons/cash", () => G == null ? "" : "Everybody's pay each week. A better skill costs more; prices rise 3% a year.");
            if (_narrow) _pay.style.display = DisplayStyle.None;
            var why = Kit.Why(() => PointsSheet.Open(Shell));
            why.name = "company-why";
            top.Add(why);
            root.Add(top);

            if (_page)
            {
                _scroll = Kit.Scroll();
                _scroll.style.marginTop = t.Gap;
                foreach (var part in new[] { _team, _door, _building }) { part.style.marginBottom = t.Gap * 1.5f; _scroll.Add(part); }
                root.Add(_scroll);
                return;
            }
            var host = new VisualElement();
            host.style.flexGrow = 1;
            host.style.minHeight = 0;
            host.style.marginTop = t.Gap;
            root.Add(host);
            foreach (var part in new[] { _team, _door, _building })
            {
                var pane = Kit.Scroll();
                pane.style.position = Position.Absolute;
                pane.style.left = pane.style.right = pane.style.top = pane.style.bottom = 0;
                pane.contentContainer.style.flexGrow = 1;
                part.style.flexGrow = 1;
                pane.Add(part);
                _panes.Add(pane);
                host.Add(pane);
            }
            ShowPane();
        }

        private static VisualElement Named(string name) { var e = new VisualElement(); e.name = name; e.style.flexShrink = 0; return e; }

        private static VisualElement Dot()
        {
            var d = new VisualElement();
            d.pickingMode = PickingMode.Ignore;
            d.style.position = Position.Absolute;
            d.style.right = 3; d.style.top = 3;
            d.style.minWidth = 18; d.style.height = 18;
            d.style.alignItems = Align.Center; d.style.justifyContent = Justify.Center;
            d.style.backgroundColor = Theme.Amber;
            Kit.Radius(d, 9);
            var l = Kit.Display("", Theme.FsTiny, Theme.OnAmber, true);
            l.pickingMode = PickingMode.Ignore;
            d.Add(l);
            return d;
        }

        private static Kit.StatPill Pill(VisualElement row, string key, Func<string> tip)
        {
            var p = new Kit.StatPill(key, "", tip, true);
            p.style.minHeight = Theme.T.MinTarget;
            p.style.marginLeft = 6;
            row.Add(p);
            return p;
        }

        /// <summary>Selects a tab (0 Team, 1 Door, 2 Building); on one page it scrolls there.</summary>
        public void SelectTab(int i)
        {
            _tab = Mathf.Clamp(i, 0, 2);
            if (_tabs != null) { Kit.SelectTab(_tabs, _tab); ShowPane(); return; }
            var part = _tab == 0 ? _team : _tab == 1 ? _door : _building;
            if (_scroll != null) _scroll.schedule.Execute(() => { if (part.panel != null) _scroll.scrollOffset = new Vector2(0, part.layout.y); }).StartingIn(40);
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

        public override void OnShow() { _teamSig = _doorSig = _buildSig = null; }

        public override void Refresh()
        {
            if (G == null || _team == null) return;
            if (_builtFor != G) { _builtFor = G; _teamSig = _doorSig = _buildSig = null; }
            var s = G.S;
            double m = Mood;
            _mood.Set(m >= 1.03 ? "Great" : m >= 0.96 ? "Good" : m >= 0.88 ? "Tired" : "Bad");
            _mood.SetColor(m < 0.96 ? Theme.Warn : m >= 1.03 ? Theme.Lime : Theme.Text);
            _rp.Set(TeamKit.Signed(G.RpPerWeek()) + (_narrow ? "" : " / wk"));
            _pay.Set("−" + ResearchModel.CompactMoney(G.WeeklyPayroll()) + " / wk");
            var door = G.AtTheDoor();
            if (_doorDot != null)
            {
                bool call = door.Count > 0 && G.TeamSize < G.TeamCap;
                _doorDot.style.display = call ? DisplayStyle.Flex : DisplayStyle.None;
                ((Label)_doorDot[0]).text = door.Count.ToString();
            }

            // a week that passes must not take a button away from under a finger: each part is only built again when it differs
            if (_teamSig != null && TeamKit.FingerHolds(Root, Refresh)) return;
            string team = s.Facility + "|" + door.Count + "|";
            foreach (var p in G.Team())
                team += p.Id + ":" + p.Job + ":" + p.Target + ":" + Math.Round(p.Energy) + ":" + string.Join(",", p.Skill) + ":" + p.Badge + ":" + p.Talent + ":" + p.Talent2 + ":" + WeeksOn(p) + ";";
            Rebuild(ref _teamSig, team, BuildTeam);
            string why;
            string at = G.CanHire(out why) + "|" + (s.People.NextDoor - s.Week) + "|" + G.TeamSize + "|" + G.TeamCap + "|";
            foreach (var p in door) at += p.Id + ":" + G.CanSpend(G.HireFee(p)) + ";";
            Rebuild(ref _doorSig, at, BuildDoor);
            string build = s.Facility + "|" + G.CanUpgradeFacility(out why) + "|" + s.LabLevel + "|" + (s.LabLevel < LabCapOf(s.Facility) && G.CanSpend(Defs.LabCost(s.LabLevel)));
            if (s.Facility < Defs.Facilities.Length) build += "|" + (int)(Math.Min(1, s.Life.Revenue / Defs.Facilities[s.Facility].OpensAt) * 200);
            Rebuild(ref _buildSig, build, BuildBuilding);
        }

        private static void Rebuild(ref string sig, string now, Action build)
        {
            if (sig == now) return;
            sig = now;
            build();
        }

        // ---------------------------------------------------------------- the team

        /// <summary>Weeks this person is still at what they do; 0 on Ideas.</summary>
        private int WeeksOn(Person p)
        {
            if (p.Job == (int)Job.Rest) return Math.Max(1, p.Until - G.S.Week);
            if (p.Job == (int)Job.Breakthrough) { foreach (var pr in G.S.Tech.Projects) if (pr.Id == p.Target) return G.WeeksLeft(pr); return 0; }
            return G.HeldWeeks(p);
        }

        private void BuildTeam()
        {
            _team.Clear();
            var t = Theme.T;
            _team.Add(Seats());
            var list = G.Team();
            int free = Math.Max(0, G.TeamCap - G.TeamSize);
            float width = _builtArea.x - 2 * t.Pad - (Layout.Touch ? 0 : 10);
            float gap = Layout.Compact ? 6 : t.Gap;
            int cols = Layout.Compact ? Mathf.Clamp(Mathf.FloorToInt(width / 148), 3, 6) : Mathf.Clamp(Mathf.FloorToInt(width / 210), 4, 7);
            float w = Mathf.Floor((width - (cols - 1) * gap) / cols) - 0.5f;
            var grid = TeamKit.Row();
            grid.name = "team-grid";
            grid.style.flexWrap = Wrap.Wrap;
            grid.style.alignItems = Align.Stretch;
            grid.style.marginTop = gap;
            int n = 0;
            Action<VisualElement> add = c =>
            {
                c.style.width = w;
                c.style.marginRight = ++n % cols == 0 ? 0 : gap;
                c.style.marginBottom = gap;
                grid.Add(c);
            };
            foreach (var p in list) add(PersonTile(p, w));
            for (int i = 0; i < Math.Min(free, 1); i++) add(EmptyTile(free));
            _team.Add(grid);
        }

        private VisualElement PersonTile(Person p, float w)
        {
            var c = new VisualElement();
            c.name = "team-" + p.Id;
            c.AddToClassList("df-card");
            c.AddToClassList("df-card--hover");
            Kit.Pad(c, 6);
            var top = TeamKit.Row();
            float size = Mathf.Min(Layout.Compact ? 58 : 84, w * 0.42f);
            top.Add(TeamKit.Face(p, size));
            var col = new VisualElement();
            col.style.marginLeft = 6;
            col.style.flexGrow = 1; col.style.flexShrink = 1; col.style.minWidth = 0;
            var name = Kit.Display(Game.FirstName(p), Theme.Fs, Theme.Text, true);
            name.style.whiteSpace = WhiteSpace.NoWrap;
            col.Add(name);
            int weeks = WeeksOn(p);
            double ideas = G.IdeasPerWeek(p);
            var job = p.Job == (int)Job.Ideas ? Kit.Chip("icons/rp", TeamKit.Signed(ideas), Theme.Lime) : Kit.Chip(TeamKit.JobIcon((Job)p.Job), weeks >= 999 ? "waits" : weeks + " wk");
            job.style.alignSelf = Align.FlexStart;
            job.style.marginTop = 2;
            col.Add(job);
            top.Add(col);
            c.Add(top);
            var energy = TeamKit.EnergyBar(p, w - 24);
            energy.style.marginTop = 5;
            energy.style.backgroundColor = Theme.Well;
            energy.style.paddingLeft = 4; energy.style.paddingRight = 4;
            energy.style.height = 22;
            Kit.Radius(energy, 8);
            c.Add(energy);
            var skills = TeamKit.SkillDots(p, 18);
            skills.style.marginTop = 5;
            skills.style.justifyContent = Justify.Center;
            c.Add(skills);
            if (p.Badge >= 0) Corner(c, TeamKit.BadgeIcon(p.Badge));
            else if (G.TalentChoices(p.Id).Length > 0) Corner(c, "icons/state_new");
            c.Query<VisualElement>().ForEach(x => { if (x != c) x.pickingMode = PickingMode.Ignore; });
            int id = p.Id;
            Kit.Click(c, () => PersonCard.Open(Shell, id));
            return c;
        }

        private static void Corner(VisualElement c, string key)
        {
            var b = Kit.Pic(key, 26);
            b.style.position = Position.Absolute;
            b.style.right = 0; b.style.top = 0;
            c.Add(b);
        }

        /// <summary>The next free desk, with a plus: to the door.</summary>
        private VisualElement EmptyTile(int free)
        {
            var c = new VisualElement();
            c.name = "team-empty";
            c.AddToClassList("df-card");
            c.AddToClassList("df-card--hover");
            Kit.Pad(c, 6);
            c.style.alignItems = Align.Center;
            c.style.justifyContent = Justify.Center;
            c.style.minHeight = Layout.Compact ? 124 : 170;
            c.Add(Kit.Pic("people/seat_empty", Layout.Compact ? 54 : 84));
            var row = TeamKit.Row(Justify.Center);
            row.Add(new Icon(IconKind.Plus, 20, Theme.Amber));
            var l = Kit.Display(free + (free == 1 ? " free desk" : " free desks"), Theme.FsSmall, Theme.Text, true);
            l.style.marginLeft = 4;
            row.Add(l);
            c.Add(row);
            c.Query<VisualElement>().ForEach(x => { if (x != c) x.pickingMode = PickingMode.Ignore; });
            Kit.Click(c, () => TeamDoor.Open(Shell));
            return c;
        }

        // ---------------------------------------------------------------- the two badges

        private static readonly string[] SeatEffects = { "Inventing takes 10% less", "Boxes a week sooner, 10% fewer faults" };

        private VisualElement Seats()
        {
            var row = TeamKit.Row();
            row.name = "company-leads";
            for (int i = 0; i < Defs.BadgeNames.Length; i++)
            {
                int seat = i;
                var who = G.Badge(i);
                var c = new VisualElement();
                c.name = "seat-" + i;
                c.AddToClassList("df-card");
                c.AddToClassList("df-card--hover");
                Kit.Pad(c, 2);
                c.style.paddingLeft = 6; c.style.paddingRight = 8;
                c.style.flexDirection = FlexDirection.Row;
                c.style.alignItems = Align.Center;
                c.style.minHeight = 48;
                c.style.flexGrow = 1; c.style.flexShrink = 1; c.style.flexBasis = 0; c.style.minWidth = 0;
                c.style.marginLeft = i == 0 ? 0 : (Layout.Compact ? 6 : Theme.T.Gap);
                c.Add(Kit.Pic(TeamKit.BadgeIcon(i), 34));
                var col = new VisualElement();
                col.style.marginLeft = 6;
                col.style.flexGrow = 1; col.style.flexShrink = 1; col.style.minWidth = 0;
                col.Add(Kit.Display(Defs.BadgeNames[i] + (who != null ? ": " + Game.FirstName(who) : ""), Theme.Fs, Theme.Text, true));
                if (!_narrow) col.Add(Kit.Dim(SeatEffects[i], Theme.FsTiny));
                c.Add(col);
                if (who != null) c.Add(Kit.Portrait(TeamKit.FaceKey(who), 38, TeamKit.SkillColor(Game.BestSkill(who))));
                else c.Add(new Icon(IconKind.Plus, 22, Theme.Amber));
                c.Query<VisualElement>().ForEach(x => { if (x != c) x.pickingMode = PickingMode.Ignore; });
                Kit.Click(c, () => OpenSeat(seat));
                row.Add(c);
            }
            return row;
        }

        /// <summary>Who wears a badge: tap a face; tap the wearer to take it back.</summary>
        private void OpenSeat(int seat)
        {
            var body = new VisualElement();
            body.name = "seat-sheet";
            var say = TeamKit.Row();
            say.Add(Kit.Pic(TeamKit.BadgeIcon(seat), 40));
            var x = Kit.Text(SeatEffects[seat] + ". They earn 50% more.", Theme.Fs);
            x.style.marginLeft = 10; x.style.flexShrink = 1;
            say.Add(x);
            body.Add(say);
            var faces = TeamKit.Row();
            faces.style.flexWrap = Wrap.Wrap;
            faces.style.marginTop = Theme.T.Gap;
            VisualElement sheet = null;
            foreach (var p in G.Team())
            {
                int id = p.Id;
                bool on = p.Badge == seat;
                var f = new VisualElement();
                f.name = "seat-face-" + id;
                f.AddToClassList("df-card");
                f.AddToClassList("df-card--hover");
                f.EnableInClassList("df-card--selected", on);
                Kit.Pad(f, 4);
                f.style.width = 104;
                f.style.alignItems = Align.Center;
                f.style.marginRight = 6; f.style.marginBottom = 6;
                f.Add(TeamKit.Face(p, 68));
                f.Add(Kit.Display(Game.FirstName(p), Theme.Fs, Theme.Text, true));
                f.Add(Kit.Chip("icons/cash", ResearchModel.CompactMoney(G.WeeklyPay(p)) + " / wk"));
                if (p.Badge >= 0) Corner(f, TeamKit.BadgeIcon(p.Badge));
                f.Query<VisualElement>().ForEach(e => { if (e != f) e.pickingMode = PickingMode.Ignore; });
                Kit.Click(f, () =>
                {
                    G.SetBadge(id, on ? -1 : seat);
                    Shell.CloseModal(sheet);
                    Sfx.Stamp();
                    Shell.Toast(on ? "The " + Defs.BadgeNames[seat] + " badge is free" : Game.FirstName(G.PersonById(id)) + ": " + Defs.BadgeNames[seat], Theme.Lime, TeamKit.BadgeIcon(seat));
                    Session.Changed();
                });
                faces.Add(f);
            }
            body.Add(faces);
            sheet = Shell.OpenSheet(Defs.BadgeNames[seat] + " badge", body, 720);
        }

        // ---------------------------------------------------------------- the door

        private void BuildDoor()
        {
            _door.Clear();
            TeamDoor.Fill(Shell, _door, null);
        }

        // ---------------------------------------------------------------- the building

        private void BuildBuilding()
        {
            _building.Clear();
            var t = Theme.T;
            var row = TeamKit.Row();
            row.style.alignItems = Align.Stretch;
            row.style.flexGrow = 1;
            var house = House();
            house.style.flexGrow = 1; house.style.flexShrink = 1; house.style.flexBasis = 0; house.style.minWidth = 0;
            row.Add(house);
            var lab = LabShelf();
            lab.style.width = Length.Percent(_narrow ? 34 : 32);
            lab.style.flexShrink = 0;
            lab.style.marginLeft = t.Gap;
            row.Add(lab);
            _building.Add(row);
        }

        private VisualElement House()
        {
            var t = Theme.T;
            var card = Kit.Card();
            card.name = "company-facility";
            Kit.Pad(card, Mathf.Max(6, t.CardPad - 4));
            var cur = G.Facility;
            var next = cur.Tier < Defs.Facilities.Length ? Defs.Facilities[cur.Tier] : null;

            // the whole road, garage to campus
            var road = TeamKit.Row(Justify.Center);
            bool low = _builtArea.y < 345;
            float small = _narrow || low ? 34 : Layout.Compact ? 44 : 72, big = _narrow || low ? 56 : Layout.Compact ? 84 : 140;
            foreach (var f in Defs.Facilities)
            {
                bool here = f.Tier == cur.Tier, then = next != null && f.Tier == next.Tier;
                var p = new VisualElement();
                p.style.alignItems = Align.Center;
                p.style.marginLeft = p.style.marginRight = _narrow ? 2 : 6;
                var pic = Kit.Pic(ArtKeys.Facility(f.Tier), here || then ? big : small);
                pic.style.opacity = f.Tier <= cur.Tier ? 1 : then ? 0.75f : 0.35f;
                p.Add(pic);
                if (here || then) p.Add(Kit.Display(f.Name, Theme.FsSmall, here ? Theme.Text : Theme.TextDim, true));
                road.Add(p);
                if (here && then == false && next != null) { var a = new Icon(IconKind.Arrow, 24, Theme.Amber); road.Add(a); }
            }
            card.Add(road);

            var gains = TeamKit.Row(Justify.Center);
            gains.style.flexWrap = Wrap.Wrap;
            gains.style.marginTop = 4;
            var to = next ?? cur;
            Gain(gains, "icons/nav_company", "Desks", cur.People, to.People);
            Gain(gains, "icons/job_big", "Inventions", cur.Projects, to.Projects);
            Gain(gains, "icons/job_phone", "Phones", cur.Phones, to.Phones);
            Gain(gains, "icons/rp", "Points", "x" + cur.PointsX.ToString("0.0"), "x" + to.PointsX.ToString("0.0"));
            Gain(gains, "icons/stat_stock", "Boxes a week", Game.Units(cur.FreeCapacity), Game.Units(to.FreeCapacity));
            Gain(gains, "icons/calendar", "Upkeep", ResearchModel.CompactMoney(cur.WeeklyCost), ResearchModel.CompactMoney(to.WeeklyCost), true);
            card.Add(gains);
            card.Add(Kit.Spacer());
            if (next == null) { card.Add(Centre(Kit.Chip("icons/state_ok", "The biggest there is", Theme.Lime))); return card; }

            string why;
            bool can = G.CanUpgradeFacility(out why), open = G.S.Life.Revenue >= next.OpensAt;
            if (!open)
            {
                var goal = new Kit.PicProgress("icons/stat_sales", Theme.Amber, ResearchModel.CompactMoney(G.S.Life.Revenue) + " of " + ResearchModel.CompactMoney(next.OpensAt) + " sold");
                goal.name = "build-goal";
                goal.Set((float)(G.S.Life.Revenue / next.OpensAt));
                goal.style.minHeight = 28;
                goal.style.marginTop = 4;
                card.Add(goal);
            }
            Button b = null;
            b = Kit.ActionButton(open ? "Move in" : "Later", open ? null : "icons/state_lock", () => Move(b), can ? Kit.BtnKind.Primary : Kit.BtnKind.Normal, ResearchModel.CompactMoney(next.Cost));
            b.name = "build-upgrade";
            b.style.marginTop = 5;
            if (!can) b.style.opacity = 0.6f;
            card.Add(b);
            return card;
        }

        private static VisualElement Centre(VisualElement e) { e.style.alignSelf = Align.Center; return e; }

        private void Gain(VisualElement row, string key, string words, int a, int b) { Gain(row, key, words, a.ToString(), b.ToString()); }
        private void Gain(VisualElement row, string key, string words, string a, string b, bool cost = false)
        {
            var c = TeamKit.Row();
            c.style.backgroundColor = Theme.Well;
            Kit.Radius(c, 9);
            c.style.paddingLeft = 5; c.style.paddingRight = 8;
            c.style.height = 30;
            c.style.marginRight = 5; c.style.marginTop = 4;
            c.Add(Kit.Pic(key, 24));
            if (!Layout.Compact) { var w = Kit.Dim(words, Theme.FsTiny); w.style.marginLeft = 4; c.Add(w); }
            var l = Kit.Display(a == b ? a : a + " → " + b, Theme.FsSmall, a == b ? Theme.Text : cost ? Theme.Warn : Theme.Lime, true);
            l.style.marginLeft = 5;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            c.Add(l);
            var hit = new VisualElement();
            hit.style.minHeight = Theme.T.MinTarget;
            hit.style.justifyContent = Justify.Center;
            hit.style.marginTop = hit.style.marginBottom = -4;
            hit.Add(c);
            Kit.Tip(hit, () => words + ": " + a + (a == b ? "" : " now, " + b + " after moving"));
            row.Add(hit);
        }

        private void Move(VisualElement at)
        {
            int from = G.S.Facility;
            string err;
            if (!G.UpgradeFacility(out err))
            {
                Sfx.Error();
                Tween.Shake(at);
                var next = from < Defs.Facilities.Length ? Defs.Facilities[from] : null;
                Reward.Pop(at, "icons/state_lock", next == null ? "The biggest" : G.S.Life.Revenue < next.OpensAt ? "Sell " + ResearchModel.CompactMoney(next.OpensAt) + " in all first" : "Costs " + ResearchModel.CompactMoney(next.Cost), Theme.Warn, 28);
                return;
            }
            Session.Changed();
            TierUp.Play(Shell, from, G.S.Facility, null);
        }

        // ---------------------------------------------------------------- the lab

        private VisualElement LabShelf()
        {
            var t = Theme.T;
            int lvl = G.S.LabLevel, cap = LabCapOf(G.S.Facility);
            var card = Kit.Card();
            card.name = "company-lab";
            Kit.Pad(card, Mathf.Max(6, t.CardPad - 4));
            card.style.alignItems = Align.Stretch;
            float pic = _narrow ? 52 : Layout.Compact ? (_builtArea.y < 325 ? 64 : 84) : 130;
            card.Add(Centre(Kit.Pic(ArtKeys.LabLevel(Math.Max(1, lvl)), pic)));
            var n = Kit.Display("Lab " + lvl + " of " + cap, Theme.Fs, Theme.Text, true);
            n.style.unityTextAlign = TextAnchor.MiddleCenter;
            card.Add(n);
            var bar = new Kit.Bar(Theme.Violet, 10);
            bar.style.marginTop = 4;
            bar.SetValue(cap > 0 ? lvl / (float)cap : 0);
            card.Add(bar);
            var chip = Centre(Kit.Chip("icons/rp", "+" + 5 * lvl + "%" + (lvl < cap ? " → +" + 5 * (lvl + 1) + "%" : ""), Theme.Lime));
            chip.style.marginTop = 6;
            card.Add(chip);
            card.Add(Kit.Spacer());
            if (lvl >= cap) { card.Add(Centre(Kit.Chip("icons/state_ok", G.S.Facility < Defs.Facilities.Length ? "Full for this house" : "Full lab", Theme.Lime))); return card; }
            double cost = Defs.LabCost(lvl);
            bool can = G.CanSpend(cost);
            string why;
            Button b = null;
            b = Kit.ActionButton(_narrow ? "" : "Upgrade", null, () => BuyLab(b), can && !G.CanUpgradeFacility(out why) ? Kit.BtnKind.Primary : Kit.BtnKind.Normal, ResearchModel.CompactMoney(cost));
            b.name = "lab-upgrade";
            b.style.marginTop = 5;
            if (!can) b.style.opacity = 0.6f;
            card.Add(b);
            return card;
        }

        private void BuyLab(VisualElement at)
        {
            string err;
            if (!G.BuyLabLevel(out err))
            {
                Sfx.Error();
                Tween.Shake(at);
                Reward.Pop(at, "icons/cash", "Not enough money", Theme.Warn, 28);
                return;
            }
            Sfx.Coin();
            Session.Changed();
            Reward.Pop(_building, ArtKeys.LabLevel(G.S.LabLevel), "+5%", Theme.Lime, 56, true);
        }
    }
}
