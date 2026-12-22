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
        public static Action<Shell, int> OpenClone;     // the copy's product id: your phone and a rival's copy side by side (Screens/CloneCard.cs)
        public static Action<Shell> OpenYearEnd;        // last year's report (SetPieces/YearEnd.cs)

        // ---------------------------------------------------------------- cards that wait their turn

        private static readonly Queue<KeyValuePair<Game, Action>> Cards = new Queue<KeyValuePair<Game, Action>>();

        /// <summary>
        /// Opens a card now, or, while another card, sheet or set piece is open, as soon as the last one closes (in order).
        /// A card still waiting when another game is loaded is dropped.
        /// </summary>
        public static void WhenClear(Shell shell, Action open)
        {
            if (Cards.Count == 0 && !shell.ModalOpen) { open(); return; }
            Cards.Enqueue(new KeyValuePair<Game, Action>(Session.G, open));
        }

        private static float _clearSince = -1;

        /// <summary>Called every frame: opens the next waiting card once nothing covers the game.</summary>
        public static void PumpCards(Shell shell)
        {
            if (Cards.Count == 0 || shell.ModalOpen) { _clearSince = -1; return; }
            if (_clearSince < 0) _clearSince = Time.unscaledTime;
            if (Time.unscaledTime - _clearSince < 0.4f) return;   // a set piece queued behind the last one opens first
            var c = Cards.Dequeue();
            _clearSince = -1;
            if (c.Key == Session.G) c.Value();
        }

        /// <summary>Drops the waiting cards (scripted runs).</summary>
        public static void ClearCards() { Cards.Clear(); }

        public static int CardsWaiting { get { return Cards.Count; } }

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
                    case EventKind.RivalClone:
                        if (OpenClone == null) goto case EventKind.RivalLaunched;
                        int copy = e.ProductId;
                        WhenClear(shell, () => OpenClone(shell, copy));
                        break;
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

        /// <summary>The menu (LAYOUT §4.9): a sheet on Compact (company on the left, rows on the right), a card elsewhere.</summary>
        public static void OpenMenu(Shell shell)
        {
            var t = Theme.T;
            VisualElement card = null;
            var rows = Kit.Col(Layout.Wide ? 12 : 8);
            rows.style.flexGrow = 1;
            rows.Add(Kit.Button("Resume", () => shell.CloseModal(card), Kit.BtnKind.Primary));
            if (Session.G != null) rows.Add(Kit.Button("Save game", () => { shell.CloseModal(card); OpenSave(shell); }));
            rows.Add(Kit.Button("Load game", () => { shell.CloseModal(card); OpenLoad(shell); }));
            rows.Add(Kit.Button("New game", () => { shell.CloseModal(card); OpenNewGame(shell, false); }));
            rows.Add(Kit.Button("Settings", () => { shell.CloseModal(card); OpenSettings(shell); }));
            // phones and tablets leave through the OS (and iOS has no quit at all): "Save and quit" is a desktop thing
            if (!Application.isMobilePlatform)
                rows.Add(Kit.Button("Save and quit", () => { Session.Save("auto_latest"); Application.Quit(); }, Kit.BtnKind.Danger));
            const string note = "Everything is saved on this device. No accounts, nothing online.";

            if (Layout.Compact)
            {
                var body = Kit.Row(16, Align.FlexStart);
                var left = Kit.Col(6);
                left.style.width = Mathf.Min(300, Layout.Safe.width * 0.4f);
                left.style.flexShrink = 0;
                var g = Session.G;
                if (g != null)
                {
                    var name = Kit.Row(8);
                    name.Add(Kit.Dot(Theme.Company(g.S.CompanyColor), 12));
                    var nl = Kit.Display(g.S.CompanyName, Theme.FsBig, Theme.Text, true);
                    nl.style.flexShrink = 1;
                    name.Add(nl);
                    left.Add(name);
                    left.Add(Kit.Text(g.DateLabel, Theme.FsSmall, Theme.TextDim));
                    left.Add(Kit.Display(Game.Money(g.S.Cash), Theme.FsBig, Theme.Text, true));
                }
                var n = Kit.Dim(note, Theme.FsSmall);
                n.style.marginTop = t.Gap;
                left.Add(n);
                body.Add(left);
                body.Add(rows);
                card = shell.OpenSheet("Solderline", body, 460, true);
                return;
            }
            var col = Kit.Col(12);
            col.Add(Kit.Dim(note));
            col.Add(Kit.Divider());
            col.Add(rows);
            card = shell.OpenSheet("Solderline", col, 460, true);
        }

        /// <summary>A text field in the game's face, lined up with the labels above it (Unity's default margins shift it).</summary>
        private static TextField Field(string value, int max)
        {
            var f = new TextField { value = value, maxLength = max };
            f.AddToClassList("df-field");
            f.style.marginLeft = f.style.marginRight = 0;
            Fonts.ApplyBody(f);
            return f;
        }

        private static bool IsAuto(string slot) { return slot.StartsWith("auto_", StringComparison.Ordinal); }

        /// <summary>What the player reads for a save: autosaves have file names, not titles.</summary>
        private static string SlotTitle(string slot)
        {
            if (slot == "auto_latest") return "Autosave · last time you left";
            if (slot == "auto_previous") return "Autosave · before you switched games";
            if (slot.StartsWith("auto_yearly", StringComparison.Ordinal)) return "Autosave · new year";
            return IsAuto(slot) ? "Autosave" : slot;
        }

        public static void OpenSave(Shell shell)
        {
            var col = Kit.Col(12);
            col.Add(Kit.Caps("Name"));
            var field = Field(Session.G.S.CompanyName + " " + Session.G.Year, 40);
            col.Add(field);
            var slots = Session.Slots();
            slots.RemoveAll(s => IsAuto(s.Slot));   // autosaves rotate: a save under such a name would be written over
            if (slots.Count > 0)
            {
                col.Add(Kit.Caps("Existing saves (tap one to use its name)"));
                foreach (var sl in slots)
                {
                    var slot = sl.Slot;
                    var row = new VisualElement();
                    row.AddToClassList("df-row");
                    row.style.minHeight = Theme.T.RowH;
                    var info = Kit.Col(2);
                    info.style.flexShrink = 1;
                    info.Add(Kit.Strong(sl.Slot, Theme.FsSmall));
                    info.Add(Kit.Dim(sl.Company + " · " + sl.Date, Theme.FsTiny));
                    row.Add(info);
                    Kit.Click(row, () => field.value = slot);
                    col.Add(row);
                }
            }
            VisualElement card = null;
            Action save = () =>
            {
                string slot = Sanitize(field.value);
                Action write = () =>
                {
                    bool ok = Session.Save(slot);
                    shell.CloseModal(card);
                    shell.Toast(ok ? "Saved as \"" + slot + "\"" : "Could not save", ok ? Theme.Lime : Theme.Red, IconKind.Save);
                };
                bool exists = false;
                foreach (var sl in slots) if (string.Equals(sl.Slot, slot, StringComparison.OrdinalIgnoreCase)) exists = true;
                if (exists) shell.Alert("Overwrite \"" + slot + "\"?", "The save with this name is replaced. This cannot be undone.", "Overwrite", write);
                else write();
            };
            card = shell.OpenSheet("Save game", col, 520, true,
                new SheetAction("Cancel", () => shell.CloseModal(card), Kit.BtnKind.Ghost),
                new SheetAction("Save", save, Kit.BtnKind.Primary));
        }

        private static string Sanitize(string s)
        {
            var chars = new List<char>();
            foreach (var c in s) chars.Add(char.IsLetterOrDigit(c) || " -_&.,'!()+".IndexOf(c) >= 0 ? c : '_');
            var r = new string(chars.ToArray()).Trim(' ', '.');
            if (IsAuto(r)) r = "my " + r;   // never one of the rotating autosaves
            return r.Length == 0 ? "save" : r;
        }

        public static void OpenLoad(Shell shell) { OpenLoad(shell, null); }

        /// <summary>Keeps the running game before another one replaces it, so a mistaken New game or Load costs nothing.</summary>
        private static void KeepCurrent()
        {
            if (Session.G != null && !Session.G.S.Bankrupt && Session.G.S.Week > 0) Session.Save("auto_previous");
        }

        private static void OpenLoad(Shell shell, Action loaded)
        {
            var col = Kit.Col(Layout.Compact ? 4 : 8);
            var slots = Session.Slots();
            VisualElement card = null;
            if (slots.Count == 0) col.Add(Kit.Dim("No saves yet."));
            foreach (var s in slots)
            {
                var slot = s.Slot;
                var row = new VisualElement();
                row.AddToClassList("df-row");
                row.style.minHeight = Layout.Wide ? 52 : 64;
                var info = Kit.Col(2);
                info.style.flexShrink = 1;
                var nm = Kit.Strong(SlotTitle(s.Slot));
                if (!Layout.Wide) nm.style.fontSize = Theme.T.FsFigure;
                info.Add(nm);
                var sub = Kit.Dim(s.Company + " · " + s.Date + " · " + Game.Money(s.Cash) + " · saved " + s.Written.ToString("g"));
                if (!Layout.Wide) sub.style.fontSize = 13;
                info.Add(sub);
                row.Add(info);
                row.Add(Kit.Spacer());
                var lb = Kit.Button("Load", () =>
                {
                    if (slot != "auto_previous") KeepCurrent();
                    if (Session.Load(slot))
                    {
                        shell.CloseModal(card);
                        loaded?.Invoke();
                        shell.Show(ScreenId.Home);
                        if (Session.G.S.Bankrupt) OpenBankrupt(shell);
                        else shell.Toast(Session.LoadedFallback ? Session.FallbackNote : "Loaded " + SlotTitle(slot), Theme.Lime, IconKind.Save);
                    }
                    else shell.Toast("That save could not be read", Theme.Red, IconKind.Warn);
                }, Kit.BtnKind.Normal, true);
                lb.style.marginLeft = 8;
                lb.style.flexShrink = 0;
                row.Add(lb);
                col.Add(row);
            }
            card = shell.OpenSheet("Load game", col, 720, true);
        }

        /// <summary>Settings (LAYOUT §4.9): tabs Display / Pause / Sound on Compact, sections elsewhere.</summary>
        public static void OpenSettings(Shell shell)
        {
            VisualElement card = null;
            Func<VisualElement> display = () =>
            {
                var c = Kit.Col(4);
                var sizeRow = new VisualElement();
                sizeRow.AddToClassList("df-row");
                sizeRow.style.minHeight = Theme.T.RowH;
                var sl = Kit.Col(2);
                sl.style.flexShrink = 1;
                sl.Add(Kit.Text("UI size"));
                sl.Add(Kit.Dim("Bigger text and buttons. + stops at the largest size that fits this screen.", Theme.FsTiny));
                sizeRow.Add(sl);
                sizeRow.Add(Kit.Spacer());
                var steps = Layout.UserScaleSteps;
                int idx = Array.IndexOf(steps, Layout.UserScale);
                if (idx < 0) idx = 2;
                var stepper = new Kit.Stepper(idx, 0, Layout.MaxUserScaleStep(), 1, v => steps[Mathf.RoundToInt(v)] + "%", v =>
                {
                    int gen = Layout.Generation;
                    Layout.SetUserScale(steps[Mathf.RoundToInt(v)]);
                    // a new size class: this sheet still has the old sizes, so open a fresh one
                    if (Layout.Generation != gen) { shell.CloseModal(card); OpenSettings(shell); }
                });
                stepper.Typeable = false;
                sizeRow.Add(stepper);
                c.Add(sizeRow);
                c.Add(Kit.ToggleRow("Reduce motion", Tween.ReduceMotion, v => { Tween.ReduceMotion = v; Prefs.Store(); }));
                if (Layout.Touch && Application.platform != RuntimePlatform.IPhonePlayer) c.Add(Kit.ToggleRow("Haptics", Kit.HapticsOn, v => Kit.HapticsOn = v));
                c.Add(Kit.ToggleRow("Pip's tips", DeviceForge.Client.Tutorial.Pip.Enabled, v => DeviceForge.Client.Tutorial.Pip.Enabled = v));
                return c;
            };
            Func<VisualElement> pause = () =>
            {
                var c = Kit.Col(4);
                c.Add(Kit.ToggleRow("Pause on offers", Session.PauseOnOffer, v => { Session.PauseOnOffer = v; Prefs.Store(); }));
                c.Add(Kit.ToggleRow("Pause on dilemmas", Session.PauseOnDilemma, v => { Session.PauseOnDilemma = v; Prefs.Store(); }));
                c.Add(Kit.ToggleRow("Pause when a prototype is ready", Session.PauseOnPrototype, v => { Session.PauseOnPrototype = v; Prefs.Store(); }));
                c.Add(Kit.ToggleRow("Pause on launches", Session.PauseOnLaunch, v => { Session.PauseOnLaunch = v; Prefs.Store(); }));
                c.Add(Kit.ToggleRow("Pause on low stock", Session.PauseOnLowStock, v => { Session.PauseOnLowStock = v; Prefs.Store(); }));
                c.Add(Kit.ToggleRow("Pause at year end", Session.PauseOnYearEnd, v => { Session.PauseOnYearEnd = v; Prefs.Store(); }));
                return c;
            };
            Func<VisualElement> sound = () =>
            {
                var c = Kit.Col(4);
                c.Add(SliderRow("Sound volume", Sfx.Volume, v => { Sfx.Volume = v; Prefs.Store(); }));
                c.Add(SliderRow("Music", Synth.MusicVolume, v => { Synth.SetMusicVolume(v); Prefs.Store(); }));
                if (Session.G != null) c.Add(ChimeRow(shell));
                return c;
            };

            var body = Kit.Col(Layout.Compact ? 8 : 14);
            if (Layout.Compact)
            {
                var host = new VisualElement();
                var builders = new[] { display, pause, sound };
                host.Add(builders[0]());
                body.Add(Kit.Tabs(new[] { "Display", "Pause", "Sound" }, 0, i => { host.Clear(); host.Add(builders[i]()); }));
                body.Add(host);
            }
            else
            {
                body.Add(Kit.Caps("Display"));
                body.Add(display());
                body.Add(Kit.Caps("Pause the clock"));
                body.Add(pause());
                body.Add(Kit.Caps("Sound"));
                body.Add(sound());
            }
            card = shell.OpenSheet("Settings", body, 560, true, new SheetAction("Done", () => shell.CloseModal(card), Kit.BtnKind.Primary));
        }

        /// <summary>The company's boot chime: its four notes, and the keys to change them.</summary>
        private static VisualElement ChimeRow(Shell shell)
        {
            var row = new VisualElement();
            row.AddToClassList("df-row");
            row.style.minHeight = Theme.T.RowH;
            var words = Kit.Col(2);
            words.style.flexShrink = 1;
            words.Add(Kit.Text("Boot chime"));
            var notes = Kit.Dim(ChimeKeys.Names(Synth.Chime), Theme.FsSmall);
            words.Add(notes);
            row.Add(words);
            row.Add(Kit.Spacer());
            var b = Kit.Button("Change", () => OpenChime(shell, () => notes.text = ChimeKeys.Names(Synth.Chime)), Kit.BtnKind.Normal, true);
            b.name = "chime-change";
            b.style.flexShrink = 0;
            row.Add(b);
            return row;
        }

        /// <summary>The boot chime sheet (Settings): opens on the current tune; any four of the eight keys. Leaving it keeps the tune as it was.</summary>
        public static void OpenChime(Shell shell, Action changed = null)
        {
            VisualElement card = null;
            var draft = new ChimeDraft();
            draft.Steps.AddRange(Synth.Chime);
            var keys = new ChimeKeys(draft, steps => { Session.SetChime(ChimeKeys.IsStandard(steps) ? null : steps); shell.CloseModal(card); changed?.Invoke(); shell.Toast("Boot chime saved", Theme.Lime, IconKind.Check); }, null);
            card = shell.OpenSheet("Boot chime", keys, 520, true);
        }

        private static VisualElement SliderRow(string label, float value, Action<float> set)
        {
            var row = new VisualElement();
            row.AddToClassList("df-row");
            row.style.minHeight = Theme.T.RowH;
            var l = Kit.Text(label);
            l.style.width = Layout.Compact ? 140 : 180;
            l.style.flexShrink = 0;
            row.Add(l);
            row.Add(Kit.Slider(0, 1, value, set));
            return row;
        }

        /// <summary>A toggle row (kept for callers): label left, a switch right, the whole row toggles.</summary>
        public static VisualElement Toggle(string label, bool value, Action<bool> set) { return Kit.ToggleRow(label, value, set); }

        // ---------------------------------------------------------------- new game

        public static void OpenNewGame(Shell shell, bool first) { OpenNewGame(shell, first, null); }

        private static void OpenNewGame(Shell shell, bool first, Action started)
        {
            var t = Theme.T;
            bool compact = Layout.Compact;
            var left = Kit.Col(compact ? 8 : 16);
            if (!compact) left.Add(Kit.Display("SOLDERLINE", 44, Theme.Amber, true));
            var blurb = Kit.Text("January 2000. A garage, a soldering iron, two engineers and $1.5M. Design the pocket devices of the age, part by part, and outlast rivals who answer every launch you make.", compact ? Theme.FsSmall : Theme.Fs);
            if (!compact) left.Add(blurb);
            if (!compact) left.Add(Kit.Divider());
            left.Add(Kit.Caps("Company name"));
            var name = Field("Pip & Co.", 20);
            left.Add(name);
            var seedField = Field(UnityEngine.Random.Range(1000, 99999).ToString(), 12);
            seedField.keyboardType = TouchScreenKeyboardType.NumberPad;
            var seedRow = Kit.Row(12);
            seedRow.Add(Kit.Caps("World seed"));
            seedField.style.width = 160;
            seedRow.Add(seedField);
            var dice = Kit.IconButton(IconKind.Dice, () => seedField.value = UnityEngine.Random.Range(1000, 99999).ToString(), () => "A new random world");
            seedRow.Add(dice);

            var right = Kit.Col(compact ? 8 : 12);
            right.Add(Kit.Caps("Company colour"));
            int color = 0;
            var swatches = new VisualElement();
            swatches.style.flexDirection = FlexDirection.Row;
            swatches.style.flexWrap = Wrap.Wrap;
            var sw = new List<VisualElement>();
            float hit = Mathf.Max(t.Swatch, Layout.Wide ? 34 : t.Swatch);
            float dot = Layout.Wide ? 34 : t.Swatch - 8;
            if (compact) swatches.style.width = 6 * (hit + 4);   // two even rows of six
            // phones: the company's sign, so the name and colour show what they are for
            var signDot = Kit.Dot(Theme.Company(0), 28);
            var signName = Kit.Display(name.value, Theme.FsTitle, Theme.Text, true);
            for (int i = 0; i < Theme.CompanyHex.Length; i++)
            {
                int idx = i;
                var cell = new VisualElement();
                cell.style.width = hit; cell.style.height = hit;
                cell.style.alignItems = Align.Center; cell.style.justifyContent = Justify.Center;
                cell.style.marginRight = Layout.Wide ? 8 : 4; cell.style.marginBottom = 4;
                var s = Kit.Dot(Theme.Company(i), dot);
                s.pickingMode = PickingMode.Ignore;
                Kit.Border(s, i == 0 ? Theme.Text : new Color(0, 0, 0, 0), 3);
                cell.Add(s);
                Kit.Click(cell, () => { color = idx; signDot.style.backgroundColor = Theme.Company(idx); foreach (var x in sw) Kit.Border(x, new Color(0, 0, 0, 0), 3); Kit.Border(s, Theme.Text, 3); });
                sw.Add(s);
                swatches.Add(cell);
            }
            right.Add(swatches);
            if (compact)
            {
                var sign = Kit.Card(12);
                sign.style.flexDirection = FlexDirection.Row;
                sign.style.alignItems = Align.Center;
                sign.style.width = 6 * (hit + 4) - 4;
                sign.Add(signDot);
                var words = Kit.Col(2);
                words.style.marginLeft = 12; words.style.flexShrink = 1; words.style.minWidth = 0;
                signName.style.whiteSpace = WhiteSpace.NoWrap;
                signName.style.overflow = Overflow.Hidden;
                signName.style.textOverflow = TextOverflow.Ellipsis;
                signName.AddToClassList("df-ellipsis");
                words.Add(signName);
                words.Add(Kit.Dim("The Garage · since January 2000", Theme.FsTiny));
                sign.Add(words);
                right.Add(sign);
                name.RegisterValueChangedCallback(e => signName.text = string.IsNullOrWhiteSpace(e.newValue) ? "Pip & Co." : e.newValue);
            }

            VisualElement card = null;
            Action open = () =>
            {
                ulong seed;
                if (!ulong.TryParse(seedField.value, out seed)) seed = (ulong)Math.Abs(seedField.value.GetHashCode());
                KeepCurrent();
                Session.NewGame(seed, string.IsNullOrWhiteSpace(name.value) ? "Pip & Co." : name.value.Trim(), color);
                shell.CloseModal(card);
                started?.Invoke();
                shell.Show(ScreenId.Home);
            };
            VisualElement body;
            if (compact)
            {
                // fields in the top half (the soft keyboard covers the bottom), colours beside them
                var row = Kit.Row(16, Align.FlexStart);
                left.style.flexGrow = 1; left.style.flexShrink = 1; left.style.flexBasis = 0; left.style.minWidth = 0;
                left.Add(seedRow);
                left.Add(blurb);
                right.style.flexShrink = 0;
                row.Add(left);
                row.Add(right);
                body = row;
            }
            else
            {
                left.Add(right);
                left.Add(seedRow);
                body = left;
            }
            var actions = first
                ? new[] { new SheetAction("Open the garage", open, Kit.BtnKind.Primary) }
                : new[] { new SheetAction("Cancel", () => shell.CloseModal(card), Kit.BtnKind.Ghost), new SheetAction("Open the garage", open, Kit.BtnKind.Primary) };
            card = shell.OpenSheet(compact ? "SOLDERLINE" : "", body, 760, !first, actions);
        }

        public static void OpenBankrupt(Shell shell)
        {
            var col = Kit.Col(14);
            if (!Layout.Compact) col.Add(Kit.Display("BANKRUPT", 44, Theme.Red, true));
            col.Add(Kit.Text("Cash stayed below the overdraft floor for eight weeks and the creditors took the lab."));
            var g = Session.G;
            if (g != null)
            {
                int launched = 0;
                foreach (var p in g.S.Products) if (p.LaunchWeek >= 0) launched++;
                var stats = Kit.Row(28, Align.FlexStart);
                stats.Add(Kit.Stat("Company", g.S.CompanyName));
                stats.Add(Kit.Stat("Lasted until", g.DateLabel));
                stats.Add(Kit.Stat("Devices launched", launched.ToString()));
                stats.Add(Kit.Stat("Cash", Game.Money(g.S.Cash), Theme.Red));
                col.Add(stats);
            }
            VisualElement card = null;
            // backing out of either sheet returns here
            card = shell.OpenSheet(Layout.Compact ? "Bankrupt" : "", col, 720, false,
                new SheetAction("Load a save", () => OpenLoad(shell, () => shell.CloseModal(card))),
                new SheetAction("New game", () => OpenNewGame(shell, false, () => shell.CloseModal(card)), Kit.BtnKind.Primary));
        }
    }
}
