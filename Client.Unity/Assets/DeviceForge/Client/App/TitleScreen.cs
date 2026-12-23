using System;
using System.Collections.Generic;
using DeviceForge.Client.Screens;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.App
{
    /// <summary>
    /// The title (docs/VISUAL.md §3.9): the garage at night with the player's best phones on its sill, Continue, New company,
    /// Load and the gear. It lies over the loaded, paused game, so Continue only takes it away.
    /// </summary>
    public static class TitleScreen
    {
        private static VisualElement _page;

        public static bool IsOpen { get { return _page != null && _page.panel != null; } }

        /// <summary>Opens the title. resume: runs after Continue closed it (go back to where the player was).</summary>
        public static void Open(Shell shell, Action resume)
        {
            if (IsOpen) return;
            using (Theme.Use(World.Stage)) _page = shell.OpenFull(Build(shell, resume), World.Stage, "scenes/title");
            var page = _page;
            Action relayout = () =>
            {
                // another size, text size or safe area (a turned phone, a split tablet): the same page in the new sizes
                if (_page != page || Layout.LastChange == LayoutChange.None) return;
                page.Clear();
                using (Theme.Use(World.Stage)) { var c = Build(shell, resume); c.style.flexGrow = 1; page.Add(c); }
            };
            Layout.Changed += relayout;
            page.RegisterCallback<DetachFromPanelEvent>(_ => Layout.Changed -= relayout);
        }

        public static void Close(Shell shell)
        {
            var p = _page;
            _page = null;
            shell.CloseModal(p);
            Art.Release("scenes/title");
        }

        private static VisualElement Build(Shell shell, Action resume)
        {
            var t = Theme.T;
            var g = Session.G;
            var root = new VisualElement();
            root.name = "title";

            // left third: name and buttons
            var left = Kit.Col(0);
            left.style.position = Position.Absolute;
            left.style.left = Layout.Compact ? 24 : Layout.Regular ? 40 : 72;
            left.style.top = 0; left.style.bottom = 0;
            left.style.justifyContent = Justify.Center;
            left.style.alignItems = Align.FlexStart;
            left.style.width = Mathf.Min(Layout.Compact ? 330 : Layout.Regular ? 470 : 600, Layout.Safe.width * 0.6f);
            if (!Layout.Compact)
            {
                // squarer screens crop the picture: the words would lie on the garage door, so they get a dark plate
                left.style.top = StyleKeyword.Auto; left.style.bottom = Layout.Regular ? 40 : 72;
                left.style.backgroundColor = new Color(0.07f, 0.05f, 0.18f, 0.8f);
                Kit.Radius(left, 28);
                Kit.Pad(left, 28);
            }
            var name = Kit.Display("SOLDER<color=#FFB02E>LINE</color>", 96, Theme.Text, true);
            name.name = "title-name";
            name.style.fontSize = Layout.Compact ? 46 : Layout.Regular ? 62 : 84;
            name.style.whiteSpace = WhiteSpace.NoWrap;
            left.Add(name);

            bool can = g != null && !g.S.Bankrupt;
            if (can)
            {
                var go = Kit.ActionButton("Continue", "icons/nav_home", () => { Close(shell); resume?.Invoke(); }, Kit.BtnKind.Primary);
                go.name = "title-continue";
                Big(go, t);
                left.Add(go);
                left.Add(CompanyLine(g));
                var story = StoryScreen.Strip(g, Layout.Compact ? 34 : 46);
                story.style.marginTop = Layout.Compact ? 8 : 12;
                left.Add(story);
            }
            var fresh = Kit.ActionButton("New company", "icons/state_new", () => Flows.OpenNewGame(shell, false), can ? Kit.BtnKind.Normal : Kit.BtnKind.Primary);
            fresh.name = "title-new";
            var load = Kit.ActionButton("Load", "icons/act_save", () => Flows.OpenLoad(shell));
            load.name = "title-load";
            var row = Kit.Row(0);
            row.style.marginTop = can ? 12 : 20;
            row.Add(fresh);
            load.style.marginLeft = 8;
            row.Add(load);
            left.Add(row);
            root.Add(left);

            // the best phones on the sill, best in front
            Sill(root);

            var pip = Kit.Pic("people/pip_wave", Layout.Compact ? 92 : 140);
            pip.style.position = Position.Absolute;
            pip.style.right = Layout.Compact ? 8 : 24; pip.style.bottom = 4;
            Kit.Bob(pip, 2);
            root.Add(pip);

            var corner = new VisualElement();
            corner.style.position = Position.Absolute;
            corner.style.right = 8; corner.style.top = 8;
            corner.style.flexDirection = FlexDirection.Row;
            if (ShelfStore.Load().Entries.Count > 0)
            {
                var s = Kit.PicButton("icons/trophy_device", null, () => OpenShelf(shell), "Your best phones", 32);
                s.name = "title-shelf";
                corner.Add(s);
            }
            var gear = Kit.PicButton("icons/act_settings", null, () => Flows.OpenSettings(shell), "Settings", 32);
            gear.name = "title-settings";
            corner.Add(gear);
            if (!Application.isMobilePlatform)
            {
                var quit = Kit.IconButton(IconKind.Close, Flows.SaveAndQuit, () => "Quit", Theme.Text);
                quit.name = "title-quit";
                corner.Add(quit);
            }
            root.Add(corner);
            return root;
        }

        /// <summary>Up to three phones on the window sill of the picture (1280 x 576, filling the screen from its bottom right corner).</summary>
        private static void Sill(VisualElement root)
        {
            var best = Sorted();
            int n = Mathf.Min(3, best.Count);
            if (n == 0) return;
            float k = Mathf.Max(Layout.Canvas.x / 1280f, Layout.Canvas.y / 576f);
            float x0 = Layout.Canvas.x - (1280 - 905) * k - Layout.Safe.xMin, x1 = Layout.Canvas.x - (1280 - 1083) * k - Layout.Safe.xMin;
            float y = Layout.Canvas.y - (576 - 374) * k - Layout.Safe.yMin;
            for (int i = n - 1; i >= 0; i--)
                root.Add(SetPieces.StageKit.StandingStill(best[i].Design, 118 * k, new Vector2(Mathf.Lerp(x0, x1, (i + 0.5f) / n), y)));
        }

        private static void Big(Button b, Tokens t)
        {
            b.style.height = Layout.Compact ? 54 : 60;
            b.style.minWidth = Layout.Compact ? 200 : 240;
            b.style.marginTop = Layout.Compact ? 14 : 24;
            b.style.fontSize = t.FsBig;
        }

        /// <summary>The running company in one line: colour, name, month, cash.</summary>
        internal static VisualElement CompanyLine(Game g)
        {
            var row = Kit.Row(0);
            row.name = "company-line";
            row.style.marginTop = 8;
            row.Add(Kit.Dot(Theme.Company(g.S.CompanyColor), 14));
            var n = Kit.Strong(g.S.CompanyName, Theme.FsSmall);
            n.style.marginLeft = 6;
            n.style.whiteSpace = WhiteSpace.NoWrap;
            row.Add(n);
            var d = Kit.Chip("icons/calendar", Month(g.S.Week));
            d.style.marginLeft = 10;
            row.Add(d);
            var c = Kit.Chip("icons/cash", Game.Money(g.S.Cash));
            c.style.marginLeft = 6;
            row.Add(c);
            return row;
        }

        /// <summary>"Wk 9 · Feb 2001" as "Feb 2001".</summary>
        internal static string Month(int week)
        {
            string d = Game.DateString(week) ?? "";
            int dot = d.IndexOf('·');
            return dot >= 0 ? d.Substring(dot + 1).Trim() : d;
        }

        private static List<ShelfEntry> Sorted()
        {
            var list = new List<ShelfEntry>();
            foreach (var e in ShelfStore.Load().Entries) if (e != null && e.Design != null) list.Add(e);
            list.Sort((a, b) => b.Rating.CompareTo(a.Rating));
            return list;
        }

        /// <summary>The shelf sheet: every company's best phone with its score and years.</summary>
        public static void OpenShelf(Shell shell)
        {
            using (Theme.Use(World.Sheet))
            {
                VisualElement body;
                var list = Sorted();
                if (list.Count == 0) body = Kit.Empty("scenes/empty_products", "Your best phones stand here");
                else
                {
                    body = new VisualElement();
                    body.style.flexDirection = FlexDirection.Row;
                    body.style.flexWrap = Wrap.Wrap;
                    foreach (var e in list)
                    {
                        var c = Kit.Card(12);
                        c.style.width = Layout.Compact ? 188 : 220;
                        c.style.marginRight = 8; c.style.marginBottom = 8;
                        c.style.alignItems = Align.Center;
                        c.Add(ProductThumb.Make(e.Design, Layout.Compact ? 160 : 190, Layout.Compact ? 160 : 190));
                        c.Add(Kit.Display(e.Phone, Theme.Fs, Theme.Text, true));
                        var star = Kit.Chip("icons/star", e.Rating.ToString("0.0"));
                        star.style.marginTop = 4;
                        c.Add(star);
                        var who = Kit.Row(0);
                        who.style.marginTop = 6;
                        who.Add(Kit.Dot(Theme.Company(e.Color), 10));
                        var w = Kit.Dim(e.Company + ", " + e.FromYear + (e.ToYear > e.FromYear ? "-" + e.ToYear : ""), Theme.FsTiny);
                        w.style.marginLeft = 5;
                        w.style.flexShrink = 1;
                        who.Add(w);
                        c.Add(who);
                        body.Add(c);
                    }
                }
                shell.OpenSheet("Best phones", body, 900, true);
            }
        }
    }
}
