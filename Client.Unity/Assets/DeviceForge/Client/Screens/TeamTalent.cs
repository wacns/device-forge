using System;
using DeviceForge.Client.App;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>A person got good enough for a talent: two to pick from, one tap (docs/DEPTH.md 1.5).</summary>
    public static class TeamTalent
    {
        private static Game G { get { return Session.G; } }

        [AppInit]
        private static void Init(Shell shell)
        {
            Flows.OpenPerson = PersonCard.Open;
            Flows.OpenTalent = Open;
            Flows.OpenRest = TeamRest.Open;
        }

        public static void Open(Shell shell, int personId)
        {
            if (shell == null || G == null) return;
            var p = G.PersonById(personId);
            var two = G.TalentChoices(personId);
            if (p == null || two.Length == 0) return;
            using (Theme.Use(World.Company))
            {
                var t = Theme.T;
                VisualElement sheet = null;
                bool done = false;
                var body = TeamKit.Row();
                body.name = "talent-pick";
                body.style.alignItems = Align.Stretch;
                var who = new VisualElement();
                who.style.alignItems = Align.Center;
                who.style.justifyContent = Justify.Center;
                who.style.width = Layout.Compact ? 150 : 220;
                who.style.flexShrink = 0;
                who.Add(Kit.Portrait(TeamKit.FaceKey(p, "happy"), Layout.Compact ? 120 : 180, TeamKit.SkillColor(Game.BestSkill(p))));
                var best = Game.BestSkill(p);
                var chip = Kit.Chip(TeamKit.SkillIcon(best), Defs.SkillNames[(int)best] + " " + p.Skill[(int)best], TeamKit.SkillColor(best));
                chip.style.marginTop = 6;
                who.Add(chip);
                body.Add(who);
                for (int i = 0; i < two.Length; i++)
                {
                    int talent = two[i];
                    var d = Defs.Talents[talent];
                    var card = new Kit.PicCard(d.Icon, d.Name, d.Effect, () =>
                    {
                        if (done) return;
                        if (!G.PickTalent(personId, talent)) { Sfx.Error(); return; }
                        done = true;
                        shell.CloseModal(sheet);
                        Sfx.Stamp();
                        shell.Toast(Game.FirstName(p) + ": " + d.Name, Theme.Lime, d.Icon);
                        Session.Changed();
                        Reward.Confetti();
                    }, false, Layout.Compact ? 96 : 150);
                    card.name = "talent-" + i;
                    card.style.flexGrow = 1; card.style.flexShrink = 1; card.style.flexBasis = 0; card.style.minWidth = 0;
                    card.style.minHeight = Layout.Compact ? 220 : 300;
                    card.style.justifyContent = Justify.Center;
                    card.style.marginLeft = t.Gap;
                    body.Add(card);
                }
                sheet = shell.OpenSheet(Game.FirstName(p) + (p.Id == 0 ? " learn" : " learns") + " something", body, 860);
            }
            Sfx.Chime();
        }
    }

    /// <summary>The one question about rest (docs/DEPTH.md 1.4): rest now, or push on. Afterwards tired people rest by themselves.</summary>
    public static class TeamRest
    {
        private static Game G { get { return Session.G; } }
        private static VisualElement _sheet;

        public static void Open(Shell shell)
        {
            if (shell == null || G == null || _sheet != null && _sheet.panel != null) return;
            var p = G.RestQuestion;
            if (p == null) return;
            using (Theme.Use(World.Company))
            {
                var t = Theme.T;
                VisualElement sheet = null;
                bool done = false;
                Action<bool> answer = rest =>
                {
                    if (done) return;
                    done = true;
                    G.AnswerFirstRest(rest);
                    shell.CloseModal(sheet);
                    _sheet = null;
                    shell.Toast(rest ? Game.FirstName(p) + " takes a rest" : "One more push!", rest ? Theme.Lime : Theme.Amber, TeamKit.FaceKey(p, rest ? "tired" : "work"));
                    Session.Changed();
                };
                var body = TeamKit.Row();
                body.name = "rest-ask";
                float pic = Layout.Compact ? 150 : 200;
                body.Add(Kit.Portrait(TeamKit.FaceKey(p, "tired"), pic, Theme.Red));
                var col = new VisualElement();
                col.style.marginLeft = t.Pad * 1.5f;
                col.style.flexGrow = 1; col.style.flexShrink = 1; col.style.minWidth = 0;
                col.Add(Kit.Display(Game.FirstName(p) + (p.Id == 0 ? " are tired" : " is tired"), Theme.FsTitle, Theme.Text, true));
                var bar = TeamKit.EnergyBar(p, Layout.Compact ? 220 : 300);
                bar.style.marginTop = 6;
                col.Add(bar);
                var say = Kit.Text("A tired head has half the ideas. From now on they rest by themselves.", Theme.Fs);
                say.style.marginTop = 8;
                col.Add(say);
                var row = TeamKit.Row();
                row.style.marginTop = t.Gap + 4;
                var v = G.PreviewJob(p.Id, Job.Rest, -1);
                var yes = Kit.ActionButton("Rest, " + ResearchModel.Weeks(v.WeeksAfter), "icons/job_rest", () => answer(true), Kit.BtnKind.Primary);
                yes.name = "rest-yes";
                row.Add(yes);
                var no = Kit.ActionButton("Push on", "icons/energy", () => answer(false));
                no.name = "rest-no";
                no.style.marginLeft = t.Gap;
                row.Add(no);
                col.Add(row);
                body.Add(col);
                sheet = _sheet = shell.OpenSheet("A rest?", body, 720);
            }
        }
    }
}
