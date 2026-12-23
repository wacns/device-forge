using System;
using System.Collections.Generic;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.App
{
    /// <summary>
    /// The long story at a glance (docs/DEPTH.md 5.3): five chapters from 2000 to 2026. A strip of five round pictures for the
    /// title and the menu, and a sheet with a card for each: its years, how it went, its goal, and a way to play it again from
    /// the save made on its first day.
    /// </summary>
    public static class StoryScreen
    {
        private static int StartChapter(Game g) { return Game.ChapterOf(g.S.StartYear > 0 ? g.S.StartYear : 2000); }

        /// <summary>The chapter the company stands in: while an ending waits for its answer, still the one that ended.</summary>
        private static int Now(Game g) { return g.EraEndDue ? Mathf.Max(1, g.S.ChaptersEnded) : g.Chapter; }

        /// <summary>Five discs: finished ones with their grade, the running one with an amber ring, later ones dim. Takes no taps.</summary>
        public static VisualElement Strip(Game g, float size)
        {
            var row = new VisualElement { name = "story-strip", pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexShrink = 0;
            int now = Now(g), first = StartChapter(g);
            for (int c = 1; c <= Defs.Chapters.Length; c++)
            {
                var result = g.ResultOf(c);
                var d = Disc(c, size, result != null ? result.Grade : null, c == now, c > now || c < first);
                if (c > 1) d.style.marginLeft = 6;
                row.Add(d);
            }
            return row;
        }

        private static VisualElement Disc(int chapter, float size, string grade, bool now, bool dim)
        {
            var host = new VisualElement { pickingMode = PickingMode.Ignore };
            host.style.width = host.style.height = size;
            host.style.flexShrink = 0;
            var disc = new VisualElement { pickingMode = PickingMode.Ignore };
            disc.style.width = disc.style.height = size;
            disc.style.overflow = Overflow.Hidden;
            disc.style.backgroundColor = Theme.Well;
            Kit.Radius(disc, size / 2);
            var p = Kit.Pic(Defs.Chapters[chapter - 1].Picture, size, size, PictureFit.Cover);
            p.style.opacity = dim ? 0.35f : 1;
            disc.Add(p);
            Kit.Border(disc, now ? Theme.Amber : new Color(1, 1, 1, dim ? 0.15f : 0.4f), now ? 3 : 2);
            host.Add(disc);
            if (!string.IsNullOrEmpty(grade))
            {
                var l = Kit.Display(grade, 12, Theme.OnAmber, true);
                l.style.fontSize = 12;
                l.pickingMode = PickingMode.Ignore;
                l.style.position = Position.Absolute; l.style.right = -4; l.style.bottom = -3;
                l.style.minWidth = l.style.height = 18;
                l.style.backgroundColor = Theme.Lime;
                l.style.color = Theme.Ink;
                l.style.unityTextAlign = TextAnchor.MiddleCenter;
                Kit.Radius(l, 9);
                host.Add(l);
            }
            return host;
        }

        public static void Open(Shell shell)
        {
            var g = Session.G;
            if (g == null) return;
            using (Theme.Use(World.Sheet))
            {
                VisualElement card = null;
                var body = new VisualElement();
                Action fill = () =>
                {
                    body.Clear();
                    body.style.flexDirection = FlexDirection.Row;
                    body.style.flexWrap = Wrap.Wrap;
                    var saves = Session.ChapterSlots();
                    int now = Now(g), first = StartChapter(g);
                    for (int c = 1; c <= Defs.Chapters.Length; c++) body.Add(ChapterCard(shell, g, c, now, first, saves, () => shell.CloseModal(card)));
                };
                fill();
                card = shell.OpenSheet("The story", body, 900, true);
                shell.OnResize(card, fill);
            }
        }

        private static VisualElement ChapterCard(Shell shell, Game g, int c, int now, int first, Dictionary<int, string> saves, Action close)
        {
            var def = Defs.Chapters[c - 1];
            var box = Kit.Card(10);
            box.name = "story-" + c;
            // three beside each other everywhere: 192 u on the floor phone
            box.style.width = Length.Percent(32);
            box.style.marginRight = Length.Percent(1.3f);
            box.style.marginBottom = 8;
            bool ahead = c > now, before = c < first;
            if (c == now) box.AddToClassList("df-card--selected");

            var scene = new VisualElement { pickingMode = PickingMode.Ignore };
            scene.style.height = Layout.Compact ? 72 : 120;
            scene.style.overflow = Overflow.Hidden;
            Kit.Radius(scene, 10);
            var pic = Kit.Pic(def.Picture, 10, 10, PictureFit.Cover);
            pic.style.width = Length.Percent(100); pic.style.height = Length.Percent(100);
            pic.style.opacity = ahead || before ? 0.4f : 1;
            scene.Add(pic);
            box.Add(scene);

            var head = Kit.Row(0);
            head.style.marginTop = 6;
            var name = Kit.Display(def.Name, Theme.Fs, Theme.Text, true);
            name.style.flexShrink = 1;
            head.Add(name);
            head.Add(Kit.Spacer());
            var result = g.ResultOf(c);
            if (result != null)
            {
                var grade = Kit.Display(result.Grade, Theme.FsBig, Theme.Lime, true);
                grade.name = "story-grade-" + c;
                head.Add(grade);
            }
            else if (ahead) head.Add(Kit.Pic("icons/state_lock", 20));
            box.Add(head);
            box.Add(Kit.Dim(def.FirstYear + " to " + def.LastYear, Theme.FsTiny));

            var chip = Kit.Chip("icons/goal", Game.Money(def.NetWorthGoal));
            chip.style.marginTop = 6;
            chip.style.alignSelf = Align.FlexStart;
            Kit.Tip(chip, () => "The company should be worth " + Game.Money(def.NetWorthGoal) + " at the end of " + def.LastYear + ".");
            box.Add(chip);

            string slot;
            if (saves.TryGetValue(c, out slot))
            {
                var again = Kit.Button("Play again", () => shell.Alert("Back to " + def.FirstYear + "?", "The company you play now is kept as \"Company before\".", "Go back", () =>
                {
                    close();
                    Flows.LoadSlot(shell, slot);
                }));
                again.name = "story-play-" + c;
                again.style.marginTop = 6;
                box.Add(again);
            }
            return box;
        }
    }
}
