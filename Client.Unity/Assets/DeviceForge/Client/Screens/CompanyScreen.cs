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
    /// Company (GAME_DESIGN §11.1, §11.2, §6.4, §13.2): lead seats 3 x 2 and the candidates on the
    /// left; the engineer stepper with the RP curve and the lab level on the right; the facility strip
    /// along the bottom. Structure rebuilds only when leads, candidates or the facility change;
    /// numbers update in place every week.
    /// </summary>
    public sealed class CompanyScreen : Instrument
    {
        public override string Title { get { return "Company"; } }

        private VisualElement _leadGrid, _candidates, _facility;
        private Label _leadNote, _candNote;
        private string _leadSig, _candSig, _facSig;
        private readonly List<Action> _binders = new List<Action>();

        // engineers
        private Label _engCount, _engCap, _skill, _morale, _payroll, _rpNow, _nextLine, _rpTop;
        private Button _minus, _plus;
        private RpCurve _curve;
        private VisualElement _formula;
        // lab
        private Label _labTitle, _labLine, _labCost;
        private Pips _labPips;
        private Button _labBuy;
        private VisualElement _labBuyWrap;
        private int _shownEngineers = -1, _shownLab = -1;

        // ---------------------------------------------------------------- model helpers (mirror Core's formulas)

        private double MoraleEff { get { return G.S.Morale - (G.S.CrunchWeeks > 0 ? 0.1 : 0); } }
        private double NewHireSkill { get { return Math.Min(10, 4 + 0.1 * (G.Year - Defs.StartYear)); } }

        /// <summary>Pool skill if the engineer count became n (hiring blends in new hires; letting go keeps the average).</summary>
        private double SkillAt(int n)
        {
            int e = G.S.Engineers;
            if (n <= e) return G.S.Skill;
            return (G.S.Skill * (e + 1) + NewHireSkill * (n - e)) / (n + 1);
        }

        private double RpAt(int n) { return Defs.RpPerWeek(n + 1, SkillAt(n), MoraleEff, G.S.LabLevel, G.LeadIn(0) != null); }

        private double EngineerPayAt(int n)
        {
            return n * Defs.EngineerSalary * (1 + 0.12 * (SkillAt(n) - 4)) * Math.Pow(1.03, G.Year - Defs.StartYear);
        }

        private double SalaryEach { get { return Defs.EngineerSalary * (1 + 0.12 * (G.S.Skill - 4)) * Math.Pow(1.03, G.Year - Defs.StartYear); } }
        private int LabCap { get { return 2 * G.S.Facility + 2; } }
        private FacilityDef NextFacility { get { return G.S.Facility < Defs.Facilities.Length ? Defs.Facilities[G.S.Facility] : null; } }

        // ---------------------------------------------------------------- build

        public override void Build(VisualElement root)
        {
            root.style.flexDirection = FlexDirection.Column;

            var main = Kit.Row(Theme.Gap, Align.Stretch);
            main.style.flexGrow = 1;
            main.style.minHeight = 0;
            root.Add(main);

            // left: leads and candidates (6 columns)
            var left = Kit.Scroll();
            left.style.width = 928;
            left.style.flexGrow = 0;
            left.style.flexShrink = 0;
            main.Add(left);

            var leads = Kit.Card(18);
            var lh = DeskUi.Header("Leads");
            _leadNote = Kit.Dim("", Theme.FsTiny);
            lh.Add(_leadNote);
            leads.Add(lh);
            _leadGrid = new VisualElement();
            _leadGrid.style.flexDirection = FlexDirection.Row;
            _leadGrid.style.flexWrap = Wrap.Wrap;
            leads.Add(_leadGrid);
            left.Add(leads);

            var cand = Kit.Card(18);
            cand.style.marginTop = Theme.Gap;
            var ch = DeskUi.Header("Candidates");
            _candNote = Kit.Dim("", Theme.FsTiny);
            ch.Add(_candNote);
            Kit.Tip(ch, () => "Three people are open to joining. The list refreshes every 13 weeks; hiring is free, and a lead's salary is $1,500 + $250 per skill point a week.");
            cand.Add(ch);
            _candidates = Kit.Row(Theme.Gap, Align.Stretch);
            cand.Add(_candidates);
            left.Add(cand);

            // right: engineers and lab (6 columns)
            var right = Kit.Col(Theme.Gap);
            right.style.flexGrow = 1;
            right.style.flexShrink = 1;
            main.Add(right);
            right.Add(BuildEngineers());
            right.Add(BuildLab());

            // facility strip along the bottom
            _facility = Kit.Card(18);
            _facility.style.marginTop = Theme.Gap;
            _facility.style.height = 150;
            _facility.style.flexShrink = 0;
            _facility.style.flexDirection = FlexDirection.Row;
            _facility.style.alignItems = Align.Stretch;
            root.Add(_facility);
        }

        public override void OnShow()
        {
            _leadSig = _candSig = _facSig = null;
            _shownEngineers = -1; _shownLab = -1;
            _curve?.Animate();
        }

        public override void Refresh()
        {
            if (G == null || _leadGrid == null) return;
            string ls = LeadSig();
            if (ls != _leadSig) { _leadSig = ls; RebuildLeads(); }
            string cs = CandSig();
            if (cs != _candSig) { _candSig = cs; RebuildCandidates(); }
            string fs = G.S.Facility + "|" + CanMove() + "|" + G.BelowFloor;
            if (fs != _facSig) { _facSig = fs; RebuildFacility(); }
            int weeks = Math.Max(0, G.S.CandidatesRefresh - G.S.Week);
            _candNote.text = "New faces in " + weeks + (weeks == 1 ? " week" : " weeks") + " (" + Game.DateString(G.S.CandidatesRefresh) + ")";
            RefreshEngineers();
            RefreshLab();
            foreach (var b in _binders) b();
        }

        private string LeadSig()
        {
            var s = "";
            foreach (var l in G.S.Leads) s += l.Seat + ":" + l.Name + ";";
            return s;
        }

        private string CandSig()
        {
            var s = "";
            foreach (var l in G.S.Candidates) s += l.Name + l.Seat + ";";
            foreach (var l in G.S.Leads) s += l.Seat + ",";
            return s + G.BelowFloor;
        }

        private bool CanMove() { string why; return G.CanUpgradeFacility(out why); }

        // ---------------------------------------------------------------- leads

        private void RebuildLeads()
        {
            _leadGrid.Clear();
            int open = Defs.LeadSeats.Length, filled = G.S.Leads.Count;
            _leadNote.text = filled + " of " + open + " open seats filled · " + (LeadInfo.Seats.Length - open) + " more open with bigger facilities";
            for (int i = 0; i < LeadInfo.Seats.Length; i++)
            {
                var card = SeatCard(i);
                card.style.marginRight = (i % 3) < 2 ? Theme.Gap : 0;
                card.style.marginBottom = i < 3 ? Theme.Gap : 0;
                _leadGrid.Add(card);
                Tween.PopIn(card, 0.3f, 0.04f * i);
            }
        }

        private VisualElement SeatCard(int seat)
        {
            var lead = seat < Defs.LeadSeats.Length ? G.LeadIn(seat) : null;
            bool open = LeadInfo.SeatOpen(seat);
            var info = LeadInfo.Seats[seat];
            var card = Kit.Card(14);
            card.style.width = 280; card.style.height = 184;
            card.style.backgroundColor = open ? Theme.Raised : Theme.Panel;
            if (lead != null) { card.style.borderTopWidth = 2; card.style.borderTopColor = Theme.Amber; }

            var top = Kit.Row(12, Align.FlexStart);
            var face = new LeadPortrait(lead != null ? lead.Portrait : seat * 101 + 7, 72) { Locked = lead == null };
            top.Add(face);
            var col = Kit.Col(3);
            col.style.flexShrink = 1;
            var seatCaps = Kit.Caps(info.Name, open ? Theme.Amber : Theme.TextFaint);
            Kit.Tip(seatCaps, () => open ? info.Name + ": " + info.Effect + "." : info.Name + " opens with the " + info.Opens + ". " + info.Effect + ".");
            col.Add(seatCaps);
            if (lead != null)
            {
                col.Add(Kit.Strong(lead.Name, Theme.Fs));
                var chips = Kit.Row(6);
                var sk = Kit.Chip("Skill " + lead.Skill, Theme.Teal);
                Kit.Tip(sk, () => "Skill " + lead.Skill + " of 10. It sets the salary ($" + LeadInfo.Salary(lead).ToString("#,0") + " a week)" + (seat == 0 ? " and the axis bonus: +1% axis points for every 2 skill." : "."));
                chips.Add(sk);
                col.Add(chips);
                var sal = Kit.Dim(Game.Money(LeadInfo.Salary(lead)) + " a week · since " + Game.DateString(lead.HiredWeek), Theme.FsTiny);
                col.Add(sal);
            }
            else if (open)
            {
                col.Add(Kit.Strong("Empty seat", Theme.Fs, Theme.TextDim));
                col.Add(Kit.Dim("Pick from the candidates below.", Theme.FsTiny));
            }
            else
            {
                col.Add(Kit.Strong("Locked", Theme.Fs, Theme.TextFaint));
                col.Add(Kit.Dim("Opens with the " + info.Opens + ".", Theme.FsTiny));
            }
            top.Add(col);
            card.Add(top);
            card.Add(Kit.Spacer());

            var eff = Kit.Text(LeadInfo.SeatEffect(seat, lead), Theme.FsTiny, lead != null ? Theme.Text : Theme.TextFaint);
            card.Add(eff);
            if (lead != null && !string.IsNullOrEmpty(lead.Trait))
            {
                bool active;
                string te = LeadInfo.TraitEffect(lead.Trait, out active);
                var tr = Kit.Row(6);
                tr.style.marginTop = 6;
                tr.Add(Kit.Chip(lead.Trait, Theme.Violet));
                var tl = Kit.Text(te, Theme.FsTiny, active ? Theme.TextDim : Theme.TextFaint);
                tl.style.flexShrink = 1;
                tr.Add(tl);
                Kit.Tip(tr, () => lead.Trait + ": " + te + (active ? "." : ". Not in effect yet: this trait starts working in a later update."));
                card.Add(tr);
            }
            else if (lead == null && open)
            {
                var b = Kit.Button("Choose a lead", () => OpenPicker(seat), Kit.BtnKind.Normal, true);
                b.style.marginTop = 6;
                card.Add(b);
            }
            return card;
        }

        // ---------------------------------------------------------------- candidates

        private void RebuildCandidates()
        {
            _candidates.Clear();
            if (G.S.Candidates.Count == 0)
            {
                var e = Kit.Dim("Nobody is looking right now. Three new candidates arrive " + Game.DateString(G.S.CandidatesRefresh) + ".");
                _candidates.Add(e);
                return;
            }
            for (int i = 0; i < G.S.Candidates.Count; i++)
            {
                var c = CandidateCard(i, null, 0);
                c.style.flexGrow = 1; c.style.flexBasis = 0;
                _candidates.Add(c);
                Tween.SlideIn(c, 30, 0.3f, 0.05f * i);
            }
            DeskUi.ApplyGap(_candidates, Theme.Gap, true);
        }

        private VisualElement CandidateCard(int index, Action afterHire, int highlightSeat)
        {
            var l = G.S.Candidates[index];
            var card = Kit.Card(14);
            card.style.backgroundColor = Theme.Raised;
            card.AddToClassList("df-card--hover");
            var top = Kit.Row(12, Align.FlexStart);
            top.Add(new LeadPortrait(l.Portrait, 64));
            var col = Kit.Col(3);
            col.style.flexShrink = 1;
            col.Add(Kit.Caps("For " + LeadInfo.SeatName(l.Seat), Theme.Amber));
            col.Add(Kit.Strong(l.Name, Theme.Fs));
            col.Add(Kit.Dim(Game.Money(LeadInfo.Salary(l)) + " a week", Theme.FsTiny));
            top.Add(col);
            card.Add(top);

            var sk = Kit.Row(8);
            sk.style.marginTop = 10;
            sk.Add(Kit.Caps("Skill"));
            var bar = new Kit.Bar(Theme.Teal, 6);
            bar.style.flexGrow = 1;
            bar.SetValue(l.Skill / 10f);
            sk.Add(bar);
            sk.Add(Kit.Display(l.Skill.ToString(), Theme.FsSmall, Theme.Teal, true));
            card.Add(sk);
            var cur = l.Seat < Defs.LeadSeats.Length ? G.LeadIn(l.Seat) : null;
            Kit.Tip(sk, () => "Skill " + l.Skill + " of 10" + (cur != null ? " (your " + LeadInfo.SeatName(l.Seat) + ", " + cur.Name + ", has " + cur.Skill + ")" : "") + ". Salary $1,500 + $250 per skill point a week.");

            bool active;
            string te = LeadInfo.TraitEffect(l.Trait, out active);
            var tr = Kit.Col(4);
            tr.style.marginTop = 8;
            tr.Add(Kit.Chip(l.Trait, Theme.Violet));
            tr.Add(Kit.Text(te + (active ? "" : " (later update)"), Theme.FsTiny, active ? Theme.TextDim : Theme.TextFaint));
            card.Add(tr);
            card.Add(Kit.Spacer());

            string label = cur == null ? "Hire" : "Replace " + cur.Name.Split(' ')[0];
            var b = Kit.Button(label, () => Hire(index, afterHire), cur == null ? Kit.BtnKind.Primary : Kit.BtnKind.Normal, true);
            b.style.marginTop = 10;
            bool blocked = G.BelowFloor;
            b.SetEnabled(!blocked);
            b.style.flexGrow = 1;
            var bw = DeskUi.Wrap(b, () => blocked ? "Hiring is frozen while cash is below the overdraft floor." : cur == null ? "Hiring is free. " + l.Name + " starts this week." : cur.Name + " leaves the " + LeadInfo.SeatName(l.Seat) + " seat and " + l.Name + " takes it.");
            bw.style.flexDirection = FlexDirection.Row;
            card.Add(bw);
            return card;
        }

        private void Hire(int index, Action after)
        {
            if (index < 0 || index >= G.S.Candidates.Count) return;
            var l = G.S.Candidates[index];
            var cur = l.Seat < Defs.LeadSeats.Length ? G.LeadIn(l.Seat) : null;
            Action go = () =>
            {
                string err;
                string name = l.Name, seat = LeadInfo.SeatName(l.Seat);
                if (G.HireLead(index, out err))
                {
                    Sfx.Stamp();
                    Shell.Toast(name + " joins as " + seat + ".", Theme.Lime, IconKind.Company);
                    after?.Invoke();
                    Session.Changed();
                }
                else { Sfx.Error(); Shell.Toast(err, Theme.Red, IconKind.Warn); }
            };
            if (cur == null) { go(); return; }
            var col = Kit.Col(14);
            col.Add(Kit.Title("Replace " + cur.Name + "?"));
            col.Add(Kit.Text(cur.Name + " (skill " + cur.Skill + ", " + cur.Trait + ") leaves the " + LeadInfo.SeatName(l.Seat) + " seat. " + l.Name + " (skill " + l.Skill + ", " + l.Trait + ") takes it this week."));
            col.Add(Kit.Dim("Weekly salary goes from " + Game.Money(LeadInfo.Salary(cur)) + " to " + Game.Money(LeadInfo.Salary(l)) + "."));
            VisualElement card = null;
            var row = Kit.Row(10);
            row.Add(Kit.Button("Keep " + cur.Name.Split(' ')[0], () => Shell.CloseModal(card), Kit.BtnKind.Ghost));
            row.Add(Kit.Spacer());
            row.Add(Kit.Button("Replace", () => { Shell.CloseModal(card); go(); }, Kit.BtnKind.Primary));
            col.Add(row);
            card = Shell.OpenModal(col, 620);
        }

        /// <summary>The candidate picker modal (§13.2): the three candidates as cards.</summary>
        private void OpenPicker(int seat)
        {
            var col = Kit.Col(14);
            col.Add(Kit.Title("Choose a " + LeadInfo.SeatName(seat)));
            col.Add(Kit.Dim(LeadInfo.Seats[seat].Effect + ". New candidates arrive " + Game.DateString(G.S.CandidatesRefresh) + "."));
            var row = Kit.Row(Theme.Gap, Align.Stretch);
            VisualElement card = null;
            for (int i = 0; i < G.S.Candidates.Count; i++)
            {
                var c = CandidateCard(i, () => Shell.CloseModal(card), seat);
                c.style.flexGrow = 1; c.style.flexBasis = 0;
                if (G.S.Candidates[i].Seat != seat) c.style.opacity = 0.55f;
                row.Add(c);
            }
            if (G.S.Candidates.Count == 0) row.Add(Kit.Dim("Nobody is looking right now."));
            col.Add(row);
            var close = Kit.Row(10);
            close.Add(Kit.Spacer());
            close.Add(Kit.Button("Close", () => Shell.CloseModal(card), Kit.BtnKind.Ghost));
            col.Add(close);
            card = Shell.OpenModal(col, 1000);
        }

        // ---------------------------------------------------------------- engineers

        private VisualElement BuildEngineers()
        {
            var card = Kit.Card(18);
            card.style.flexGrow = 1;
            var h = DeskUi.Header("Engineers", "The founder counts as one");
            card.Add(h);

            var top = Kit.Row(18);
            var stepper = Kit.Row(10);
            _minus = DeskUi.MinusButton(() => Step(-1));
            _plus = DeskUi.IconButton(IconKind.Plus, () => Step(1));
            var countCol = Kit.Col(0);
            countCol.style.alignItems = Align.Center;
            countCol.style.minWidth = 64;
            _engCount = Kit.Display("", 40, Theme.Text, true);
            countCol.Add(_engCount);
            _engCap = Kit.Dim("", Theme.FsTiny);
            countCol.Add(_engCap);
            stepper.Add(DeskUi.Wrap(_minus, () => G == null || G.S.Engineers == 0 ? "" : "Let one engineer go. Severance is 4 weeks of salary (" + Game.Money(4 * Defs.EngineerSalary) + "). RP drops to " + RpAt(G.S.Engineers - 1).ToString("0.0") + " a week."));
            stepper.Add(countCol);
            stepper.Add(DeskUi.Wrap(_plus, () => G == null ? "" : G.S.Engineers >= G.Facility.StaffCap ? "The " + G.Facility.Name + " holds " + G.Facility.StaffCap + " engineers. A bigger facility makes room." : G.BelowFloor ? "Hiring is frozen while cash is below the overdraft floor." : "Hire one engineer at skill " + NewHireSkill.ToString("0.0") + ". Free to hire; payroll rises by " + Game.Money(EngineerPayAt(G.S.Engineers + 1) - EngineerPayAt(G.S.Engineers)) + " a week."));
            Kit.Tip(countCol, () => G == null ? "" : G.S.Engineers + " engineers plus you. The " + G.Facility.Name + " has room for " + G.Facility.StaffCap + " engineers; you and your leads do not count toward it.");
            top.Add(stepper);
            top.Add(Kit.Fixed(10));
            top.Add(DeskUi.Stat("Pool skill", () => G == null ? "" : "Average skill of the engineers and you, 1 to 10. New hires join at " + NewHireSkill.ToString("0.0") + " this year. Each skill point is worth +10% of the base rate (0.5 + 0.1 × skill).", out _skill));
            top.Add(DeskUi.Stat("Morale", () => G == null ? "" : "Morale runs 0.70 to 1.10 and drifts back toward 1.00 by 0.01 a week. " + (G.S.CrunchWeeks > 0 ? "Crunch takes 0.10 for " + G.S.CrunchWeeks + " more weeks. " : "") + "It multiplies research points directly.", out _morale));
            top.Add(DeskUi.Stat("Engineer payroll", () => G == null ? "" : G.S.Engineers + " × " + Game.Money(SalaryEach) + " a week. Salary is $900 × (1 + 0.12 × (skill − 4)), +3% a year. Full payroll with you and the leads: " + Game.Money(G.WeeklyPayroll()) + " a week.", out _payroll));
            top.Add(DeskUi.Stat("Research", () => G == null ? "" : RpExplain(), out _rpNow, Theme.FsBig, Theme.Teal));
            card.Add(top);

            var chartBox = new VisualElement();
            chartBox.style.marginTop = 16;
            chartBox.style.flexGrow = 1;
            chartBox.style.minHeight = 170;
            _curve = new RpCurve();
            _curve.style.flexGrow = 1;
            _curve.style.marginLeft = 10; _curve.style.marginRight = 10; _curve.style.marginTop = 6;
            chartBox.Add(_curve);
            _rpTop = Kit.Dim("", Theme.FsTiny);
            _rpTop.style.position = Position.Absolute; _rpTop.style.left = 12; _rpTop.style.top = 0;
            _rpTop.pickingMode = PickingMode.Ignore;
            chartBox.Add(_rpTop);
            Kit.Tip(chartBox, () => G == null ? "" : "Research points a week against engineer headcount: 4 × heads^0.55 × skill × morale × lab" + (G.LeadIn(0) != null ? " × 1.10 Chief Engineer" : "") + ". Each extra person adds less than the last. The hatched part needs a bigger facility.");
            card.Add(chartBox);
            var ticks = Kit.Row(0);
            ticks.name = "ticks";
            ticks.style.justifyContent = Justify.SpaceBetween;
            ticks.style.marginLeft = 0; ticks.style.marginRight = 0;
            card.Add(ticks);

            _nextLine = Kit.Text("", Theme.FsSmall, Theme.Text);
            _nextLine.style.marginTop = 8;
            card.Add(_nextLine);
            _formula = Kit.Row(6);
            _formula.style.marginTop = 8;
            _formula.style.flexWrap = Wrap.Wrap;
            card.Add(_formula);
            return card;
        }

        private string RpExplain()
        {
            int heads = G.S.Engineers + 1;
            return "Research points a week: 4 × " + heads + "^0.55 (" + (4 * Math.Pow(heads, 0.55)).ToString("0.00") + ") × skill " + (0.5 + 0.1 * G.S.Skill).ToString("0.00") + " × morale " + MoraleEff.ToString("0.00") + " × lab " + (1 + 0.05 * G.S.LabLevel).ToString("0.00") + (G.LeadIn(0) != null ? " × Chief Engineer 1.10" : "") + " = " + G.RpPerWeek().ToString("0.0") + ". Every launch also brings 10 RP of field data.";
        }

        private void Step(int d)
        {
            int n = G.S.Engineers + d;
            if (n < 0 || n > G.Facility.StaffCap) { Sfx.Error(); return; }
            if (d > 0 && G.BelowFloor) { Sfx.Error(); Shell.Toast("Hiring is frozen while cash is below the overdraft floor.", Theme.Red, IconKind.Warn); return; }
            double before = G.RpPerWeek();
            G.SetEngineers(n);
            Sfx.Tick(d > 0 ? 1.1f : 0.9f);
            if (d < 0) Shell.Toast("One engineer leaves with " + Game.Money(4 * Defs.EngineerSalary) + " severance. RP " + before.ToString("0.0") + " → " + G.RpPerWeek().ToString("0.0") + " a week.", Theme.Warn, IconKind.Company);
            Session.Changed();
        }

        private void RefreshEngineers()
        {
            int e = G.S.Engineers, cap = G.Facility.StaffCap;
            _engCount.text = e.ToString();
            if (_shownEngineers >= 0 && _shownEngineers != e) Tween.Pulse(_engCount, 0.14f, 0.3f);
            _shownEngineers = e;
            _engCap.text = "of " + cap + " · " + G.Facility.Name;
            _minus.SetEnabled(e > 0);
            _plus.SetEnabled(e < cap && !G.BelowFloor);
            _skill.text = G.S.Skill.ToString("0.0");
            _morale.text = MoraleEff.ToString("0.00");
            _morale.style.color = MoraleEff < 0.9 ? Theme.Warn : MoraleEff > 1.02 ? Theme.Lime : Theme.Text;
            _payroll.text = Game.Money(EngineerPayAt(e)) + "/wk";
            _rpNow.text = G.RpPerWeek().ToString("0.0") + " RP/wk";

            var next = NextFacility;
            int max = Math.Max(cap, next != null ? Math.Min(next.StaffCap, cap + 8) : cap);
            max = Math.Max(max, e);
            var rp = new List<float>();
            for (int n = 0; n <= max; n++) rp.Add((float)RpAt(n));
            _curve.Set(rp, cap, e);
            _rpTop.text = (rp[rp.Count - 1] * 1.12f).ToString("0") + " RP/wk";

            var ticks = Root.Q("ticks");
            if (ticks != null && ticks.childCount != max + 1)
            {
                ticks.Clear();
                for (int n = 0; n <= max; n++)
                {
                    var t = Kit.Dim(n.ToString(), Theme.FsTiny);
                    t.style.width = 20; t.style.unityTextAlign = TextAnchor.MiddleCenter;
                    ticks.Add(t);
                }
            }

            if (e < cap)
            {
                double add = RpAt(e + 1) - RpAt(e);
                double pay = EngineerPayAt(e + 1) - EngineerPayAt(e);
                _nextLine.text = "The next engineer adds +" + add.ToString("0.0") + " RP/week for " + Game.Money(pay) + " a week in salary.";
                _nextLine.style.color = Theme.Text;
            }
            else
            {
                _nextLine.text = "The " + G.Facility.Name + " is full at " + cap + " engineers." + (next != null ? " The " + next.Name + " holds " + next.StaffCap + ": the next one there would add +" + (RpAt(e + 1) - RpAt(e)).ToString("0.0") + " RP/week." : "");
                _nextLine.style.color = Theme.Warn;
            }

            var fresh = new VisualElement();
            fresh.style.flexDirection = FlexDirection.Row;
            fresh.style.alignItems = Align.Center;
            fresh.style.marginTop = 8;
            fresh.style.flexWrap = Wrap.Wrap;
            _formula.parent.Insert(_formula.parent.IndexOf(_formula), fresh);
            _formula.RemoveFromHierarchy();
            _formula = fresh;
            int heads = e + 1;
            AddTerm("4 × " + heads + "^0.55", (4 * Math.Pow(heads, 0.55)).ToString("0.00"), "Headcount: " + heads + " people (" + e + " engineers and you). The 0.55 power means each one adds less than the last.");
            AddTerm("skill", "×" + (0.5 + 0.1 * G.S.Skill).ToString("0.00"), "0.5 + 0.1 × pool skill " + G.S.Skill.ToString("0.0") + ".");
            AddTerm("morale", "×" + MoraleEff.ToString("0.00"), "Morale multiplies research directly.");
            AddTerm("lab", "×" + (1 + 0.05 * G.S.LabLevel).ToString("0.00"), "Lab level " + G.S.LabLevel + ": +5% a level.");
            if (G.LeadIn(0) != null) AddTerm("chief", "×1.10", G.LeadIn(0).Name + " in the Chief Engineer seat: +10%.");
            else AddTerm("chief", "—", "No Chief Engineer: hire one for +10% research points.", true);
            foreach (var c in _formula.Children()) c.style.marginRight = 6;
        }

        private void AddTerm(string name, string value, string tip, bool faint = false)
        {
            var chip = Kit.Row(6);
            chip.style.paddingLeft = chip.style.paddingRight = 8;
            chip.style.height = 26;
            chip.style.backgroundColor = Theme.Raised;
            Kit.Radius(chip, 6);
            chip.style.marginBottom = 4;
            chip.Add(Kit.Dim(name, Theme.FsTiny));
            chip.Add(Kit.Display(value, Theme.FsSmall, faint ? Theme.TextFaint : Theme.Teal));
            Kit.Tip(chip, () => tip);
            _formula.Add(chip);
        }

        // ---------------------------------------------------------------- lab level

        private VisualElement BuildLab()
        {
            var card = Kit.Card(18);
            card.style.flexShrink = 0;
            var h = Kit.Row(10);
            h.style.marginBottom = 10;
            h.Add(Kit.Caps("Lab level"));
            h.Add(Kit.Spacer());
            _labTitle = Kit.Dim("", Theme.FsTiny);
            h.Add(_labTitle);
            card.Add(h);
            var row = Kit.Row(16);
            _labPips = new Pips(4, 220, 14);
            row.Add(_labPips);
            _labLine = Kit.Text("", Theme.FsSmall, Theme.Text);
            _labLine.style.flexShrink = 1;
            _labLine.style.flexGrow = 1;
            row.Add(_labLine);
            _labCost = Kit.Display("", Theme.Fs, Theme.Text, true);
            row.Add(_labCost);
            _labBuy = Kit.Button("Upgrade", BuyLab, Kit.BtnKind.Normal, true);
            _labBuyWrap = DeskUi.Wrap(_labBuy, () => G == null || G.S.LabLevel >= LabCap ? "" : G.CanSpend(Defs.LabCost(G.S.LabLevel)) ? "Buy lab level " + (G.S.LabLevel + 1) + " for " + Game.Money(Defs.LabCost(G.S.LabLevel)) + "." : G.BelowFloor ? "Spending is frozen while cash is below the overdraft floor." : "It would take cash below the overdraft floor.");
            row.Add(_labBuyWrap);
            Kit.Tip(_labPips, () => G == null ? "" : "Level " + G.S.LabLevel + " of " + LabCap + ". The cap is 2 × facility tier + 2, so a bigger facility allows more.");
            Kit.Tip(_labCost, () => G == null ? "" : "Level n costs $50k × 1.35^n. Paid once.");
            card.Add(row);
            return card;
        }

        private void BuyLab()
        {
            string err;
            if (G.BuyLabLevel(out err))
            {
                Sfx.Coin();
                _labPips.Flash = 1;
                Tween.To(0.6f, k => { _labPips.Flash = 1 - k; _labPips.Redraw(); }, Tween.OutCubic, null, 0, _labPips);
                Session.Changed();
            }
            else { Sfx.Error(); Shell.Toast(err, Theme.Red, IconKind.Warn); }
        }

        private void RefreshLab()
        {
            int lvl = G.S.LabLevel, cap = LabCap;
            _labPips.Count = cap; _labPips.Filled = lvl; _labPips.Redraw();
            _labTitle.text = "Level " + lvl + " of " + cap + " in the " + G.Facility.Name;
            if (lvl < cap)
            {
                double now = G.RpPerWeek();
                double next = Defs.RpPerWeek(G.S.Engineers + 1, G.S.Skill, MoraleEff, lvl + 1, G.LeadIn(0) != null);
                _labLine.text = "Each level adds 5% to research. Level " + (lvl + 1) + " adds +" + (next - now).ToString("0.0") + " RP/week, for good.";
                _labCost.text = Game.Money(Defs.LabCost(lvl));
                _labBuyWrap.style.display = DisplayStyle.Flex;
                _labBuy.SetEnabled(G.CanSpend(Defs.LabCost(lvl)));
            }
            else
            {
                _labLine.text = "The lab is fitted out as far as the " + G.Facility.Name + " allows. A bigger facility raises the cap.";
                _labCost.text = "";
                _labBuyWrap.style.display = DisplayStyle.None;
            }
            _shownLab = lvl;
        }

        // ---------------------------------------------------------------- facility strip

        private void RebuildFacility()
        {
            _facility.Clear();
            _binders.Clear();
            var cur = G.Facility;
            var next = NextFacility;

            // current
            var now = Kit.Col(6);
            now.style.width = 380;
            now.Add(Kit.Caps("Your facility"));
            var nm = Kit.Row(10);
            nm.Add(new Icon(IconKind.Home, 26, Theme.Amber));
            nm.Add(Kit.Display(cur.Name, Theme.FsTitle, Theme.Text, true));
            now.Add(nm);
            var chips = Kit.Row(8);
            chips.Add(FacChip(cur.StaffCap + " engineers", "Room for " + cur.StaffCap + " engineers (you and your leads do not count)."));
            chips.Add(FacChip(cur.Bays + (cur.Bays == 1 ? " research bay" : " research bays"), "Research projects that can run at once."));
            chips.Add(FacChip(Game.Money(cur.WeeklyCost) + "/wk", cur.Tier == 1 ? "Garage rent, paid every week." : "Upkeep: 0.2% of the purchase price a week."));
            now.Add(chips);
            _facility.Add(now);

            var arrow = new VisualElement();
            arrow.style.width = 60; arrow.style.alignItems = Align.Center; arrow.style.justifyContent = Justify.Center;
            arrow.Add(new Icon(IconKind.Arrow, 28, next != null ? Theme.Amber : Theme.TextFaint));
            _facility.Add(arrow);

            if (next == null) { _facility.Add(Kit.Dim("You run the largest facility there is.")); return; }

            // next
            var nx = Kit.Col(6);
            nx.style.flexGrow = 1;
            nx.style.paddingLeft = 16; nx.style.paddingRight = 16;
            nx.style.borderLeftWidth = 1; nx.style.borderLeftColor = Theme.Hairline;
            var nh = Kit.Row(12);
            nh.Add(Kit.Caps("Next: " + next.Name, Theme.Amber));
            nh.Add(Kit.Spacer());
            nh.Add(Kit.Dim("Costs " + Game.Money(next.Cost) + " · upkeep " + Game.Money(next.WeeklyCost) + "/wk", Theme.FsTiny));
            nx.Add(nh);

            bool inSlice = G.S.Facility == 1;
            if (inSlice)
            {
                double target = 1_000_000;
                var pr = Kit.Row(10);
                var bar = new Kit.Bar(Theme.Lime, 10);
                bar.style.flexGrow = 1;
                pr.Add(bar);
                var pl = Kit.Display("", Theme.FsSmall, Theme.Text, true);
                pr.Add(pl);
                nx.Add(pr);
                float shown = -1;
                _binders.Add(() =>
                {
                    if (bar.panel == null) return;
                    float v = (float)Math.Min(1, G.S.Life.Revenue / target);
                    if (Math.Abs(v - shown) > 0.0005f)
                    {
                        float from = Mathf.Max(0, shown);
                        shown = v;
                        Tween.To(0.6f, k => bar.SetValue(Mathf.Lerp(from, v, k)), Tween.OutCubic, null, 0, bar);
                    }
                    pl.text = Game.Money(G.S.Life.Revenue) + " of " + Game.Money(target) + " lifetime revenue";
                    bar.SetColor(v >= 1 ? Theme.Lime : Theme.Amber);
                });
                Kit.Tip(pr, () => "The " + next.Name + " opens once your products have earned $1M in revenue, ever. You have " + Game.Money(G.S.Life.Revenue) + ".");
            }
            else nx.Add(Kit.Dim("Unlock: " + next.Unlock + ". The move opens after this part of the campaign.", Theme.FsSmall));

            var gains = Kit.Row(8);
            gains.style.flexWrap = Wrap.Wrap;
            gains.Add(FacChip(cur.StaffCap + " → " + next.StaffCap + " engineers", "More room on the RP curve."));
            gains.Add(FacChip(cur.Bays + " → " + next.Bays + " research bays", "Run more research at once."));
            gains.Add(FacChip("Lab cap " + (2 * cur.Tier + 2) + " → " + (2 * next.Tier + 2), "More lab levels to buy."));
            foreach (var v in Defs.Venues) if (v.MinFacility == next.Tier) gains.Add(FacChip(v.Name + " launches", "A launch venue: +" + (v.P * 100).ToString("0") + " points of launch reach for " + Game.Money(v.Cost) + "."));
            nx.Add(gains);
            _facility.Add(nx);

            var act = Kit.Col(6);
            act.style.width = 230;
            act.style.justifyContent = Justify.Center;
            string why;
            bool can = G.CanUpgradeFacility(out why);
            var move = Kit.Button("Move to the " + next.Name, () => Move(), can ? Kit.BtnKind.Primary : Kit.BtnKind.Normal);
            move.SetEnabled(can);
            act.Add(move);
            var wl = Kit.Dim(can ? "Ready. You can move in this week." : why, Theme.FsTiny);
            wl.style.unityTextAlign = TextAnchor.MiddleCenter;
            act.Add(wl);
            _binders.Add(() =>
            {
                string w;
                bool c = G.CanUpgradeFacility(out w);
                wl.text = c ? "Ready. You can move in this week." : w;
            });
            if (can) Tween.Pulse(move, 0.05f, 0.5f);
            _facility.Add(act);
            Tween.FadeIn(_facility, 0.25f);
        }

        private VisualElement FacChip(string text, string tip)
        {
            var c = Kit.Chip(text, Theme.TextDim);
            c.style.marginBottom = 4;
            Kit.Tip(c, () => tip);
            return c;
        }

        private void Move()
        {
            int from = G.S.Facility;
            string err;
            if (!G.UpgradeFacility(out err)) { Sfx.Error(); Shell.Toast(err, Theme.Red, IconKind.Warn); return; }
            Session.Changed();
            TierUp.Play(Shell, from, G.S.Facility, null);
        }
    }
}
