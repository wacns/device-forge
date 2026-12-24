using System;
using System.Collections.Generic;
using DeviceForge.Client.Screens;
using DeviceForge.Client.Tutorial;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.App
{
    /// <summary>The menu, saves, settings, a new company, its name, and the end of a company (docs/VISUAL.md §3.9).</summary>
    public static partial class Flows
    {
        // ---------------------------------------------------------------- menu

        /// <summary>The menu: the company on the left (tap: its name and colour), picture tiles on the right.</summary>
        public static void OpenMenu(Shell shell)
        {
            using (Theme.Use(World.Sheet))
            {
                VisualElement card = null;
                Action<Action<Shell>> go = f => { shell.CloseModal(card); f(shell); };
                var tiles = new List<KeyValuePair<string, KeyValuePair<string, Action>>>();
                Action<string, string, Action> tile = (key, label, act) => tiles.Add(new KeyValuePair<string, KeyValuePair<string, Action>>(key, new KeyValuePair<string, Action>(label, act)));

                tile("icons/nav_home", "Resume", () => shell.CloseModal(card));
                if (Session.InPractice) tile("icons/act_undo", "End lesson", () => { shell.CloseModal(card); Session.EndPractice(); Enter(shell); });
                else
                {
                    if (Session.G != null) tile("icons/calendar", "Story", () => go(StoryScreen.Open));
                    if (Session.G != null) tile("icons/act_save", "Save", () => go(OpenSave));
                    tile("research/batch_small", "Load", () => go(OpenLoad));
                    tile("icons/state_new", "New company", () => go(s => OpenNewGame(s, false)));
                }
                tile("icons/act_settings", "Settings", () => go(OpenSettings));
                tile("icons/trophy_device", "Best phones", () => go(TitleScreen.OpenShelf));

                bool wide = !Layout.Compact;
                float tall = Mathf.Clamp((Layout.Safe.height - Theme.T.SheetHeader - 36) / 2 - 46, 56, 100);   // phones: two rows fill the sheet
                var grid = new VisualElement();
                grid.style.flexDirection = FlexDirection.Row;
                grid.style.flexWrap = Wrap.Wrap;
                grid.style.flexGrow = 1; grid.style.flexShrink = 1; grid.style.flexBasis = 0;
                foreach (var kv in tiles)
                {
                    var c = new Kit.PicCard(kv.Key, kv.Value.Key, null, kv.Value.Value, false, Layout.Compact ? tall : 84);
                    c.name = "menu-" + kv.Value.Key.ToLowerInvariant().Replace(' ', '-');
                    bool four = tiles.Count > 6;   // two rows on a phone
                    c.style.width = Length.Percent(four ? 23.6f : 31.5f);
                    c.style.marginRight = Length.Percent(four ? 1.3f : 1.8f);
                    c.style.marginBottom = 8;
                    grid.Add(c);
                }

                var body = new VisualElement();
                body.style.flexDirection = FlexDirection.Row;
                body.style.alignItems = Align.FlexStart;
                var g = Session.G;
                if (g != null)
                {
                    var left = Kit.Card(12);
                    left.name = "menu-company";
                    left.AddToClassList("df-card--hover");
                    left.style.width = Layout.Compact ? Mathf.Min(220, Layout.Safe.width * 0.3f) : 240;
                    left.style.flexShrink = 0;
                    left.style.marginRight = Theme.T.Gap;
                    left.style.alignItems = Align.Center;
                    var best = BestPhone(g.S);
                    left.Add(best != null ? ProductThumb.Make(best, Layout.Compact ? tall * 1.5f : 170, Layout.Compact ? tall * 1.5f : 170) : Kit.Pic("parts/phone_unfinished", Layout.Compact ? tall * 1.5f : 140));
                    var name = Kit.Row(0);
                    name.style.marginTop = 6;
                    name.Add(Kit.Dot(Theme.Company(g.S.CompanyColor), 14));
                    var nl = Kit.Display(g.S.CompanyName, Theme.Fs, Theme.Text, true);
                    nl.style.marginLeft = 6; nl.style.flexShrink = 1;
                    name.Add(nl);
                    left.Add(name);
                    var row = Kit.Row(0);
                    row.style.marginTop = 6;
                    row.style.flexWrap = Wrap.Wrap;
                    row.style.justifyContent = Justify.Center;
                    var month = Kit.Chip("icons/calendar", TitleScreen.Month(g.S.Week));
                    month.style.marginRight = 4; month.style.marginBottom = 4;
                    row.Add(month);
                    row.Add(Kit.Chip("icons/cash", Game.Money(g.S.Cash)));
                    left.Add(row);
                    left.Add(StoryScreen.Strip(g, 28));
                    Kit.Click(left, () => go(OpenRename));
                    Kit.Tip(left, () => "Change the name and colour");
                    body.Add(left);
                }
                body.Add(grid);
                // phones and tablets leave through the OS (iOS has no quit at all): this is a desktop thing
                if (Application.isMobilePlatform) card = shell.OpenSheet("Menu", body, wide ? 860 : 460, true);
                else card = shell.OpenSheet("Menu", body, wide ? 860 : 460, true, new SheetAction(Session.InPractice ? "Quit" : "Save and quit", SaveAndQuit));
            }
        }

        /// <summary>Desktop: saves (never the practice company) and closes the game.</summary>
        public static void SaveAndQuit()
        {
            Session.Save("auto_latest");
            Application.Quit();
        }

        /// <summary>The player's best-rated launched phone of a save, else the first design; null when there is none.</summary>
        internal static Design BestPhone(GameState s)
        {
            Product best = null;
            foreach (var p in s.Products)
                if (p.Owner < 0 && p.LaunchWeek >= 0 && p.Design != null && (best == null || (p.Review != null && (best.Review == null || p.Review.R > best.Review.R)))) best = p;
            if (best != null) return best.Design;
            foreach (var d in s.Designs) if (d.Owner < 0) return d;
            return null;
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

        // ---------------------------------------------------------------- save and load

        private static bool IsAuto(string slot) { return slot.StartsWith("auto_", StringComparison.Ordinal); }

        /// <summary>What the player reads for a save: autosaves have file names, not titles.</summary>
        private static string SlotTitle(string slot)
        {
            if (slot == "auto_latest") return "Last time";
            if (slot == "auto_previous") return "Company before";
            int chapter = Session.ChapterOfSlot(slot);
            if (chapter > 0) return "Chapter " + chapter + ": " + Defs.Chapters[chapter - 1].Name;
            if (slot.StartsWith("auto_yearly", StringComparison.Ordinal)) return "New year";
            return IsAuto(slot) ? "Autosave" : slot;
        }

        /// <summary>One save: its phone, name, company colour, month and cash.</summary>
        private static VisualElement SlotRow(Session.SlotInfo s, string title)
        {
            var row = Kit.Card(8);
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.marginBottom = 6;
            row.style.paddingTop = row.style.paddingBottom = 2;
            row.name = "slot-" + s.Slot;
            if (s.Chapter > 0)
            {
                var scene = Kit.Pic(Defs.Chapters[s.Chapter - 1].Picture, 84, 52, PictureFit.Cover);
                Kit.Radius(scene, 8);
                scene.style.overflow = Overflow.Hidden;
                scene.style.marginTop = scene.style.marginBottom = 4;
                row.Add(scene);
            }
            else row.Add(s.Phone != null ? ProductThumb.Make(s.Phone, 60, 60) : Kit.Pic("parts/phone_unfinished", 48));
            var info = new VisualElement();
            info.pickingMode = PickingMode.Ignore;
            info.style.marginLeft = 10;
            info.style.flexShrink = 1; info.style.flexGrow = 1; info.style.minWidth = 0;
            var top = Kit.Row(0);
            top.Add(Kit.Dot(Theme.Company(s.Color), 12));
            var n = Kit.Strong(title);
            n.style.marginLeft = 6; n.style.flexShrink = 1;
            top.Add(n);
            info.Add(top);
            info.Add(Kit.Dim(s.Company, Theme.FsTiny));
            row.Add(info);
            var month = Kit.Chip("icons/calendar", TitleScreen.Month(s.Week));
            row.Add(month);
            var cash = Kit.Chip("icons/cash", Game.Money(s.Cash));
            cash.style.marginLeft = 6;
            row.Add(cash);
            return row;
        }

        public static void OpenSave(Shell shell)
        {
            using (Theme.Use(World.Sheet))
            {
                var col = Kit.Col(12);
                var now = BestPhone(Session.G.S);
                var look = new VisualElement { pickingMode = PickingMode.Ignore };
                look.style.flexDirection = FlexDirection.Row;
                look.style.alignItems = Align.Center; look.style.justifyContent = Justify.Center;
                look.Add(now != null ? ProductThumb.Make(now, 110, 110) : Kit.Pic("parts/phone_unfinished", 110));
                look.Add(new Icon(IconKind.Arrow, 28, Theme.Amber));
                look.Add(Kit.Pic("icons/act_save", 88));
                col.Add(look);
                var field = Field(Session.G.S.CompanyName + " " + Session.G.Year, 40);
                field.name = "save-name";
                col.Add(field);
                var slots = Session.Slots();
                slots.RemoveAll(s => IsAuto(s.Slot) || s.Chapter > 0);   // autosaves rotate: a save under such a name would be written over
                var list = new VisualElement();
                foreach (var sl in slots)
                {
                    var slot = sl.Slot;
                    var row = SlotRow(sl, slot);
                    row.AddToClassList("df-card--hover");
                    Kit.Click(row, () => field.value = slot);
                    Kit.Tip(row, () => "Use this name: the save is replaced");
                    list.Add(row);
                }
                col.Add(list);
                VisualElement card = null;
                Action save = () =>
                {
                    string slot = Sanitize(field.value);
                    Action write = () =>
                    {
                        bool ok = Session.Save(slot);
                        shell.CloseModal(card);
                        shell.Toast(ok ? "Saved: " + slot : "Could not save", ok ? Theme.Lime : Theme.Red, "icons/act_save");
                    };
                    bool exists = false;
                    foreach (var sl in slots) if (string.Equals(sl.Slot, slot, StringComparison.OrdinalIgnoreCase)) exists = true;
                    if (exists) shell.Alert("Replace \"" + slot + "\"?", "The old save is gone for good.", "Replace", write);
                    else write();
                };
                card = shell.OpenSheet("Save", col, 620, true, new SheetAction("Save", save, Kit.BtnKind.Primary));
            }
        }

        private static string Sanitize(string s)
        {
            var chars = new List<char>();
            foreach (var c in s) chars.Add(char.IsLetterOrDigit(c) || " -_&.,'!()+".IndexOf(c) >= 0 ? c : '_');
            var r = new string(chars.ToArray()).Trim(' ', '.');
            if (IsAuto(r) || r.StartsWith(Session.ChapterPrefix, StringComparison.OrdinalIgnoreCase)) r = "my " + r;   // never one of the game's own saves
            return r.Length == 0 ? "save" : r;
        }

        public static void OpenLoad(Shell shell) { OpenLoad(shell, null); }

        /// <summary>Keeps the running game before another one replaces it, so a mistaken New company or Load costs nothing.</summary>
        private static void KeepCurrent()
        {
            if (Session.G == null || Session.G.S.Bankrupt || Session.G.S.Week <= 0) return;
            Session.Save("auto_previous");
            ShelfStore.Put(Session.G);
        }

        private static void OpenLoad(Shell shell, Action loaded)
        {
            using (Theme.Use(World.Sheet))
            {
                var slots = Session.Slots();
                VisualElement card = null;
                if (slots.Count == 0)
                {
                    shell.OpenSheet("Load", Kit.Empty("scenes/empty_saves", "No saves yet"), 720, true);
                    return;
                }
                var col = new VisualElement();
                Action<bool> list = chapters =>
                {
                    bool head = false;
                    foreach (var s in slots)
                    {
                        if (s.Chapter > 0 != chapters) continue;
                        if (chapters && !head)
                        {
                            head = true;
                            var h = Kit.Display("Play a chapter again", Theme.Fs, Theme.TextDim, true);
                            h.style.marginTop = 6; h.style.marginBottom = 6;
                            col.Add(h);
                        }
                        var slot = s.Slot;
                        var row = SlotRow(s, SlotTitle(slot));
                        Kit.Tip(row, () => "Saved " + s.Written.ToString("g"));
                        var lb = Kit.Button("Load", () => LoadSlot(shell, slot, () => { shell.CloseModal(card); loaded?.Invoke(); }), Kit.BtnKind.Normal);
                        lb.name = "load-" + slot;
                        lb.style.marginLeft = 8;
                        lb.style.flexShrink = 0;
                        row.Add(lb);
                        col.Add(row);
                    }
                };
                list(false);
                list(true);
                card = shell.OpenSheet("Load", col, 760, true);
            }
        }

        /// <summary>Keeps the running company, then opens a save. before: runs once it was read, before the game is on screen.</summary>
        internal static void LoadSlot(Shell shell, string slot, Action before = null)
        {
            if (slot != "auto_previous") KeepCurrent();
            if (!Session.Load(slot)) { shell.Toast("That save cannot be read", Theme.Red, "icons/state_bad"); return; }
            bool copy = Session.LoadedFallback;
            before?.Invoke();
            Enter(shell);
            if (!Session.G.S.Bankrupt) shell.Toast(copy ? Session.FallbackNote : "Welcome back!", Theme.Lime, "people/pip_wave");
        }

        // ---------------------------------------------------------------- settings

        private static VisualElement SettingRow(string pic, string label, VisualElement control)
        {
            var row = new VisualElement();
            row.AddToClassList("df-row");
            row.style.minHeight = Theme.T.RowH;
            var p = Kit.Pic(pic, 32);
            p.style.marginRight = 12;
            row.Add(p);
            var l = Kit.Text(label);
            l.style.flexShrink = 1;
            row.Add(l);
            row.Add(Kit.Spacer());
            row.Add(control);
            return row;
        }

        private static VisualElement SliderRow(string pic, string label, float value, Action<float> set)
        {
            var s = Kit.Slider(0, 1, value, set);
            s.style.flexGrow = 0;
            s.style.width = Layout.Compact ? Mathf.Min(420, Layout.Safe.width * 0.5f) : 280;
            return SettingRow(pic, label, s);
        }

        /// <summary>Settings: tabs on Compact, one page elsewhere; every row has its picture.</summary>
        public static void OpenSettings(Shell shell) { OpenSettings(shell, 0); }

        private static void OpenSettings(Shell shell, int tab)
        {
            using (Theme.Use(World.Sheet))
            {
                VisualElement card = null;
                Func<VisualElement> display = () =>
                {
                    var c = new VisualElement();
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
                    c.Add(SettingRow("parts/size_screen", "Text and button size", stepper));
                    c.Add(Kit.ToggleRow("Reduce motion", Tween.ReduceMotion, v => { Tween.ReduceMotion = v; Prefs.Store(); }, "icons/wait"));
                    if (Layout.Touch && Application.platform != RuntimePlatform.IPhonePlayer) c.Add(Kit.ToggleRow("Vibration", Kit.HapticsOn, v => Kit.HapticsOn = v, "parts/vibration"));
                    var tips = Kit.ToggleRow("Pip's tips", Pip.Enabled, v => Pip.Enabled = v, "people/pip_point");
                    c.Add(tips);
                    if (StartPractice != null && !Session.InPractice)
                        c.Add(SettingRow("people/pip_wave", "Play the lesson again", Named("lesson-again", Kit.Button("Play", () => { shell.CloseAll(); StartPractice(shell); }))));
                    if (ResetIntros != null)
                    {
                        Button again = null;
                        // on a phone a message waits until the sheet is closed, so the button itself answers
                        again = Kit.Button("Show", () =>
                        {
                            ResetIntros();
                            tips.Q<Kit.Switch>().Value = Pip.Enabled;   // the cards need the tips: they are on again
                            again.text = "Done"; again.SetEnabled(false);
                        });
                        c.Add(SettingRow("people/pip_think", "Show Pip's cards again", Named("cards-again", again)));
                    }
                    c.Add(Diagnostics.VersionLine(shell));
                    return c;
                };
                Func<VisualElement> pause = () =>
                {
                    var c = new VisualElement();
                    c.Add(Kit.ToggleRow("Someone wants a deal", Session.PauseOnOffer, v => { Session.PauseOnOffer = v; Prefs.Store(); }, "icons/nav_deals"));
                    c.Add(Kit.ToggleRow("A question comes up", Session.PauseOnDilemma, v => { Session.PauseOnDilemma = v; Prefs.Store(); }, "icons/act_ask"));
                    c.Add(Kit.ToggleRow("A phone is ready", Session.PauseOnPrototype, v => { Session.PauseOnPrototype = v; Prefs.Store(); }, "people/pip_cheer"));
                    c.Add(Kit.ToggleRow("A phone goes on sale", Session.PauseOnLaunch, v => { Session.PauseOnLaunch = v; Prefs.Store(); }, "icons/nav_products"));
                    c.Add(Kit.ToggleRow("Boxes run low", Session.PauseOnLowStock, v => { Session.PauseOnLowStock = v; Prefs.Store(); }, "icons/stat_stock"));
                    c.Add(Kit.ToggleRow("The year ends", Session.PauseOnYearEnd, v => { Session.PauseOnYearEnd = v; Prefs.Store(); }, "icons/calendar"));
                    return c;
                };
                Func<VisualElement> sound = () =>
                {
                    var c = new VisualElement();
                    c.Add(SliderRow("icons/act_sound", "Sounds", Sfx.Volume, v => { Sfx.Volume = v; Prefs.Store(); }));
                    c.Add(SliderRow("parts/audio", "Music", Synth.MusicVolume, v => { Synth.SetMusicVolume(v); Prefs.Store(); }));
                    if (Application.platform == RuntimePlatform.IPhonePlayer) c.Add(SettingRow("parts/vibration", "The iPhone's silent switch also mutes the game", new VisualElement()));
                    if (Session.G != null) c.Add(ChimeRow(shell));
                    return c;
                };

                var body = Kit.Col(Layout.Compact ? 8 : 14);
                if (Layout.Compact)
                {
                    var host = new VisualElement();
                    var builders = new[] { display, pause, sound };
                    tab = Mathf.Clamp(tab, 0, 2);
                    host.Add(builders[tab]());
                    var tabs = Kit.PicTabs(new[] { new PicTab("icons/act_settings", "Game"), new PicTab("icons/stat_time", "Pause"), new PicTab("icons/act_sound", "Sound") }, tab,
                        i => { using (Theme.Use(World.Sheet)) { host.Clear(); host.Add(builders[i]()); } });
                    body.Add(tabs);
                    body.Add(host);
                }
                else
                {
                    body.Add(display());
                    body.Add(Kit.Display("Pause when", Theme.Fs, Theme.TextDim, true));
                    body.Add(pause());
                    body.Add(Kit.Display("Sound", Theme.Fs, Theme.TextDim, true));
                    body.Add(sound());
                }
                card = shell.OpenSheet("Settings", body, 620, true);
            }
        }

        private static T Named<T>(string name, T e) where T : VisualElement { e.name = name; return e; }

        /// <summary>The company's boot chime: its four notes, and the keys to change them.</summary>
        private static VisualElement ChimeRow(Shell shell)
        {
            var b = Kit.Button(ChimeKeys.Names(Synth.Chime), null);
            b.clicked += () => OpenChime(shell, () => b.text = ChimeKeys.Names(Synth.Chime));
            b.name = "chime-change";
            b.style.flexShrink = 0;
            return SettingRow("icons/axis_features", "Boot chime", b);
        }

        /// <summary>The boot chime sheet (Settings): opens on the current tune; any four of the eight keys. Leaving it keeps the tune as it was.</summary>
        public static void OpenChime(Shell shell, Action changed = null)
        {
            using (Theme.Use(World.Sheet))
            {
                VisualElement card = null;
                var draft = new ChimeDraft();
                draft.Steps.AddRange(Synth.Chime);
                var keys = new ChimeKeys(draft, steps => { Session.SetChime(ChimeKeys.IsStandard(steps) ? null : steps); shell.CloseModal(card); changed?.Invoke(); shell.Toast("Boot chime saved", Theme.Lime, "icons/act_sound"); }, null);
                card = shell.OpenSheet("Boot chime", keys, 520, true);
            }
        }

        /// <summary>A toggle row (kept for callers): label left, a switch right, the whole row toggles.</summary>
        public static VisualElement Toggle(string label, bool value, Action<bool> set) { return Kit.ToggleRow(label, value, set); }

        // ---------------------------------------------------------------- a new company, and its name

        public static void OpenNewGame(Shell shell, bool first) { OpenNewGame(shell, first, null); }

        private static void OpenNewGame(Shell shell, bool first, Action started)
        {
            // until the lesson was finished or skipped once, a new company opens on the unfinished phone, without a form:
            // the lesson asks for the name and colour itself, once the phone works
            if (!StartsOpen)
            {
                KeepCurrent();
                Session.NewGame(new NewGameOptions { Seed = (ulong)UnityEngine.Random.Range(1000, 99999), Tutorial = true, RunId = Session.NewRunId() });
                started?.Invoke();
                Enter(shell);
                return;
            }
            using (Theme.Use(World.Sheet))
            {
                VisualElement card = null;
                CompanyForm form = null;
                TextField seedField = null;
                string name = CompanyForm.RandomName();
                int color = UnityEngine.Random.Range(0, Theme.CompanyHex.Length), year = 2000;
                string seedText = UnityEngine.Random.Range(1000, 99999).ToString();
                bool lesson = !LessonStore.Device("finished"), seedOpen = false;
                var go = new SheetAction("Open garage", null, Kit.BtnKind.Primary);
                var body = new VisualElement();

                Action fill = null;
                fill = () =>
                {
                    if (form != null) { name = form.CompanyName; color = form.Color; seedText = seedField.value; }   // a resize keeps what was typed
                    body.Clear();
                    form = new CompanyForm(name, color);
                    var lessonRow = Kit.ToggleRow("With lesson", lesson, v => lesson = v, "people/pip_wave");
                    lessonRow.name = "with-lesson";
                    lessonRow.style.display = year == 2000 ? DisplayStyle.Flex : DisplayStyle.None;
                    body.Add(StartDoors(year, y =>
                    {
                        year = y;
                        lessonRow.style.display = y == 2000 ? DisplayStyle.Flex : DisplayStyle.None;   // the lesson belongs to the garage
                        if (go.Button != null) go.Button.text = y == 2000 ? "Open garage" : "Open in " + y;
                    }));
                    form.style.marginTop = 10;
                    body.Add(form);
                    form.Side.Add(lessonRow);

                    // the world's number: only for players who want the same rivals and callers again
                    seedField = Field(seedText, 12);
                    seedField.name = "seed-field";
                    seedField.keyboardType = TouchScreenKeyboardType.NumberPad;
                    seedField.style.width = 130;
                    var seedRow = SettingRow("icons/news", "World number", seedField);
                    seedRow.style.display = seedOpen ? DisplayStyle.Flex : DisplayStyle.None;
                    Button more = null;
                    more = Kit.Button("More", () => { seedOpen = true; seedRow.style.display = DisplayStyle.Flex; more.style.display = DisplayStyle.None; }, Kit.BtnKind.Ghost, true);
                    more.name = "new-more";
                    more.style.alignSelf = Align.FlexStart;
                    more.style.display = seedOpen ? DisplayStyle.None : DisplayStyle.Flex;
                    form.Side.Add(more);
                    form.Side.Add(seedRow);
                };
                fill();

                go.OnClick = () =>
                {
                    ulong seed;
                    if (!ulong.TryParse(seedField.value, out seed)) seed = (ulong)Math.Abs((long)seedField.value.GetHashCode());
                    KeepCurrent();
                    Session.NewGame(new NewGameOptions { Seed = seed, CompanyName = form.CompanyName, Color = form.Color, Tutorial = lesson && year == 2000, StartYear = year, RunId = Session.NewRunId() });
                    shell.CloseModal(card);
                    started?.Invoke();
                    Enter(shell);
                };
                card = shell.OpenSheet("New company", body, 860, !first, go);
                if (go.Button != null) go.Button.name = "new-open";
                shell.OnResize(card, fill);
            }
        }

        /// <summary>The three doors into the story (docs/DEPTH.md 5.5): a picture, a year, and what waits behind it.</summary>
        private static VisualElement StartDoors(int selected, Action<int> pick)
        {
            var col = new VisualElement();
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            var with = new VisualElement();
            with.style.flexDirection = FlexDirection.Row;
            with.style.flexWrap = Wrap.Wrap;
            with.style.marginTop = 6;
            var years = new List<int> { 2000 };
            foreach (var s in Game.Starts) years.Add(s.Year);
            var cards = new List<VisualElement>();
            Action<int> show = year =>
            {
                for (int i = 0; i < cards.Count; i++) cards[i].EnableInClassList("df-card--selected", years[i] == year);
                with.Clear();
                var d = Game.StartOf(year);
                // what the company has on its first day; the garage's own numbers come from Core as well
                Action<string, string> chip = (key, text) => { var c = Kit.Chip(key, text); c.style.marginRight = 6; c.style.marginBottom = 4; with.Add(c); };
                if (d == null) { chip("research/facility_1", "A garage, a team of 3"); chip("parts/phone_unfinished", "One phone, not finished"); return; }
                chip(ArtKeys.Facility(d.Facility), Defs.Facilities[d.Facility - 1].Name);
                chip("icons/cash", Game.Money(d.Cash));
                chip("icons/nav_company", "Team of " + (d.Cast.Length + 1));
                chip("icons/rp", d.Rp.ToString("0"));
                chip("icons/nav_products", "A phone on sale");
            };
            for (int i = 0; i < years.Count; i++)
            {
                int year = years[i];
                var chapter = Defs.Chapters[Game.ChapterOf(year) - 1];
                var c = Kit.Card(6);
                c.name = "start-" + year;
                c.AddToClassList("df-card--hover");
                c.style.flexGrow = 1; c.style.flexBasis = 0; c.style.minWidth = 0;
                c.style.flexDirection = FlexDirection.Row;
                c.style.alignItems = Align.Center;
                if (i > 0) c.style.marginLeft = 8;
                var pic = Kit.Pic(chapter.Picture, Layout.Compact ? 76 : 120, Layout.Compact ? 52 : 72, PictureFit.Cover);
                pic.style.overflow = Overflow.Hidden;
                pic.style.flexShrink = 0;
                Kit.Radius(pic, 8);
                c.Add(pic);
                var words = new VisualElement { pickingMode = PickingMode.Ignore };
                words.style.marginLeft = 8; words.style.flexShrink = 1; words.style.minWidth = 0;
                words.Add(Kit.Display(year.ToString(), Theme.FsBig, Theme.Text, true));
                words.Add(Kit.Dim(chapter.Name, Theme.FsTiny));
                c.Add(words);
                Kit.Click(c, () => { show(year); pick(year); });
                cards.Add(c);
                row.Add(c);
            }
            show(selected);
            col.Add(row);
            col.Add(with);
            return col;
        }

        /// <summary>The name and colour of the running company (menu; the lesson asks for them after the first power-on).</summary>
        public static void OpenRename(Shell shell)
        {
            var g = Session.G;
            if (g == null) return;
            using (Theme.Use(World.Sheet))
            {
                VisualElement card = null;
                var form = new CompanyForm(g.S.CompanyName, g.S.CompanyColor);
                card = shell.OpenSheet("Your company", form, 820, true, new SheetAction("Done", () =>
                {
                    g.RenameCompany(form.CompanyName);   // the form is read before the sheet goes
                    g.SetCompanyColor(form.Color);
                    shell.CloseModal(card);
                    Session.Changed();
                }, Kit.BtnKind.Primary));
            }
        }

        // ---------------------------------------------------------------- the end of a company

        public static void OpenBankrupt(Shell shell)
        {
            using (Theme.Use(World.Stage))
            {
                bool compact = Layout.Compact;
                var body = new VisualElement();
                body.style.flexDirection = compact ? FlexDirection.Row : FlexDirection.Column;
                var scene = Kit.SceneHeader("scenes/ev_bankrupt", "The garage is closed", compact ? 230 : 260);
                if (compact) { scene.style.flexGrow = 1.2f; scene.style.flexBasis = 0; scene.style.marginRight = Theme.T.Gap; }
                body.Add(scene);
                var side = new VisualElement();
                side.style.flexGrow = 1;
                if (compact) side.style.flexBasis = 0; else side.style.marginTop = Theme.T.Gap;
                var g = Session.G;
                if (g != null)
                {
                    side.Add(TitleScreen.CompanyLine(g));
                    var l = g.S.Life;
                    var costs = new List<KeyValuePair<string, double>>
                    {
                        new KeyValuePair<string, double>("research/batch_medium", l.Cogs), new KeyValuePair<string, double>("icons/nav_company", l.Payroll),
                        new KeyValuePair<string, double>("icons/nav_research", l.Research), new KeyValuePair<string, double>("icons/stat_reach", l.Marketing),
                        new KeyValuePair<string, double>("icons/nav_bench", l.Tooling), new KeyValuePair<string, double>("research/loan_small", l.Interest),
                        new KeyValuePair<string, double>("research/facility_1", l.Facilities + l.Other),
                    };
                    costs.Sort((a, b) => b.Value.CompareTo(a.Value));
                    var well = Kit.Well(10);
                    well.style.marginTop = 10;
                    var head = Kit.Display("Where the money went", Theme.FsSmall, Theme.TextDim);
                    well.Add(head);
                    for (int i = 0; i < 3; i++)
                    {
                        var bar = new Kit.PicProgress(costs[i].Key, Theme.Red, Game.Money(costs[i].Value), 14, 32);
                        bar.style.marginTop = 6;
                        bar.Set((float)(costs[i].Value / Math.Max(1, costs[0].Value)));
                        well.Add(bar);
                    }
                    side.Add(well);
                    ShelfStore.Put(g);
                }
                body.Add(side);
                VisualElement card = null;
                // backing out of either sheet returns here
                card = shell.OpenSheet(compact ? "Out of money" : "", body, 720, false,
                    new SheetAction("Load", () => OpenLoad(shell, () => shell.CloseModal(card))),
                    new SheetAction("Try again", () => OpenNewGame(shell, false, () => shell.CloseModal(card)), Kit.BtnKind.Primary));
            }
        }
    }
}
