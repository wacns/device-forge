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
    /// The "?" of a research step: every figure behind the drawer's pictures. The lab's own name and effect, what is missing,
    /// the measured changes on one of the player's phones (Bench.Evaluate on a copy), price, points and practice.
    /// </summary>
    public static class ResearchTierSheet
    {
        public static void Open(Shell shell, TrackId track, int tier)
        {
            if (Session.G == null || Defs.Tier(track, tier) == null) return;
            var body = new VisualElement();
            Fill(body, track, tier);
            shell.OpenSheet(ResearchModel.PlainName(track, tier), body, 720);
            Tutorial.Intro.Show("i_why");
        }

        private static void Fill(VisualElement body, TrackId t, int tier)
        {
            body.Clear();
            var g = Session.G;
            var k = Theme.T;
            var td = Defs.Tier(t, tier);
            var design = ResearchModel.PreviewDesign(g);

            var top = new VisualElement();
            top.style.flexDirection = FlexDirection.Row;
            top.style.alignItems = Align.Center;
            top.Add(Kit.PicTile(ArtKeys.Tier(t, tier), k.CardPic, ArtKeys.TrackColor(t)));
            var words = new VisualElement();
            words.style.flexShrink = 1; words.style.flexGrow = 1; words.style.marginLeft = k.Gap;
            words.Add(Kit.Strong(td.Name + " · step " + tier + " of " + Defs.Track(t).Tiers));
            words.Add(Kit.Dim(td.Effect.Replace("SoC", "Chip") + "."));
            words.Add(Kit.Text(ResearchModel.GateLine(g, t, td), Theme.FsSmall));
            top.Add(words);
            body.Add(top);

            if (design != null)
            {
                var list = new List<Design>();
                for (int i = g.S.Designs.Count - 1; i >= 0 && list.Count < 4; i--) if (g.S.Designs[i].Owner < 0) list.Add(g.S.Designs[i]);
                if (list.Count > 1)
                {
                    // which phone the figures are for (it is also the one selected on the bench)
                    var pick = new VisualElement();
                    pick.style.flexDirection = FlexDirection.Row;
                    pick.style.flexWrap = Wrap.Wrap;
                    pick.style.marginTop = k.Gap;
                    foreach (var d in list)
                    {
                        var id = d.Id;
                        var b = Kit.ActionButton(d.Name, null, () => { Session.SelectedDesignId = id; body.schedule.Execute(() => Fill(body, t, tier)); });
                        b.Insert(0, ProductThumb.Make(d, 24, 34));
                        b.EnableInClassList("df-btn--selected", id == design.Id);
                        b.style.marginRight = b.style.marginBottom = k.GapS + 2;
                        pick.Add(b);
                    }
                    body.Add(pick);
                }
                body.Add(Changes(g, design, t, tier));
            }

            var cost = new VisualElement();
            cost.style.marginTop = k.Gap;
            Label v;
            if (td.Rp > 0)
            {
                double sur = g.Surcharge(t) - 1;
                cost.Add(DeskUi.PicLine("icons/cash", "Paid at the start", out v, () => "Base price " + Game.Money(td.Cash) + ". " + ResearchModel.SurchargeLine(g, t) + " Stopping gives half back."));
                v.text = Game.Money(g.ResearchCash(t, tier)) + (sur > 0.0005 ? " (+" + (sur * 100).ToString("0") + "%)" : "");
                cost.Add(DeskUi.PicLine("icons/rp", "Research points", out v, () => "Your team makes " + g.RpPerWeek().ToString("0.0") + " a week, shared by the busy desks. One desk uses at most a third of a step in a week, so every step takes 3 weeks or more."));
                v.text = td.Rp.ToString();
            }
            cost.Add(DeskUi.PicLine("icons/star", "Practice", out v, () => ResearchModel.MasteryLine(g, t)));
            v.text = g.MasteryLevel(t) + " / 5";
            body.Add(cost);
        }

        private static VisualElement Changes(Game g, Design d, TrackId t, int tier)
        {
            var p = ResearchModel.Compute(g, d, t, tier);
            var well = Kit.Well();
            well.style.marginTop = Theme.T.Gap;
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            well.Add(row);
            Action<string, string, string, double, double, string> add = (key, was, now, better, eps, tip) =>
            {
                var c = new VisualElement();
                c.style.alignItems = Align.Center;
                c.style.minWidth = 76; c.style.minHeight = Theme.T.MinTarget;
                c.style.flexGrow = 1; c.style.flexBasis = 0;
                c.style.marginBottom = 4;
                c.Add(Kit.Pic(key, 32));
                c.Add(Kit.Display(now, Theme.Fs, better > eps ? Theme.Lime : better < -eps ? Theme.Red : Theme.Text, true));
                c.Add(Kit.Dim(was, Theme.FsTiny));
                Kit.Tip(c, () => tip + " Now " + was + ", with it " + now + ".");
                row.Add(c);
            };
            var a = p.Before; var b = p.After;
            add("icons/stat_score", p.ScoreBefore.ToString("0.0"), p.ScoreAfter.ToString("0.0"), p.ScoreAfter - p.ScoreBefore, 0.05,
                "How good buyers find it at $" + d.PlannedPrice.ToString("0") + "; 100 is the usual phone in the " + Defs.BandNames[(int)p.Band] + " group.");
            add("icons/stat_cost", "$" + a.UnitCost.ToString("0.00"), "$" + b.UnitCost.ToString("0.00"), a.UnitCost - b.UnitCost, 0.005,
                "What one phone costs to build: parts, assembly and the maker's 12%. New parts get cheaper every year.");
            add("icons/stat_heat", a.Heat.ToString("0.00") + " W", b.Heat.ToString("0.00") + " W", a.Heat - b.Heat, 0.005,
                "Heat. The body can lose " + b.Cooling.ToString("0.00") + " W; above that the phone slows down, above 140% it cannot be sold.");
            add("icons/axis_stamina", a.Hours.ToString("0.0") + " h", b.Hours.ToString("0.0") + " h", b.Hours - a.Hours, 0.05,
                "Hours of use: " + b.Wh.ToString("0.0") + " Wh of battery at " + b.Draw.ToString("0.00") + " W.");
            add("icons/stat_space", a.BatteryCells.ToString(), b.BatteryCells.ToString(), b.BatteryCells - a.BatteryCells, 0.5, "Board squares that the battery fills.");
            for (int k = 0; k < 5; k++)
            {
                if (k == 2 || Math.Abs(b.Axis[k] - a.Axis[k]) < 0.05) continue;
                add(ArtKeys.Axis(k), a.Axis[k].ToString("0.0"), b.Axis[k].ToString("0.0"), b.Axis[k] - a.Axis[k], 0.05, Defs.AxisNames[k] + " points.");
            }
            var line = Kit.Dim(d.Name + ": with it, and today", Theme.FsTiny);
            if (p.NoBoardEffect) line.text = "This changes what you can build next, not the " + d.Name + ".";
            else
            {
                var warns = new List<string>();
                if (a.Legal && !b.Legal) foreach (var i in b.Issues) if (i.Severity == Severity.Hard) warns.Add(i.Text);
                if (b.ThrottleFactor < a.ThrottleFactor - 0.001) warns.Add("It would run hot and slow down to " + (b.ThrottleFactor * 100).ToString("0") + "%");
                if (warns.Count > 0) { line.text = string.Join(". ", warns) + "."; line.style.color = Theme.Red; }
            }
            well.Add(line);
            return well;
        }
    }
}
