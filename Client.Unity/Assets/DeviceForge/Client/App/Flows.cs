using System;
using System.Collections.Generic;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.App
{
    /// <summary>
    /// Cross-screen flows: turning game events into toasts and modals, the menu, new game, save/load.
    /// Set pieces and the specialised modals (launch, review reveal, dilemma, year-end) register
    /// themselves through the hooks below so this file stays small.
    /// </summary>
    public static class Flows
    {
        /// <summary>Optional handlers screens install for richer presentation (review reveal, dilemma modal, ...).</summary>
        public static readonly Dictionary<EventKind, Action<Shell, GameEvent>> Handlers = new Dictionary<EventKind, Action<Shell, GameEvent>>();

        // Cross-screen entry points, installed by the file that owns each dialog (via [AppInit]).
        // Callers must null-check: the owner may not be built yet.
        public static Action<Shell, int> OpenLaunch;    // product id: price, venue, marketing, focus group, commit (Screens/LaunchModal.cs)
        public static Action<Shell, int> OpenOrder;     // product id: batch size, rush, forecast fan (Screens/OrderModal.cs)
        public static Action<Shell, int> OpenReview;    // product id: reviews, rating waterfall, counterfactuals, shelf view (Screens/Review*.cs)
        public static Action<Shell, int> OpenProduct;   // product id: product detail (Screens/Products*.cs)
        public static Action<Shell, int> OpenDilemma;   // dilemma id (Screens/DilemmaModal.cs)
        public static Action<Shell> OpenMiniPick;       // the Assembly miniaturise pick (Screens/Research*.cs)
        public static Action<Shell> OpenYearEnd;        // last year's report (SetPieces/YearEnd.cs)

        public static void HandleEvents(Shell shell, List<GameEvent> evs)
        {
            foreach (var e in evs)
            {
                Action<Shell, GameEvent> h;
                if (Handlers.TryGetValue(e.Kind, out h)) { h(shell, e); continue; }
                switch (e.Kind)
                {
                    case EventKind.OfferNew: shell.Toast(e.Text, Theme.Amber, IconKind.Offers, () => shell.Show(ScreenId.Offers)); break;
                    case EventKind.ResearchDone: shell.Toast(e.Text, Theme.Teal, IconKind.Flask, () => shell.Show(ScreenId.Research)); break;
                    case EventKind.PrototypeReady: shell.Toast(e.Text + ". Commit its launch.", Theme.Lime, IconKind.Bench, () => shell.Show(ScreenId.Products)); break;
                    case EventKind.Launched: shell.Toast(e.Text, Theme.Lime, IconKind.Products, () => shell.Show(ScreenId.Products)); break;
                    case EventKind.RivalLaunched: case EventKind.RivalReaction: shell.Toast(e.Text, Theme.OwnerColor(e.Rival, 0), IconKind.Market, () => shell.Show(ScreenId.Market)); break;
                    case EventKind.LowStock: shell.Toast(e.Text, Theme.Warn, IconKind.Warn, () => shell.Show(ScreenId.Products)); break;
                    case EventKind.SoldOut: shell.Toast(e.Text, Theme.Amber, IconKind.Products); break;
                    case EventKind.Insolvency: case EventKind.OverdraftWarning: shell.Toast(e.Text, Theme.Red, IconKind.Warn, () => shell.Show(ScreenId.Finance)); break;
                    case EventKind.Bankrupt: OpenBankrupt(shell); break;
                    case EventKind.DilemmaNew: shell.Toast(e.Text, Theme.Warn, IconKind.Warn, () => shell.Show(ScreenId.Home)); break;
                    case EventKind.ExpoInvite: shell.Toast(e.Text, Theme.Amber, IconKind.Trophy, () => shell.Show(ScreenId.Home)); break;
                    case EventKind.ExpoAwards: shell.Toast(e.Text, Theme.Amber, IconKind.Trophy); break;
                    case EventKind.YearEnd: shell.Toast(e.Text, Theme.Teal, IconKind.Finance, () => shell.Show(ScreenId.Finance)); break;
                    case EventKind.FacilityUnlocked: shell.Toast(e.Text, Theme.Lime, IconKind.Home, () => shell.Show(ScreenId.Company)); break;
                    default: if (!string.IsNullOrEmpty(e.Text)) shell.Toast(e.Text, Theme.TextDim); break;
                }
            }
        }

        // ---------------------------------------------------------------- menu

        public static void OpenMenu(Shell shell)
        {
            var col = Kit.Col(12);
            col.Add(Kit.Title("Solderline"));
            col.Add(Kit.Dim("Everything is saved on this PC. No accounts, nothing online."));
            col.Add(Kit.Divider());
            VisualElement card = null;
            col.Add(Kit.Button("Resume", () => shell.CloseModal(card), Kit.BtnKind.Primary));
            col.Add(Kit.Button("Save game", () => { shell.CloseModal(card); OpenSave(shell); }));
            col.Add(Kit.Button("Load game", () => { shell.CloseModal(card); OpenLoad(shell); }));
            col.Add(Kit.Button("New game", () => { shell.CloseModal(card); OpenNewGame(shell, false); }));
            col.Add(Kit.Button("Settings", () => { shell.CloseModal(card); OpenSettings(shell); }));
            col.Add(Kit.Button("Save and quit", () => { Session.Save("auto_latest"); Application.Quit(); }, Kit.BtnKind.Danger));
            card = shell.OpenModal(col, 460);
        }

        public static void OpenSave(Shell shell)
        {
            var col = Kit.Col(12);
            col.Add(Kit.Title("Save game"));
            var field = new TextField { value = Session.G.S.CompanyName + " " + Session.G.Year };
            field.AddToClassList("df-field");
            col.Add(field);
            VisualElement card = null;
            var row = Kit.Row(10);
            row.Add(Kit.Button("Cancel", () => shell.CloseModal(card), Kit.BtnKind.Ghost));
            row.Add(Kit.Spacer());
            row.Add(Kit.Button("Save", () =>
            {
                string slot = Sanitize(field.value);
                bool ok = Session.Save(slot);
                shell.CloseModal(card);
                shell.Toast(ok ? "Saved as \"" + slot + "\"" : "Could not save", ok ? Theme.Lime : Theme.Red, IconKind.Save);
            }, Kit.BtnKind.Primary));
            col.Add(row);
            card = shell.OpenModal(col, 520);
        }

        private static string Sanitize(string s)
        {
            var chars = new List<char>();
            foreach (var c in s) chars.Add(char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_' ? c : '_');
            var r = new string(chars.ToArray()).Trim();
            return r.Length == 0 ? "save" : r;
        }

        public static void OpenLoad(Shell shell)
        {
            var col = Kit.Col(10);
            col.Add(Kit.Title("Load game"));
            var slots = Session.Slots();
            VisualElement card = null;
            if (slots.Count == 0) col.Add(Kit.Dim("No saves yet."));
            var scroll = Kit.Scroll();
            scroll.style.maxHeight = 520;
            foreach (var s in slots)
            {
                var slot = s.Slot;
                var row = new VisualElement();
                row.AddToClassList("df-row");
                var info = Kit.Col(2);
                info.Add(Kit.Strong(s.Slot));
                info.Add(Kit.Dim(s.Company + " · " + s.Date + " · " + Game.Money(s.Cash) + " · saved " + s.Written.ToString("g")));
                row.Add(info);
                row.Add(Kit.Spacer());
                row.Add(Kit.Button("Load", () =>
                {
                    if (Session.Load(slot)) { shell.CloseModal(card); shell.Show(ScreenId.Home); shell.Toast("Loaded \"" + slot + "\"", Theme.Lime, IconKind.Save); }
                    else shell.Toast("That save could not be read", Theme.Red, IconKind.Warn);
                }, Kit.BtnKind.Normal, true));
                scroll.Add(row);
            }
            col.Add(scroll);
            col.Add(Kit.Button("Close", () => shell.CloseModal(card), Kit.BtnKind.Ghost));
            card = shell.OpenModal(col, 720);
        }

        public static void OpenSettings(Shell shell)
        {
            var col = Kit.Col(14);
            col.Add(Kit.Title("Settings"));
            VisualElement card = null;
            col.Add(Toggle("Reduce motion", Tween.ReduceMotion, v => Tween.ReduceMotion = v));
            col.Add(Toggle("Pause on offers", Session.PauseOnOffer, v => Session.PauseOnOffer = v));
            col.Add(Toggle("Pause on dilemmas", Session.PauseOnDilemma, v => Session.PauseOnDilemma = v));
            col.Add(Toggle("Pause when a prototype is ready", Session.PauseOnPrototype, v => Session.PauseOnPrototype = v));
            col.Add(Toggle("Pause on launches", Session.PauseOnLaunch, v => Session.PauseOnLaunch = v));
            col.Add(Toggle("Pause on low stock", Session.PauseOnLowStock, v => Session.PauseOnLowStock = v));
            col.Add(Toggle("Pause at year end", Session.PauseOnYearEnd, v => Session.PauseOnYearEnd = v));
            var vol = Kit.Row(12);
            vol.Add(Kit.Text("Sound volume"));
            vol.Add(Kit.Slider(0, 1, Sfx.Volume, v => Sfx.Volume = v));
            col.Add(vol);
            var music = Kit.Row(12);
            music.Add(Kit.Text("Music"));
            music.Add(Kit.Slider(0, 1, Synth.MusicVolume, v => Synth.SetMusicVolume(v)));
            col.Add(music);
            col.Add(Toggle("Pip's tips", DeviceForge.Client.Tutorial.Pip.Enabled, v => DeviceForge.Client.Tutorial.Pip.Enabled = v));
            col.Add(Kit.Button("Done", () => shell.CloseModal(card), Kit.BtnKind.Primary));
            card = shell.OpenModal(col, 560);
        }

        public static VisualElement Toggle(string label, bool value, Action<bool> set)
        {
            var row = new VisualElement();
            row.AddToClassList("df-row");
            row.Add(Kit.Text(label));
            row.Add(Kit.Spacer());
            bool v = value;
            var chip = Kit.Chip(v ? "On" : "Off", v ? Theme.Lime : Theme.TextDim, v);
            row.Add(chip);
            row.RegisterCallback<ClickEvent>(_ =>
            {
                v = !v; set(v); Sfx.Click();
                var n = Kit.Chip(v ? "On" : "Off", v ? Theme.Lime : Theme.TextDim, v);
                row.Remove(row[row.childCount - 1]);
                row.Add(n);
            });
            return row;
        }

        // ---------------------------------------------------------------- new game

        public static void OpenNewGame(Shell shell, bool first)
        {
            var col = Kit.Col(16);
            col.Add(Kit.Display("SOLDERLINE", 44, Theme.Amber, true));
            col.Add(Kit.Text("January 2000. A garage, a soldering iron, two engineers and $1.5M. Design the pocket devices of the age, part by part, and outlast rivals who answer every launch you make."));
            col.Add(Kit.Divider());
            col.Add(Kit.Caps("Company name"));
            var name = new TextField { value = "Pip & Co." };
            name.AddToClassList("df-field");
            col.Add(name);
            col.Add(Kit.Caps("Company colour"));
            int color = 0;
            var swatches = Kit.Row(8);
            var sw = new List<VisualElement>();
            for (int i = 0; i < Theme.CompanyHex.Length; i++)
            {
                int idx = i;
                var s = Kit.Dot(Theme.Company(i), 34);
                Kit.Border(s, i == 0 ? Theme.Text : new Color(0, 0, 0, 0), 3);
                s.RegisterCallback<ClickEvent>(_ => { color = idx; foreach (var x in sw) Kit.Border(x, new Color(0, 0, 0, 0), 3); Kit.Border(s, Theme.Text, 3); Sfx.Click(); });
                sw.Add(s);
                swatches.Add(s);
            }
            col.Add(swatches);
            var seedField = new TextField { value = UnityEngine.Random.Range(1000, 99999).ToString() };
            seedField.AddToClassList("df-field");
            var seedRow = Kit.Row(12);
            seedRow.Add(Kit.Caps("World seed"));
            seedField.style.width = 160;
            seedRow.Add(seedField);
            col.Add(seedRow);
            VisualElement card = null;
            var row = Kit.Row(10);
            if (!first) row.Add(Kit.Button("Cancel", () => shell.CloseModal(card), Kit.BtnKind.Ghost));
            row.Add(Kit.Spacer());
            row.Add(Kit.Button("Open the garage", () =>
            {
                ulong seed;
                if (!ulong.TryParse(seedField.value, out seed)) seed = (ulong)Math.Abs(seedField.value.GetHashCode());
                Session.NewGame(seed, string.IsNullOrWhiteSpace(name.value) ? "Pip & Co." : name.value.Trim(), color);
                shell.CloseModal(card);
                shell.Show(ScreenId.Home);
            }, Kit.BtnKind.Primary));
            col.Add(row);
            card = shell.OpenModal(col, 760, !first);
        }

        public static void OpenBankrupt(Shell shell)
        {
            var col = Kit.Col(14);
            col.Add(Kit.Display("BANKRUPT", 44, Theme.Red, true));
            col.Add(Kit.Text("Cash stayed below the overdraft floor for eight weeks and the creditors took the lab."));
            VisualElement card = null;
            var row = Kit.Row(10);
            row.Add(Kit.Button("Load a save", () => { shell.CloseModal(card); OpenLoad(shell); }));
            row.Add(Kit.Spacer());
            row.Add(Kit.Button("New game", () => { shell.CloseModal(card); OpenNewGame(shell, true); }, Kit.BtnKind.Primary));
            col.Add(row);
            card = shell.OpenModal(col, 620, false);
        }
    }
}
