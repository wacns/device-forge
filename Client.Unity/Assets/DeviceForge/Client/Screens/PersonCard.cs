using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.Tutorial;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// One person (docs/DEPTH.md 7.1): the face, three skills with the way to the next point, energy, talents, history, and four
    /// jobs that say what they change before the tap. School, badges, the rest switch and goodbye are behind [...].
    /// </summary>
    public sealed class PersonCard
    {
        private enum Page { Main, Which, More, Goodbye }

        private readonly Shell _shell;
        private readonly int _id;
        private VisualElement _sheet, _body;
        private Page _page;
        private bool _filling;

        private static Game G { get { return Session.G; } }
        private Person P { get { var p = G != null ? G.PersonById(_id) : null; return p != null && p.Here ? p : null; } }

        private PersonCard(Shell shell, int id) { _shell = shell; _id = id; }

        public static void Open(Shell shell, int personId)
        {
            if (shell == null || G == null) return;
            var p = G.PersonById(personId);
            if (p == null || !p.Here) return;
            new PersonCard(shell, personId).Show(p);
        }

        private void Show(Person p)
        {
            using (Theme.Use(World.Company))
            {
                _body = new VisualElement();
                _body.name = "person-card";
                Fill();
                _sheet = _shell.OpenSheet(p.Name, _body, 860);
                _shell.OnResize(_sheet, Refresh);
            }
            Sfx.Whoosh();
            if (!Lesson.Active) Intro.Show("i_person");
        }

        private void Close() { if (_sheet != null) _shell.CloseModal(_sheet); _sheet = null; }
        private void Go(Page page) { _page = page; Refresh(); }
        private void Refresh() { using (Theme.Use(World.Company)) Fill(); }

        private void Fill()
        {
            if (_filling) return;
            _filling = true;
            try
            {
                _body.Clear();
                if (P == null) { Close(); return; }
                switch (_page)
                {
                    case Page.Which: FillWhich(); break;
                    case Page.More: FillMore(); break;
                    case Page.Goodbye: FillGoodbye(); break;
                    default: FillMain(); break;
                }
            }
            finally { _filling = false; }
        }

        // ---------------------------------------------------------------- the card

        private void FillMain()
        {
            var p = P;
            var t = Theme.T;
            bool small = Layout.Compact;
            float face = small ? (Layout.Safe.height < 370 ? 84 : 110) : 170;
            var top = TeamKit.Row();
            top.style.alignItems = Align.FlexStart;

            var left = new VisualElement();
            left.style.width = face + 24;
            left.style.flexShrink = 0;
            left.style.alignItems = Align.Center;
            left.Add(TeamKit.Face(p, face));
            var past = TeamKit.Row(Justify.Center);
            past.name = "person-history";
            past.style.marginTop = 5;
            if (p.PhonesMade > 0) past.Add(Kit.Chip("icons/job_phone", p.PhonesMade.ToString()));
            if (p.Breakthroughs > 0) { var c = Kit.Chip("icons/job_big", p.Breakthroughs.ToString()); c.style.marginLeft = 4; past.Add(c); }
            left.Add(past);
            var made = p.BestProductId >= 0 ? G.ProductById(p.BestProductId) : null;
            if (made != null && made.Review != null && made.Review.R > 0)
            {
                var c = Kit.Chip("icons/star", made.Design.Name + "  " + made.Review.R.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
                c.style.marginTop = 3;
                left.Add(c);
            }
            top.Add(left);

            var mid = new VisualElement();
            mid.style.flexGrow = 1; mid.style.flexShrink = 1; mid.style.minWidth = 0;
            mid.style.marginLeft = 6;
            int learns = TeamKit.Practising(G, p);
            for (int i = 0; i < 3; i++) mid.Add(TeamKit.SkillLine(p, (Skill)i, i == learns));
            var state = TeamKit.Row();
            state.style.flexWrap = Wrap.Wrap;
            state.style.marginTop = 5;
            var energy = Kit.Well(4);
            energy.style.paddingLeft = energy.style.paddingRight = 8;
            energy.style.marginRight = 6; energy.style.marginBottom = 3;
            energy.Add(TeamKit.EnergyBar(p, small ? 150 : 220));
            state.Add(energy);
            foreach (int tal in new[] { p.Talent, p.Talent2 })
            {
                if (tal < 0) continue;
                var d = Defs.Talents[tal];
                var c = TeamKit.TalentChip(tal);
                c.style.marginBottom = 3;
                var box = new VisualElement();
                box.style.minHeight = t.MinTarget; box.style.justifyContent = Justify.Center;
                box.style.marginTop = box.style.marginBottom = -6;
                box.Add(c);
                Kit.Tip(box, () => d.Name + ": " + TeamDoor.TalentEffect(p, d) + ".");
                state.Add(box);
            }
            if (p.Badge >= 0) state.Add(Kit.Chip(TeamKit.BadgeIcon(p.Badge), Defs.BadgeNames[p.Badge], Theme.Amber));
            mid.Add(state);
            if (G.TalentChoices(p.Id).Length > 0)
            {
                var b = Kit.ActionButton("Pick a talent", "icons/state_new", () => { Close(); TeamTalent.Open(_shell, _id); }, Kit.BtnKind.Primary);
                b.name = "person-talent";
                b.style.alignSelf = Align.FlexStart;
                b.style.marginTop = 4;
                mid.Add(b);
            }
            top.Add(mid);
            var more = Kit.MinHit(new VisualElement());
            more.name = "person-more";
            more.style.alignItems = Align.Center; more.style.justifyContent = Justify.Center;
            more.style.flexShrink = 0;
            more.style.marginLeft = 6;
            more.style.backgroundColor = Theme.Well;
            Kit.Radius(more, 14);
            more.Add(new Icon(IconKind.More, 24, Theme.Text));
            Kit.Click(more, () => Go(Page.More));
            top.Add(more);
            _body.Add(top);

            var jobs = TeamKit.Row();
            jobs.name = "person-jobs";
            jobs.style.alignItems = Align.Stretch;
            jobs.style.marginTop = t.Gap;
            int held = G.HeldWeeks(p);
            Add(jobs, IdeasButton(p, held));
            Add(jobs, BigButton(p, held));
            Add(jobs, PhoneButton(p, held));
            Add(jobs, RestButton(p, held));
            _body.Add(jobs);
            if (held > 0)
            {
                var line = Kit.Dim((p.Job == (int)Job.Course ? "At school: " : "Building a phone: ") + ResearchModel.Weeks(held) + " left", Theme.FsSmall);
                line.style.unityTextAlign = TextAnchor.MiddleCenter;
                line.style.marginTop = 5;
                _body.Add(line);
            }
        }

        private static void Add(VisualElement row, VisualElement b)
        {
            b.style.flexGrow = 1; b.style.flexShrink = 1; b.style.flexBasis = 0; b.style.minWidth = 0;
            b.style.marginLeft = row.childCount == 0 ? 0 : Theme.T.Gap;
            row.Add(b);
        }

        /// <summary>One job: its picture, one word, and what it changes. Lit: what they do now.</summary>
        private VisualElement JobButton(string name, Job job, string words, string effect, Color color, bool on, bool dim, Action tap)
        {
            var b = new VisualElement();
            b.name = name;
            b.AddToClassList("df-card");
            b.AddToClassList("df-card--hover");
            Kit.Pad(b, 5);
            Kit.Radius(b, Theme.T.Radius);
            b.style.flexDirection = Layout.Compact ? FlexDirection.Row : FlexDirection.Column;
            b.style.alignItems = Align.Center;
            b.style.justifyContent = Justify.Center;
            b.style.minHeight = Layout.Compact ? 74 : 130;
            if (on) { b.style.backgroundColor = Theme.W.CardLight; Kit.Border(b, Theme.Amber, 3); }
            b.Add(Kit.Pic(TeamKit.JobIcon(job), Layout.Compact ? 44 : 72));
            var col = new VisualElement();
            col.style.alignItems = Align.Center;
            col.style.marginLeft = Layout.Compact ? 5 : 0;
            col.style.flexShrink = 1; col.style.minWidth = 0;
            var l = Kit.Display(words, Theme.Fs, Theme.Text, true);
            l.style.whiteSpace = WhiteSpace.NoWrap;
            col.Add(l);
            var well = Kit.Well(2);
            well.style.paddingLeft = well.style.paddingRight = 6;
            well.style.marginTop = 2;
            var e = Kit.Display(effect, Theme.FsSmall, color, true);
            e.style.whiteSpace = WhiteSpace.NoWrap;
            well.Add(e);
            col.Add(well);
            b.Add(col);
            if (dim) b.style.opacity = 0.5f;
            b.Query<VisualElement>().ForEach(x => { if (x != b) x.pickingMode = PickingMode.Ignore; });
            Kit.Click(b, tap);
            return b;
        }

        /// <summary>The only one on a breakthrough: it would wait.</summary>
        private static bool LeavesWork(Person p)
        {
            if (p.Job == (int)Job.Breakthrough) foreach (var pr in G.S.Tech.Projects) if (pr.Id == p.Target) return pr.People.Count == 1;
            return false;
        }

        private VisualElement IdeasButton(Person p, int held)
        {
            return JobButton("job-ideas", Job.Ideas, "Ideas", TeamKit.Signed(G.IdeasIf(p)) + " / wk", LeavesWork(p) ? Theme.Warn : Theme.Lime, p.Job == (int)Job.Ideas, held > 0, () => Set(Job.Ideas, -1));
        }

        private VisualElement BigButton(Person p, int held)
        {
            var list = G.S.Tech.Projects;
            bool on = p.Job == (int)Job.Breakthrough;
            string effect;
            Color c = Theme.Lime;
            if (list.Count == 0) { effect = "Start one"; c = Theme.TextDim; }
            else
            {
                var v = G.PreviewJob(p.Id, Job.Breakthrough, -1);
                effect = on ? v.WeeksAfter + " wk left" : v.WeeksAfter > 0 && v.WeeksAfter < v.WeeksBefore ? (v.WeeksBefore >= 999 ? "" : v.WeeksBefore + " → ") + v.WeeksAfter + " wk" : v.WeeksAfter > 0 ? v.WeeksAfter + " wk" : "Full";
                if (!on && v.WeeksAfter >= v.WeeksBefore) c = Theme.TextDim;
            }
            return JobButton("job-big", Job.Breakthrough, "Invent", effect, c, on, held > 0, () =>
            {
                if (held > 0) { Refuse("job-big"); return; }
                if (list.Count == 0)
                {
                    Close();
                    _shell.Show(ScreenId.Research);
                    _shell.Toast("Pick what to invent", Theme.Amber, "icons/job_big");
                }
                else if (list.Count > 1) Go(Page.Which);
                else Set(Job.Breakthrough, list[0].Id);
            });
        }

        private VisualElement PhoneButton(Person p, int held)
        {
            bool on = p.Job == (int)Job.Phone;
            var v = G.PreviewJob(p.Id, Job.Phone, -1);
            string effect = on ? held + " wk left" : v.WeeksBefore > 0 ? "−" + v.WeeksBefore + " wk" : "Better";
            return JobButton("job-phone", Job.Phone, "Build", effect, on ? Theme.Text : Theme.Lime, on, held > 0 && !on, () =>
            {
                if (held > 0) { Refuse("job-phone"); return; }
                // builders are picked when a phone is started: go there
                Close();
                _shell.Show(ScreenId.Bench);
                _shell.Toast("Press Build it, then pick faces", Theme.Amber, "icons/job_phone");
            });
        }

        private VisualElement RestButton(Person p, int held)
        {
            bool on = p.Job == (int)Job.Rest;
            var v = G.PreviewJob(p.Id, Job.Rest, -1);
            string effect = on ? Math.Max(1, p.Until - G.S.Week) + " wk left" : v.WeeksAfter > 0 && held == 0 ? v.WeeksAfter + " wk" : held > 0 ? "Later" : "Awake";
            return JobButton("job-rest", Job.Rest, "Rest", effect, on || v.WeeksAfter > 0 ? Theme.Lime : Theme.TextDim, on, held > 0 || !on && v.WeeksAfter == 0, () => Set(Job.Rest, -1));
        }

        private void Set(Job job, int target)
        {
            var p = P;
            if (p == null) return;
            string at = job == Job.Ideas ? "job-ideas" : job == Job.Rest ? "job-rest" : "job-big";
            if (p.Job == (int)job && (job != Job.Breakthrough || p.Target == target)) { _page = Page.Main; Refresh(); Pulse(at); return; }
            string err;
            if (!G.SetJob(p.Id, job, target, out err)) { _page = Page.Main; Refresh(); Refuse(at, err); return; }
            _page = Page.Main;
            Refresh();
            var waits = G.WaitingProject;
            if (waits != null) _shell.Toast(Lines.Gen((LineId)waits.Line, waits.Gen).Name + " waits for somebody", Theme.Warn, "icons/job_big");
            Sfx.Tick(1.1f);
            Kit.Haptic(HapticKind.Snap);
            Pulse(at);
            Session.Changed();
        }

        private void Pulse(string name) { var b = _body.Q(name); if (b != null) Tween.Pulse(b, 0.05f, 0.3f); }

        private void Refuse(string name, string why = null)
        {
            Sfx.Error();
            Kit.Haptic(HapticKind.Refuse);
            var b = _body.Q(name);
            if (b == null) return;
            int held = P != null ? G.HeldWeeks(P) : 0;
            string words = why ?? "Busy for " + ResearchModel.Weeks(held);
            // the card may have been filled a moment ago: its buttons need their place first
            b.schedule.Execute(() => { Tween.Shake(b); Reward.Pop(b, "icons/stat_time", words, Theme.Warn, 28); }).StartingIn(40);
        }

        /// <summary>More than one breakthrough runs: which one?</summary>
        private void FillWhich()
        {
            _body.Add(Back("Which one?"));
            var row = TeamKit.Row();
            row.style.alignItems = Align.Stretch;
            var list = new List<Project>(G.S.Tech.Projects);
            for (int i = 0; i < list.Count; i++)
            {
                var pr = list[i];
                var g = Lines.Gen((LineId)pr.Line, pr.Gen);
                var v = G.PreviewJob(_id, Job.Breakthrough, pr.Id);
                bool on = pr.People.Contains(_id), full = pr.People.Count >= Game.MostOnAJob && !on;
                var skill = Lines.SkillOf((LineId)pr.Line);
                var c = new Kit.PicCard(g.Picture, g.Name, null, () => { if (full) Refuse("which-" + pr.Id, "Three people at most"); else Set(Job.Breakthrough, pr.Id); }, false, -1, ResearchModel.LineColor((LineId)pr.Line));
                c.name = "which-" + pr.Id;
                c.Selected = on;
                c.Body.Add(Kit.Chip(TeamKit.SkillIcon(skill), P.Skill[(int)skill].ToString(), TeamKit.SkillColor(skill)));
                var w = Kit.Chip("icons/stat_time", v.WeeksBefore >= 999 || on ? v.WeeksAfter + " wk" : v.WeeksBefore + " → " + v.WeeksAfter + " wk", v.WeeksAfter < v.WeeksBefore ? Theme.Lime : Theme.Text);
                w.style.marginTop = 4;
                c.Body.Add(w);
                if (full) c.style.opacity = 0.5f;
                Add(row, c);
            }
            _body.Add(row);
        }

        private VisualElement Back(string words)
        {
            var row = TeamKit.Row();
            row.style.marginBottom = 6;
            var b = Kit.IconButton(IconKind.Back, () => Go(_page == Page.Goodbye ? Page.More : Page.Main), null, Theme.Text);
            b.name = "person-back";
            b.style.backgroundColor = Theme.Well;
            row.Add(b);
            row.Add(Spaced(TeamKit.Face(P, 40), 8));
            row.Add(Spaced(Kit.Display(words, Theme.FsBig, Theme.Text, true), 8));
            return row;
        }

        private static VisualElement Spaced(VisualElement e, float left) { e.style.marginLeft = left; return e; }

        // ---------------------------------------------------------------- [...]: school, badges, rest, goodbye

        private void FillMore()
        {
            var p = P;
            var t = Theme.T;
            var head = Back("School");
            head.Add(Kit.Spacer());
            var pay = Kit.Chip("icons/cash", ResearchModel.CompactMoney(G.WeeklyPay(p)) + " / wk");
            head.Add(pay);
            bool been = p.LastCourseYear == G.Year;
            var note = Kit.Chip("icons/job_course", been ? "Next course in January" : "+1, back in " + ResearchModel.Weeks(Defs.CourseWeeks), been ? Theme.Warn : Theme.Text);
            note.style.marginLeft = 6;
            head.Add(note);
            _body.Add(head);

            // school: +1 in a skill, four weeks away, once a year
            var school = TeamKit.Row();
            school.name = "job-course";
            school.style.alignItems = Align.Stretch;
            int held = G.HeldWeeks(p);
            for (int i = 0; i < 3; i++)
            {
                var s = (Skill)i;
                int v = p.Skill[i];
                bool top = v >= Defs.SkillMax;
                double cost = G.CourseCost(p, s);
                var c = Kit.Card();
                Kit.Pad(c, 6);
                c.style.alignItems = Align.Center;
                var up = TeamKit.Row(Justify.Center);
                up.Add(Kit.Pic(TeamKit.SkillIcon(s), 34));
                var n = Kit.Display(top ? "10" : v + " → " + (v + 1), Theme.FsBig, Theme.Text, true);
                n.style.marginLeft = 6;
                up.Add(n);
                c.Add(up);
                Button b = null;
                b = Kit.ActionButton(top ? "Knows all" : Defs.SkillNames[i], null, () =>
                {
                    string err;
                    if (!G.SendToCourse(_id, s, out err)) { Refuse("course-" + (int)s, err); return; }
                    Sfx.Stamp();
                    _page = Page.Main;
                    Refresh();
                    _shell.Toast(Game.FirstName(p) + (p.Id == 0 ? " go" : " goes") + " to school: 4 weeks", Theme.Lime, "icons/job_course");
                    Session.Changed();
                }, Kit.BtnKind.Normal, top ? "" : ResearchModel.CompactMoney(cost));
                b.name = "course-" + i;
                b.style.marginTop = 4;
                b.style.alignSelf = Align.Stretch;
                if (top || been || held > 0 || !G.CanSpend(cost)) b.style.opacity = 0.5f;
                c.Add(b);
                Add(school, c);
            }
            _body.Add(school);
            var badges = TeamKit.Row();
            badges.style.alignItems = Align.Stretch;
            badges.style.marginTop = t.GapS + 2;
            Add(badges, BadgeButton(p, 0, "Inventing takes 10% less"));
            Add(badges, BadgeButton(p, 1, "Boxes a week sooner, 10% fewer faults"));
            _body.Add(badges);

            var foot = TeamKit.Row();
            foot.style.marginTop = t.GapS + 2;
            foot.style.flexWrap = Wrap.Wrap;
            var auto = Kit.ToggleRow("Rests when tired", p.AutoRest, v => { G.SetAutoRest(_id, v); Session.Changed(); }, pic: "icons/job_rest");
            auto.name = "person-autorest";
            auto.style.flexGrow = 1;
            foot.Add(auto);
            if (p.Id != 0)
            {
                var bye = Kit.ActionButton("Goodbye", null, () => Go(Page.Goodbye), Kit.BtnKind.Ghost);
                bye.name = "person-goodbye";
                bye.style.marginLeft = t.Gap;
                foot.Add(bye);
            }
            _body.Add(foot);
        }

        private VisualElement BadgeButton(Person p, int badge, string effect)
        {
            bool on = p.Badge == badge;
            var other = G.Badge(badge);
            var c = new VisualElement();
            c.name = badge == 0 ? "badge-chief" : "badge-supply";
            c.AddToClassList("df-card");
            c.AddToClassList("df-card--hover");
            Kit.Pad(c, 5);
            c.style.flexDirection = FlexDirection.Row;
            c.style.alignItems = Align.Center;
            c.style.minHeight = 54;
            c.EnableInClassList("df-card--selected", on);
            c.Add(Kit.Pic(TeamKit.BadgeIcon(badge), 38));
            var col = new VisualElement();
            col.style.marginLeft = 6;
            col.style.flexGrow = 1; col.style.flexShrink = 1; col.style.minWidth = 0;
            col.Add(Kit.Display(Defs.BadgeNames[badge] + (on ? "" : "  +50% pay"), Theme.Fs, Theme.Text, true));
            col.Add(Kit.Dim(effect, Theme.FsTiny));
            c.Add(col);
            if (on) c.Add(Kit.Pic("icons/state_ok", 24));
            else if (other != null) c.Add(Kit.Portrait(TeamKit.FaceKey(other), 32));
            c.Query<VisualElement>().ForEach(x => { if (x != c) x.pickingMode = PickingMode.Ignore; });
            Kit.Click(c, () =>
            {
                G.SetBadge(_id, on ? -1 : badge);
                Sfx.Stamp();
                Refresh();
                Session.Changed();
            });
            return c;
        }

        private void FillGoodbye()
        {
            var p = P;
            var t = Theme.T;
            _body.Add(Back("Goodbye, " + Game.FirstName(p) + "?"));
            var row = TeamKit.Row();
            row.style.marginTop = t.Gap;
            row.Add(Kit.Portrait(TeamKit.FaceKey(p, "work"), Layout.Compact ? 130 : 180, TeamKit.SkillColor(Game.BestSkill(p))));
            var col = new VisualElement();
            col.style.marginLeft = t.Pad;
            col.style.flexGrow = 1; col.style.flexShrink = 1; col.style.minWidth = 0;
            string says = Game.LineOf(p);
            if (says.Length > 0) col.Add(Kit.Text("\u201c" + says + "\u201d", Theme.Fs));
            var past = TeamKit.Row();
            past.style.flexWrap = Wrap.Wrap;
            past.style.marginTop = 6;
            foreach (var c in new[]
            {
                Kit.Chip("icons/calendar", p.HiredWeek <= 0 ? "since " + Defs.StartYear : "since " + ResearchModel.Month(p.HiredWeek)),
                Kit.Chip("icons/job_phone", p.PhonesMade + (p.PhonesMade == 1 ? " phone" : " phones")),
                Kit.Chip("icons/job_big", p.Breakthroughs + " inventions"),
                Kit.Chip("icons/rp", p.IdeasMade.ToString("0") + " points"),
            }) { c.style.marginRight = 6; c.style.marginBottom = 4; past.Add(c); }
            col.Add(past);
            var act = TeamKit.Row();
            act.style.marginTop = t.Gap;
            var stay = Kit.ActionButton("Stay!", "icons/fx_loyalty", () => Go(Page.Main), Kit.BtnKind.Primary);
            stay.name = "goodbye-no";
            act.Add(stay);
            var yes = Kit.ActionButton("Goodbye", null, () =>
            {
                string err;
                if (!G.LetGo(_id, out err)) { Refuse("goodbye-yes", err); return; }
                Close();
                _shell.Toast(Game.FirstName(p) + " says goodbye", Theme.Text, TeamKit.FaceKey(p, ""));
                Session.Changed();
            }, Kit.BtnKind.Danger, ResearchModel.CompactMoney(G.HireFee(p)));
            yes.name = "goodbye-yes";
            yes.style.marginLeft = t.Gap;
            act.Add(yes);
            col.Add(act);
            row.Add(col);
            _body.Add(row);
        }
    }
}
