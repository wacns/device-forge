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
        private static int _generation;

        public static bool IsOpen { get { return _page != null && _page.panel != null; } }

        /// <summary>Opens the title. resume: runs after Continue closed it (go back to where the player was).</summary>
        public static void Open(Shell shell, Action resume)
        {
            if (IsOpen) return;
            using (Theme.Use(World.Stage)) _page = shell.OpenFull(Build(shell, resume), World.Stage, "scenes/title");
            _generation = Layout.Generation;
            var page = _page;
            Action relayout = () =>
            {
                // a new size class (a rotated or split tablet, another UI size): the same page in the new sizes
                if (_page != page || _generation == Layout.Generation) return;
                _generation = Layout.Generation;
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
            left.style.width = Mathf.Min(Layout.Compact ? 330 : 420, Layout.Safe.width * 0.5f);
            var name = Kit.Display("SOLDERLINE", 96, Theme.Text, true);
            name.name = "title-name";
            name.style.fontSize = Layout.Compact ? 46 : 58;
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
            var shelf = Shelf(Layout.Compact ? 96 : Layout.Regular ? 150 : 190, 4);
            if (shelf != null)
            {
                shelf.style.position = Position.Absolute;
                shelf.style.right = Length.Percent(9);
                shelf.style.bottom = Length.Percent(17);
                root.Add(shelf);
            }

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

        /// <summary>The best phones side by side, lowest score first; null when the shelf is empty.</summary>
        public static VisualElement Shelf(float height, int max)
        {
            var list = Sorted();
            if (list.Count == 0) return null;
            var row = new VisualElement();
            row.name = "shelf-phones";
            row.pickingMode = PickingMode.Ignore;
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.FlexEnd;
            for (int i = Mathf.Min(max, list.Count) - 1; i >= 0; i--)
            {
                float h = height * (i == 0 ? 1f : 0.82f);
                var p = ProductThumb.Make(list[i].Design, h * 0.62f, h);
                row.Add(p);
            }
            return row;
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
                        c.style.width = Layout.Compact ? 150 : 180;
                        c.style.marginRight = 8; c.style.marginBottom = 8;
                        c.style.alignItems = Align.Center;
                        c.Add(ProductThumb.Make(e.Design, 90, Layout.Compact ? 104 : 130));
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
