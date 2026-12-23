using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.Tutorial;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.SetPieces
{
    /// <summary>
    /// The first page of a chapter (docs/DEPTH.md 5.3): one full picture, one rule, and which of our phones will miss
    /// something and when. Chapter 3 shows on our own newest phone what the chapter is about: the keypad leaves.
    /// One button goes on. A tap ends the show, never the page.
    /// </summary>
    public static class ChapterOpen
    {
        [AppInit(91)]
        private static void Register(Shell shell)
        {
            Flows.Handlers[EventKind.ChapterOpens] = (sh, e) =>
            {
                // the first chapter opens with the lesson, or with the bench
                if (e.Id <= 1 && Session.G != null && Session.G.S.StartYear <= Defs.StartYear) return;
                if (!Play(sh, e.Id)) sh.Toast("Chapter " + e.Id + ": " + Defs.Chapters[Mathf.Clamp(e.Id, 1, Defs.Chapters.Length) - 1].Name, Theme.Amber, "icons/star");
            };
        }

        /// <summary>One phone on sale and the first thing shops will want that it does not have.</summary>
        public struct Miss { public Product Phone; public int Year; public string What; }

        /// <summary>For every phone we sell: what it will miss first in the years of the chapter. The nearest years first.</summary>
        public static List<Miss> Misses(Game g, int chapter)
        {
            var list = new List<Miss>();
            var c = Defs.Chapters[Mathf.Clamp(chapter, 1, Defs.Chapters.Length) - 1];
            foreach (var p in g.S.Products)
            {
                if (p.Owner >= 0 || !g.OnSale(p)) continue;
                for (int y = Math.Max(c.FirstYear, g.Year); y <= c.LastYear; y++)
                {
                    var names = g.WillMiss(p.Id, y);
                    if (names.Count == 0) continue;
                    list.Add(new Miss { Phone = p, Year = y, What = names[0] });
                    break;
                }
            }
            list.Sort((a, b) => a.Year != b.Year ? a.Year.CompareTo(b.Year) : b.Phone.Id.CompareTo(a.Phone.Id));
            return list;
        }

        public static bool Play(Shell shell, int chapter)
        {
            var g = Session.G;
            if (g == null || g.S.Bankrupt || chapter < 1 || chapter > Defs.Chapters.Length) return false;
            return SetPiece.Run(shell, st => { if (Session.G == g) Build(st, g, chapter); else st.Close(); });
        }

        private static Product NewestKeypad(Game g)
        {
            Product best = null;
            foreach (var p in g.S.Products) if (p.Owner < 0 && p.LaunchWeek >= 0 && p.Design != null && p.Design.Input < (int)InputKind.Touch && (best == null || p.LaunchWeek >= best.LaunchWeek)) best = p;
            return best;
        }

        private static Design TouchPhone(Game g)
        {
            var d = g.TypicalPhone(Band.Flagship);
            return d != null && d.Input >= (int)InputKind.Touch ? d : null;
        }

        private static void Build(SetPieceStage st, Game g, int chapter)
        {
            bool relay = st.Relaying;
            st.BeginPhase("chapter", int.MaxValue);
            st.Relayout = () => Build(st, g, chapter);
            var c = Defs.Chapters[chapter - 1];
            bool compact = st.Compact || st.H < 560;
            var safe = st.Safe;
            string picture = Art.Has(c.Picture) ? c.Picture : ArtKeys.Room(g.S.Facility);
            st.Back.Add(new SceneArt(st, picture, 1280, 576, 0.5f, 0.6f));
            st.Back.Add(StageKit.Shade(false, st.Screen.y * 0.62f, 0.9f));
            st.Back.Add(StageKit.Shade(true, st.Screen.y * 0.3f, 0.6f));

            // ---- whose turn it is: the number of the chapter as five dots, its name, its years
            var top = new VisualElement { pickingMode = PickingMode.Ignore };
            top.style.flexDirection = FlexDirection.Row;
            top.style.alignItems = Align.Center;
            var ribbon = StageKit.Ribbon(c.Name, compact ? 30 : 56, -3);
            ribbon.name = "chapter-name";
            top.Add(ribbon);
            var dots = new VisualElement { pickingMode = PickingMode.Ignore };
            dots.style.flexDirection = FlexDirection.Row;
            dots.style.marginLeft = compact ? 18 : 32;
            for (int i = 1; i <= Defs.Chapters.Length; i++)
            {
                var d = Kit.Dot(i < chapter ? Theme.Lime : i == chapter ? Theme.Amber : new Color(1, 1, 1, 0.35f), i == chapter ? (compact ? 16 : 26) : compact ? 11 : 18);
                d.style.marginRight = 6;
                dots.Add(d);
            }
            dots.style.alignItems = Align.Center;
            top.Add(dots);
            var years = Kit.Display(c.FirstYear + " - " + c.LastYear, Theme.FsBig, Theme.Text, true);
            years.style.marginLeft = 10;
            years.style.whiteSpace = WhiteSpace.NoWrap;
            top.Add(years);
            StageKit.Put(top, 0, compact ? 4 : 16);
            safe.Add(top);

            // ---- along the bottom: Pip and the rule; our phones that will miss something; the button
            var foot = new VisualElement { pickingMode = PickingMode.Ignore };
            foot.style.position = Position.Absolute;
            foot.style.left = foot.style.right = foot.style.bottom = 0;
            safe.Add(foot);
            var misses = Misses(g, chapter);
            VisualElement row = null;
            if (misses.Count > 0)
            {
                row = new VisualElement { name = "chapter-misses", pickingMode = PickingMode.Ignore };
                row.style.flexDirection = FlexDirection.Row;
                row.style.justifyContent = Justify.FlexEnd;
                row.style.marginBottom = compact ? 6 : 16;
                int room = Mathf.Max(1, (int)(st.W / (compact ? 210 : 320)));
                for (int i = 0; i < misses.Count && i < Mathf.Min(3, room); i++)
                {
                    var m = misses[i];
                    var card = StageKit.Panel(compact ? 6 : 12);
                    card.style.flexDirection = FlexDirection.Row;
                    card.style.alignItems = Align.Center;
                    card.style.marginLeft = 8;
                    card.Add(StageKit.Still(m.Phone.Design, compact ? 64 : 110));
                    var col = new VisualElement { pickingMode = PickingMode.Ignore };
                    col.style.marginLeft = 4; col.style.marginRight = 6;
                    col.Add(Kit.Strong(m.Phone.Name, Theme.FsSmall));
                    var when = Kit.Row(4);
                    when.Add(Kit.Pic("icons/state_warn", compact ? 20 : 30));
                    when.Add(Kit.Display(m.Year.ToString(), Theme.Fs, Theme.Warn, true));
                    col.Add(when);
                    col.Add(Kit.Text(m.What, Theme.FsSmall, Theme.Text));
                    card.Add(col);
                    Kit.Tip(card, () => "From " + m.Year + " shops expect this: " + m.What + ". The " + m.Phone.Name + " does not have it, so its score will drop then.");
                    row.Add(card);
                }
                foot.Add(row);
            }
            var line = new VisualElement { pickingMode = PickingMode.Ignore };
            line.style.flexDirection = FlexDirection.Row;
            line.style.alignItems = Align.Center;
            var pip = Kit.Pic("people/pip_wow", compact ? 76 : 150);
            line.Add(pip);
            var say = new VisualElement { pickingMode = PickingMode.Ignore };
            say.style.backgroundColor = Theme.Text;
            Kit.Radius(say, 16); Kit.Pad(say, compact ? 10 : 18);
            say.style.marginLeft = 6; say.style.marginRight = 14;
            say.style.flexShrink = 1; say.style.flexGrow = 1; say.style.minWidth = 0;
            var rule = Kit.Strong(c.Rule, Theme.FsBig, Theme.OnAmber);
            rule.name = "chapter-rule";
            rule.style.whiteSpace = WhiteSpace.Normal;
            if (compact) rule.style.fontSize = 17;
            say.Add(rule);
            line.Add(say);
            var go = Kit.ActionButton("Let's go", null, () => { st.Done(); st.Close(); }, Kit.BtnKind.Primary);
            go.name = "chapter-go";
            go.style.minWidth = compact ? 130 : 200;
            line.Add(go);
            foot.Add(line);

            // ---- the day the keypad leaves the phone
            var old = chapter == 3 && !relay ? NewestKeypad(g) : null;
            var glass = chapter == 3 ? TouchPhone(g) : null;
            var prev = SetPiece.Preview;
            VisualElement phone = null;
            if (glass != null && prev != null)
            {
                float size = Mathf.Min(st.H * (compact ? 0.62f : 0.6f), st.W * 0.45f);
                phone = SetPiece.DeviceView(old != null ? old.Design : glass, size, 0, false);
                phone.name = "chapter-phone";
                StageKit.Put(phone, 0, compact ? 44 : 90);
                safe.Add(phone);
                prev.FaceFront(0.01f);
            }
            if (!relay) st.OnClosed = () => { SetPiece.RestorePreview(); Art.Release("scenes/chapter_"); };

            // the page waits for its button; a tap elsewhere only hurries the show along
            Action end = () =>
            {
                Tween.Cancel(ribbon); Tween.Cancel(foot);
                ribbon.style.opacity = foot.style.opacity = 1;
                ribbon.style.scale = new Scale(Vector3.one);
                if (phone != null && old != null && (prev.Shown == null || prev.Shown.Input < (int)InputKind.Touch)) prev.ShowDesign(glass, SetPiece.ShellColor(old.Design));
                st.Done();
            };
            st.OnSkip = end;
            if (relay) { end(); return; }
            if (st.Reduced) { end(); SetPiece.Fade(st.Root, 0, 1, 1f); return; }
            Tween.FadeIn(st.Root, 0.5f);
            Sfx.Fanfare();
            Tween.PopIn(ribbon, 0.4f, 0.4f);
            foot.style.opacity = 0;
            st.At(0.9f, () => { Tween.FadeIn(foot, 0.3f); Tween.PopIn(pip, 0.35f); Sfx.Whoosh(); });
            if (phone != null && old != null) st.At(1.8f, () => prev.KeypadLeaves(old.Design, glass, SetPiece.ShellColor(old.Design), st.Guard(() => { Reward.Confetti(40, 1.4f); Kit.Haptic(HapticKind.Stamp); })));
            st.At(phone != null && old != null ? 3.6f : 1.6f, st.Done);
        }
    }
}
