using System;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// Pictures and small pieces for people (docs/DEPTH.md 1 and 7): the face with its ring, mood and job badge, the energy
    /// bar, the three skills. Used by the Team screen, the door, the person card and "Who leads?".
    /// </summary>
    public static class TeamKit
    {
        private static readonly Color[] SkillColors = { Theme.Amber, Theme.Teal, Theme.Lime };
        private static readonly string[] JobKeys = { "icons/job_ideas", "icons/job_big", "icons/job_phone", "icons/job_rest", "icons/job_course" };
        private static readonly string[] JobWords = { "Ideas", "Inventing", "Building", "Resting", "At school" };

        public static Color SkillColor(Skill s) { return SkillColors[Mathf.Clamp((int)s, 0, 2)]; }
        public static string SkillIcon(Skill s) { return "icons/skill_" + Defs.SkillNames[Mathf.Clamp((int)s, 0, 2)].ToLowerInvariant(); }
        public static string JobIcon(Job j) { return JobKeys[Mathf.Clamp((int)j, 0, JobKeys.Length - 1)]; }
        public static string JobWord(Job j) { return JobWords[Mathf.Clamp((int)j, 0, JobWords.Length - 1)]; }
        public static string BadgeIcon(int badge) { return badge == 0 ? "icons/job_big" : "icons/stat_delivery"; }
        public static bool Tired(Person p) { return p.Energy <= Defs.TiredAt; }

        /// <summary>The picture of a face; mood "happy", "tired", "work" or null: from how they are. The founder sits facing us.</summary>
        public static string FaceKey(Person p, string mood = null)
        {
            string face = p.Id == 0 || p.Face == "people/founder" ? "people/founder_desk" : p.Face;
            if (mood == null && p.Here && (Tired(p) || p.Job == (int)Job.Rest)) mood = "tired";
            if (!string.IsNullOrEmpty(mood) && Art.Has(face + "_" + mood)) return face + "_" + mood;
            return Art.Has(face) ? face : p.Id == 0 ? "people/founder" : "people/seat_empty";
        }

        /// <summary>A round portrait: the ring in the colour of the best skill, the badge of what they are doing.</summary>
        public static VisualElement Face(Person p, float size, bool mood = true)
        {
            string badge = p.Here && p.Job != (int)Job.Ideas ? JobIcon((Job)p.Job) : null;
            return Kit.Portrait(FaceKey(p, mood ? null : ""), size, SkillColor(Game.BestSkill(p)), badge);
        }

        /// <summary>A lying battery bar with its picture: lime, yellow under 55, red when tired.</summary>
        public static VisualElement EnergyBar(Person p, float width, bool number = true)
        {
            var row = Row();
            row.name = "energy";
            row.style.width = width;
            row.pickingMode = PickingMode.Ignore;
            row.Add(Kit.Pic("icons/energy", 20));
            var bar = new Kit.Bar(EnergyColor(p.Energy), 8);
            bar.style.flexGrow = 1;
            bar.style.marginLeft = 4;
            bar.SetValue((float)(p.Energy / 100));
            row.Add(bar);
            if (!number) return row;
            var n = Kit.Display(Math.Round(p.Energy).ToString("0"), Theme.FsTiny, Theme.Text, true);
            n.style.marginLeft = 5;
            n.style.minWidth = 22;
            row.Add(n);
            return row;
        }

        public static Color EnergyColor(double e) { return e <= Defs.TiredAt ? Theme.Red : e < 55 ? Theme.Warn : Theme.Lime; }

        /// <summary>The three skills as picture and number, the best one bright.</summary>
        public static VisualElement SkillDots(Person p, float pic = 22, bool all = true)
        {
            var row = Row();
            row.pickingMode = PickingMode.Ignore;
            var best = Game.BestSkill(p);
            for (int i = 0; i < 3; i++)
            {
                var s = (Skill)i;
                if (!all && s != best) continue;
                var chip = Row();
                chip.style.backgroundColor = Theme.Well;
                Kit.Radius(chip, 8);
                chip.style.paddingLeft = 3; chip.style.paddingRight = 6;
                chip.style.height = pic + 4;
                chip.style.marginRight = 4;
                chip.Add(Kit.Pic(SkillIcon(s), pic));
                var n = Kit.Display(p.Skill[i].ToString(), Theme.Fs, s == best ? SkillColor(s) : Theme.TextDim, true);
                n.style.marginLeft = 3;
                chip.Add(n);
                row.Add(chip);
            }
            return row;
        }

        /// <summary>One skill of the person card: picture, ten steps, the number, and how far the next one is.</summary>
        public static VisualElement SkillLine(Person p, Skill s, bool next)
        {
            int v = p.Skill[(int)s];
            var row = Row();
            row.style.height = 28;
            row.style.flexShrink = 0;
            row.pickingMode = PickingMode.Ignore;
            row.Add(Kit.Pic(SkillIcon(s), 26));
            var name = Kit.Display(Defs.SkillNames[(int)s], Theme.FsSmall, Theme.Text, true);
            name.style.width = 56;
            name.style.marginLeft = 5;
            row.Add(name);
            var steps = Row();
            steps.style.flexGrow = 1;
            steps.style.height = 14;
            steps.style.maxWidth = 260;
            double part = v >= Defs.SkillMax ? 0 : Math.Max(0, Math.Min(1, p.Practice[(int)s] / (Defs.PracticeWeeks * v)));
            for (int i = 0; i < Defs.SkillMax; i++)
            {
                var cell = new VisualElement();
                cell.style.flexGrow = 1; cell.style.flexBasis = 0;
                cell.style.height = 12;
                cell.style.marginRight = 2;
                cell.style.backgroundColor = Theme.Well;
                cell.style.overflow = Overflow.Hidden;
                Kit.Radius(cell, 3);
                if (i < v || i == v && part > 0)
                {
                    var fill = new VisualElement();
                    fill.style.height = 12;
                    fill.style.width = Length.Percent(i < v ? 100 : (float)(part * 100));
                    fill.style.backgroundColor = i < v ? SkillColor(s) : ResearchModel.A(SkillColor(s), 0.45f);
                    cell.Add(fill);
                }
                steps.Add(cell);
            }
            row.Add(steps);
            var n = Kit.Display(v.ToString(), Theme.FsBig, Theme.Text, true);
            n.style.width = 26;
            n.style.marginLeft = 6;
            n.style.unityTextAlign = TextAnchor.MiddleRight;
            row.Add(n);
            var left = Kit.Dim(next && v < Defs.SkillMax ? "+1 in " + Math.Ceiling(Game.PracticeLeft(p, s)).ToString("0") + " wk" : "", Theme.FsTiny);
            left.style.width = 72;
            left.style.marginLeft = 8;
            left.style.whiteSpace = WhiteSpace.NoWrap;
            row.Add(left);
            return row;
        }

        /// <summary>The skill that practises now: the best one on Ideas, else the one the work needs; -1 for nobody learns.</summary>
        public static int Practising(Game g, Person p)
        {
            if (p.Job == (int)Job.Rest || p.Job == (int)Job.Course) return -1;
            if (p.Job == (int)Job.Breakthrough)
                foreach (var pr in g.S.Tech.Projects) if (pr.Id == p.Target) return (int)Lines.SkillOf((LineId)pr.Line);
            return (int)Game.BestSkill(p);
        }

        public static VisualElement TalentChip(int talent)
        {
            if (talent < 0 || talent >= Defs.Talents.Length) return new VisualElement();
            var t = Defs.Talents[talent];
            var c = Kit.Chip(t.Icon, t.Name);
            c.style.marginRight = 6;
            return c;
        }

        /// <summary>
        /// True while a finger is down: what lies under it must not be built anew, or the tap is lost. later runs soon after it is up.
        /// </summary>
        public static bool FingerHolds(VisualElement root, Action later)
        {
            if (!Finger.IsDown) return false;
            root?.schedule.Execute(() => { if (root.panel != null) later(); }).StartingIn(250);
            return true;
        }

        public static VisualElement Row(Justify justify = Justify.FlexStart)
        {
            var r = new VisualElement();
            r.style.flexDirection = FlexDirection.Row;
            r.style.alignItems = Align.Center;
            r.style.justifyContent = justify;
            return r;
        }

        /// <summary>Numbers with a sign and at most one decimal: +2.2, −0.4.</summary>
        public static string Signed(double v) { return Kit.Signed(v, "0.0"); }
    }
}
