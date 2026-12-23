using System;
using System.Collections.Generic;
using System.Linq;
using DeviceForge.Client.App;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// "Who builds it?" (docs/DEPTH.md 1.3 and 7.3): the phone, up to three faces with the last team already picked, and what they
    /// change: the weeks, the lines they polish, the points they do not make meanwhile. Nobody is fine too: the whole team signs.
    /// </summary>
    public sealed partial class BenchScreen
    {
        private const int MostBuilders = 3;

        private void OpenBuild()
        {
            var picked = new List<int>(G.SuggestBuilders().Take(MostBuilders));
            var free = new List<Person>();
            foreach (int id in picked) { var p = G.PersonById(id); if (p != null) free.Add(p); }
            var others = new List<Person>();
            foreach (var p in G.Team())
                if (!picked.Contains(p.Id) && (p.Job == (int)Job.Ideas || p.Job == (int)Job.Rest) && G.HeldWeeks(p) == 0) others.Add(p);
            others.Sort((a, b) => a.Skill.Sum().CompareTo(b.Skill.Sum()) * -1);
            free.AddRange(others);

            var body = Line(Align.FlexStart);
            body.name = "build-sheet";
            var phone = BenchArt.Phone(_d, Layout.Compact ? 132 : Theme.T.Hero * 0.8f);
            body.Add(phone);
            var right = new VisualElement();
            right.style.flexGrow = 1; right.style.flexShrink = 1; right.style.flexBasis = 0; right.style.minWidth = 0;
            right.style.marginLeft = 12;
            var ask = Kit.Display(free.Count > 0 ? "Who builds it?" : "Everybody is busy: it is built anyway", Theme.Fs, Theme.Text, true);
            right.Add(ask);

            var faces = Wrapped();
            faces.style.marginTop = 4;
            var plan = Wrapped();
            plan.style.marginTop = 4;
            Action paint = null;
            var tiles = new List<VisualElement>();
            for (int i = 0; i < free.Count; i++)
            {
                var p = free[i];
                var t = new VisualElement { name = "build-face-" + i };
                t.style.width = 78;
                t.style.alignItems = Align.Center;
                t.style.marginRight = 6; t.style.marginBottom = 6;
                t.style.paddingTop = 4; t.style.paddingBottom = 4;
                t.style.backgroundColor = Theme.Raised2;
                Kit.Radius(t, Theme.T.RadiusCtl);
                var face = Kit.Portrait(p.Face, 48);
                face.pickingMode = PickingMode.Ignore;
                t.Add(face);
                var n = Kit.Display(Game.FirstName(p), Theme.FsTiny, Theme.Text, true);
                n.style.whiteSpace = WhiteSpace.NoWrap;
                n.pickingMode = PickingMode.Ignore;
                t.Add(n);
                var best = Game.BestSkill(p);
                var skill = Line();
                skill.pickingMode = PickingMode.Ignore;
                skill.Add(Kit.Pic("icons/skill_" + best.ToString().ToLowerInvariant(), 18));
                var v = Kit.Display(p.Skill[(int)best].ToString(), Theme.FsTiny, Theme.Text, true);
                v.style.marginLeft = 2;
                v.pickingMode = PickingMode.Ignore;
                skill.Add(v);
                if (p.Energy < Defs.TiredAt) skill.Add(Kit.Pic("icons/job_rest", 16));   // tired: less polish, slower
                t.Add(skill);
                Kit.Click(t, () =>
                {
                    if (!picked.Remove(p.Id))
                    {
                        if (picked.Count >= MostBuilders) picked.RemoveAt(0);   // a fourth takes the place of the first
                        picked.Add(p.Id);
                    }
                    paint();
                });
                tiles.Add(t);
                faces.Add(t);
            }
            right.Add(faces);
            right.Add(plan);

            VisualElement card = null;
            var yes = new SheetAction("Build it", () => { Shell.CloseModal(card); BuildNow(picked.Count > 0 ? new List<int>(picked) : null); }, Kit.BtnKind.Primary);
            paint = () =>
            {
                for (int i = 0; i < tiles.Count; i++)
                {
                    bool on = picked.Contains(free[i].Id);
                    Kit.Border(tiles[i], on ? Theme.Amber : Theme.Raised2, 3);
                    tiles[i].style.opacity = on ? 1f : 0.75f;
                    Kit.BenchCorner(tiles[i], "in", on ? "icons/state_ok" : null, 18, false);
                }
                plan.Clear();
                var j = G.PreviewBuild(_d, picked);
                Pill(plan, "icons/stat_time", (j.WeeksAfter < j.WeeksBefore ? j.WeeksBefore + " to " : "") + j.WeeksAfter + " wk", "Ready around " + Game.DateString(G.S.Week + j.WeeksAfter) + ".", j.WeeksAfter < j.WeeksBefore ? Theme.Lime : (Color?)null);
                // "Chip +1.4%, Screen +1%, Software +0.8%": each with its picture
                if (!string.IsNullOrEmpty(j.Line))
                    foreach (var part in j.Line.Split(','))
                    {
                        string s = part.Trim();
                        int cut = s.LastIndexOf(' ');
                        if (cut < 0 || s.EndsWith("+0%")) continue;
                        LineId line;
                        string word = s.Substring(0, cut);
                        Pill(plan, Enum.TryParse(word, out line) ? BenchArt.LineKey(line, _d.Gen(line)) : "icons/stat_score", s.Substring(cut + 1), "Their hands make it better: " + s + ".", Theme.Lime);
                    }
                if (j.RpBefore - j.RpAfter > 0.05) Pill(plan, "icons/rp", BenchWords.Signed(j.RpAfter - j.RpBefore, "0.0", ""), "Points a week they do not make while they build.", Theme.Warn);
                Pill(plan, "icons/cash", Game.Money(_s.Tooling), ToolingWhy());
                Pill(plan, "icons/star", StarRange(), EstimateWhy(), Theme.RatingColor(_s.EstMid));
            };
            paint();
            var note = Line();
            note.Add(Kit.Pic(picked.Count > 0 ? "icons/sign" : "icons/state_lock", 24));
            var l = Kit.Text("They sign the inside. After this it cannot be changed.", Theme.FsSmall, Theme.TextDim);
            l.style.marginLeft = 6;
            l.style.flexShrink = 1;
            note.Add(l);
            right.Add(note);
            body.Add(right);
            card = Shell.OpenSheet(_d.Name, body, 760, true, yes);
            yes.Button.name = "build-commit";
        }
    }
}
