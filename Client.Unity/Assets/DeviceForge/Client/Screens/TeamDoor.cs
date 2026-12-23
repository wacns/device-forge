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
    /// The door (docs/DEPTH.md 1.6 and 7.4): up to three people who would like to work here, each with a face, three skills, a
    /// talent and what they cost. One tap hires. The same cards are a tab of the Company screen.
    /// </summary>
    public static class TeamDoor
    {
        private static Game G { get { return Session.G; } }
        private static VisualElement _sheet;

        [AppInit]
        private static void Init(Shell shell) { Flows.OpenDoor = Open; }

        /// <summary>Opens the door as a sheet over any screen. In the lesson it brings the first three people.</summary>
        public static void Open(Shell shell)
        {
            if (shell == null || G == null || _sheet != null && _sheet.panel != null) return;
            if (Lesson.Active) G.OpenLessonDoor();
            using (Theme.Use(World.Company))
            {
                var body = new VisualElement();
                body.name = "door-sheet";
                Action fill = null;
                fill = () =>
                {
                    if (G == null) return;
                    // one is enough for the lesson; afterwards the door closes when nobody is left or no desk is free
                    if (_sheet != null && (Lesson.Active || G.AtTheDoor().Count == 0 || G.TeamSize >= G.TeamCap)) { shell.CloseModal(_sheet); _sheet = null; return; }
                    using (Theme.Use(World.Company)) { body.Clear(); Fill(shell, body, fill); }
                };
                Fill(shell, body, fill);
                var later = new SheetAction("Later", () => { shell.CloseModal(_sheet); _sheet = null; }, Kit.BtnKind.Ghost);
                _sheet = null;
                var s = shell.OpenSheet("At the door", body, 980, true, later);
                _sheet = s;
                shell.OnResize(s, () => { body.Clear(); Fill(shell, body, fill); });
                if (later.Button != null) later.Button.name = "door-later";
            }
            Sfx.Whoosh();
        }

        /// <summary>Fills a box with the people at the door. after runs when somebody was hired.</summary>
        public static void Fill(Shell shell, VisualElement box, Action after)
        {
            var t = Theme.T;
            var people = G.AtTheDoor();
            var top = TeamKit.Row();
            top.style.flexShrink = 0;
            top.style.flexWrap = Wrap.Wrap;
            top.style.marginBottom = t.GapS + 2;
            string why;
            bool room = G.TeamSize < G.TeamCap;
            var desks = Chip(top, "icons/nav_company", G.TeamSize + " / " + G.TeamCap + " desks", room ? Theme.Text : Theme.Warn);
            desks.name = "door-desks";
            var weak = G.WeakestSkill;
            if (people.Count > 0) Chip(top, TeamKit.SkillIcon(weak), "We need " + Defs.SkillNames[(int)weak], TeamKit.SkillColor(weak));
            int weeks = Math.Max(0, G.S.People.NextDoor - G.S.Week);
            Chip(top, "icons/stat_time", people.Count > 0 ? "here for " + ResearchModel.Weeks(weeks) : "next in " + ResearchModel.Weeks(weeks), Theme.Text);
            box.Add(top);

            if (people.Count == 0)
            {
                var none = new VisualElement();
                none.style.alignItems = Align.Center;
                none.style.justifyContent = Justify.Center;
                none.style.flexGrow = 1;
                float w = Mathf.Min(420, Layout.Safe.width * 0.5f);
                none.Add(Kit.Pic("scenes/hire_door", w, w * 0.45f));
                var l = Kit.Display("Nobody at the door", Theme.Fs, Theme.Text, true);
                l.style.marginTop = t.Gap;
                none.Add(l);
                box.Add(none);
                return;
            }
            if (!room)
            {
                var full = TeamKit.Row();
                full.style.marginBottom = t.GapS + 2;
                full.Add(Kit.Pic("people/seat_empty", 36));
                var l = Kit.Text("No free desk. A bigger house has more.", Theme.Fs);
                l.style.marginLeft = 8; l.style.flexShrink = 1;
                full.Add(l);
                box.Add(full);
            }
            bool can = G.CanHire(out why);
            // the amber button goes to the person who brings most of what is missing
            Person best = null;
            foreach (var p in people) if (best == null || p.Skill[(int)weak] > best.Skill[(int)weak]) best = p;
            var row = TeamKit.Row();
            row.style.alignItems = Align.Stretch;
            row.style.flexGrow = 1;
            for (int i = 0; i < people.Count; i++)
            {
                var c = CardOf(shell, people[i], i, can, people[i] == best, after);
                c.style.flexGrow = 1; c.style.flexShrink = 1; c.style.flexBasis = 0; c.style.minWidth = 0;
                if (people.Count < 3) c.style.maxWidth = 420;
                c.style.marginLeft = i == 0 ? 0 : t.Gap;
                row.Add(c);
            }
            box.Add(row);
        }

        private static VisualElement Chip(VisualElement row, string key, string text, Color c)
        {
            var x = Kit.Chip(key, text, c);
            x.style.marginRight = 6; x.style.marginBottom = 2;
            row.Add(x);
            return x;
        }

        private static VisualElement CardOf(Shell shell, Person p, int index, bool can, bool best, Action after)
        {
            var t = Theme.T;
            bool narrow = Layout.Safe.width < 720;
            var card = Kit.Card();
            card.name = "door-card-" + index;
            Kit.Pad(card, Mathf.Max(5, t.CardPad - 5));
            var top = TeamKit.Row();
            float size = narrow ? 60 : Layout.Compact ? 88 : 120;
            top.Add(TeamKit.Face(p, size, false));
            var words = new VisualElement();
            words.style.marginLeft = 8;
            words.style.flexShrink = 1; words.style.flexGrow = 1; words.style.minWidth = 0;
            words.Add(Kit.Display(narrow ? Game.FirstName(p) : p.Name, Theme.Fs, Theme.Text, true));
            string says = Game.LineOf(p);
            if (says.Length > 0 && !Layout.Compact) words.Add(Kit.Dim("\u201c" + says + "\u201d", Theme.FsTiny));
            var ideas = Kit.Chip("icons/rp", TeamKit.Signed(G.IdeasIf(p)) + " / wk", Theme.Lime);
            ideas.style.alignSelf = Align.FlexStart;
            ideas.style.marginTop = 3;
            words.Add(ideas);
            var pay = Kit.Chip("icons/cash", ResearchModel.CompactMoney(G.WeeklyPay(p)) + " / wk");
            pay.style.alignSelf = Align.FlexStart;
            pay.style.marginTop = 3;
            words.Add(pay);
            top.Add(words);
            card.Add(top);
            var skills = TeamKit.SkillDots(p, narrow ? 20 : 26);
            skills.style.marginTop = 6;
            skills.style.justifyContent = Justify.Center;
            card.Add(skills);

            if (p.Talent >= 0)
            {
                var d = Defs.Talents[p.Talent];
                var tal = TeamKit.Row();
                tal.style.marginTop = 5;
                tal.Add(Kit.Pic(d.Icon, 32));
                var w = new VisualElement();
                w.style.marginLeft = 6;
                w.style.flexShrink = 1; w.style.minWidth = 0;
                w.Add(Kit.Display(d.Name, Theme.FsSmall, Theme.Text, true));
                w.Add(Kit.Dim(TalentEffect(p, d), Theme.FsTiny));
                tal.Add(w);
                card.Add(tal);
            }
            card.Add(Kit.Spacer());
            Button b = null;
            int id = p.Id;
            b = Kit.ActionButton("Hire", null, () => Hire(shell, id, b, after), best && can ? Kit.BtnKind.Primary : Kit.BtnKind.Normal, ResearchModel.CompactMoney(G.HireFee(p)));
            b.name = "hire-" + index;
            b.style.marginTop = 5;
            if (!can || !G.CanSpend(G.HireFee(p))) b.style.opacity = 0.6f;   // it still says why
            card.Add(b);
            return card;
        }

        /// <summary>What a talent does; Frugal says on which part.</summary>
        public static string TalentEffect(Person p, TalentDef d)
        {
            if (d.Name == "Frugal" && p != null && p.Frugal >= 0 && p.Frugal < Lines.Count) return Lines.Line((LineId)p.Frugal).Name + " parts 4% cheaper";
            return d.Effect;
        }

        private static string Welcome(Person p)
        {
            string says = Game.LineOf(p);
            return Game.FirstName(p) + (says.Length > 0 ? ": \u201c" + says + "\u201d" : " works here now!");
        }

        private static void Hire(Shell shell, int id, VisualElement at, Action after)
        {
            var p = G.PersonById(id);
            string err;
            if (p == null || !G.Hire(id, out err))
            {
                string why;
                Sfx.Error();
                Kit.Haptic(HapticKind.Refuse);
                Tween.Shake(at);
                string say = !G.CanHire(out why) ? (G.TeamSize >= G.TeamCap ? "No free desk" : "Money is too low") : p != null ? "Costs " + ResearchModel.CompactMoney(G.HireFee(p)) : "They have left";
                Reward.Pop(at, "icons/state_warn", say, Theme.Warn, 28);
                return;
            }
            Sfx.Stamp();
            Kit.Haptic(HapticKind.Stamp);
            shell.Toast(Welcome(p), Theme.Lime, TeamKit.FaceKey(p, "happy"), () => PersonCard.Open(shell, id));
            after?.Invoke();
            Session.Changed();
            Reward.Confetti();
        }
    }
}
