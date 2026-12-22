using System;
using System.Collections.Generic;
using System.IO;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;

namespace DeviceForge.Client.App
{
    /// <summary>
    /// The running game on the client side: the Game, the clock (§3.1 speeds), auto-pause, and local
    /// saves (JSON, atomic temp-and-rename, rotating autosaves). Everything is local to this PC.
    /// </summary>
    public static class Session
    {
        public static Game G;
        public static int Speed;                  // 0 pause, 1, 2, 3, 4 = skip to next event
        public static int LastSpeed = 2;
        public static readonly float[] SecondsPerWeek = { 0, 12f, 6f, 2.5f, 0.12f };
        private static float _acc;
        public static event Action<List<GameEvent>> OnWeek;
        public static event Action OnChanged;     // any verb that changes state: screens refresh
        public static string SaveDir { get { return Path.Combine(Application.persistentDataPath, "saves"); } }
        public static string OverrideSaveDir;     // smoke runs write into their own folder

        // cross-screen selection (Bench edits SelectedDesign; Products/Reviews show SelectedProduct)
        public static int SelectedDesignId = -1;
        public static int SelectedProductId = -1;
        public static int MarketBand = 1;

        // auto-pause toggles (Settings)
        public static bool PauseOnOffer = true, PauseOnDilemma = true, PauseOnPrototype = true, PauseOnLaunch = true, PauseOnLowStock = true, PauseOnYearEnd = true;

        public static void NewGame(ulong seed, string name, int color)
        {
            InPractice = false;
            _parked = null;
            Begin(Game.NewGame(seed, name, color));
        }

        /// <summary>A company with options: with the lesson, its own run id for the shelf, ...</summary>
        public static void NewGame(NewGameOptions o)
        {
            InPractice = false;
            _parked = null;
            Begin(Game.NewGame(o));
        }

        public static string NewRunId() { return Guid.NewGuid().ToString("N").Substring(0, 12); }

        // ---------------------------------------------------------------- practice (Settings, "Play the lesson again")

        private static Game _parked;

        /// <summary>True while a practice company runs: nothing is saved, and the player's own company waits untouched.</summary>
        public static bool InPractice { get; private set; }

        /// <summary>Saves and parks the player's company and starts a practice one. If the app is closed, the next start opens the own company.</summary>
        public static void StartPractice(NewGameOptions o)
        {
            if (!InPractice)
            {
                Save("auto_latest");
                _parked = G;
            }
            InPractice = true;
            Begin(Game.NewGame(o));
        }

        /// <summary>Back to the player's company, paused, as it was.</summary>
        public static void EndPractice()
        {
            if (!InPractice) return;
            InPractice = false;
            var g = _parked;
            _parked = null;
            if (g != null) Begin(g);
            else if (!LoadLatest()) Changed();   // practice from the title without a company: the running one goes on as a real one
        }

        private static void Begin(Game g)
        {
            G = g;
            Speed = 0;
            _acc = 0;
            _suspendSavedAt = -999f;
            SelectedDesignId = SelectedProductId = -1;
            Synth.SetChime(G.S.Chime);
            Changed();
        }

        public static void SetSpeed(int s)
        {
            if (s > 0) LastSpeed = s;
            Speed = s;
            Changed();
        }

        public static void TogglePause() { SetSpeed(Speed == 0 ? LastSpeed : 0); }

        public static void Changed() { OnChanged?.Invoke(); }

        /// <summary>True while the clock must wait: a sheet or a dialog covers the game (a phone sheet hides the date and pause).</summary>
        public static Func<bool> Hold;

        /// <summary>Called every frame by GameApp with unscaled delta time.</summary>
        public static void Update(float dt)
        {
            if (G == null || Speed == 0 || G.S.Bankrupt || (Hold != null && Hold())) return;
            _acc += Mathf.Min(dt, 0.25f);   // a long frame (resume from background, a hitch) never fast-forwards weeks
            float spw = SecondsPerWeek[Mathf.Clamp(Speed, 0, 4)];
            int guard = 0;
            while (_acc >= spw && Speed > 0 && guard++ < 8 && !(Hold != null && Hold()))
            {
                _acc -= spw;
                Step();
            }
        }

        public static void Step()
        {
            G.Tick();
            var evs = new List<GameEvent>(G.Events);
            if (G.WeekOfYear == 1) Autosave("yearly");
            else if (G.S.Week % 4 == 0) Autosave("weekly");
            bool pause = false;
            foreach (var e in evs)
            {
                switch (e.Kind)
                {
                    case EventKind.OfferNew: pause |= PauseOnOffer; break;
                    case EventKind.DilemmaNew: pause |= PauseOnDilemma; break;
                    case EventKind.PrototypeReady: pause |= PauseOnPrototype; break;
                    case EventKind.Launched: pause |= PauseOnLaunch; break;
                    case EventKind.LowStock: pause |= PauseOnLowStock; break;
                    case EventKind.YearEnd: pause |= PauseOnYearEnd; break;
                    case EventKind.ExpoInvite: case EventKind.Insolvency: case EventKind.Bankrupt: case EventKind.ResearchDone: case EventKind.OverdraftWarning: case EventKind.FacilityUnlocked: pause = true; break;
                    // the clone card: with another card already open it waits its turn, and that card holds the clock anyway
                    case EventKind.RivalClone: pause |= Hold == null || !Hold(); break;
                }
            }
            if (Speed == 4 && evs.Count > 0) pause = true;
            if (pause) { if (Speed > 0) LastSpeed = Speed == 4 ? LastSpeed : Speed; Speed = 0; }
            OnWeek?.Invoke(evs);
            Changed();
        }

        // ---------------------------------------------------------------- saves

        public static string Dir { get { return OverrideSaveDir ?? SaveDir; } }

        public static bool Save(string slot)
        {
            if (G == null || InPractice) return false;
            try
            {
                Directory.CreateDirectory(Dir);
                string path = Path.Combine(Dir, slot + ".json");
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(G.S));
                Promote(tmp, path);
                return true;
            }
            catch (Exception e) { Debug.LogWarning("Save failed: " + e.Message); return false; }
        }

        /// <summary>
        /// Puts a finished temp file in place and keeps the old file as .bak. File.Replace does it in one step; where the
        /// system refuses it, the files are moved one by one (a kill in between leaves .tmp and .bak, which Load can read).
        /// </summary>
        internal static void Promote(string tmp, string path)
        {
            if (File.Exists(path))
            {
                try { File.Replace(tmp, path, path + ".bak"); return; }
                catch (Exception) { if (!File.Exists(tmp)) throw; }
                if (File.Exists(path)) { File.Copy(path, path + ".bak", true); File.Delete(path); }
            }
            File.Move(tmp, path);
        }

        private static float _suspendSavedAt = -999f;
        private static int _suspendSavedWeek = -1;

        /// <summary>
        /// Save when the app is suspended (Android/iOS background, Windows focus loss). Android sends both focus-lost and
        /// pause for one switch, so a second call within a few seconds is skipped, but only until the player is back
        /// (<see cref="Resumed"/>): after that there may be a new edit to save.
        /// </summary>
        public static bool SaveOnSuspend(string slot)
        {
            if (G == null) return false;
            float now = Time.realtimeSinceStartup;
            if (G.S.Week == _suspendSavedWeek && now - _suspendSavedAt < 3f) return true;
            _acc = 0;
            bool ok = Save(slot);
            if (ok) { _suspendSavedAt = now; _suspendSavedWeek = G.S.Week; }
            return ok;
        }

        /// <summary>Back from the background: drop the time that piled up meanwhile so the clock does not race to catch up.</summary>
        public static void Resumed() { _acc = 0; _suspendSavedAt = -999f; }

        private static void Autosave(string kind)
        {
            int n = kind == "yearly" ? 10 : 4;
            int idx = kind == "yearly" ? (G.Year % n) : (G.S.Week / 4) % n;
            Save("auto_" + kind + "_" + idx);
            if (OverrideSaveDir == null || ResumeState.OverrideDir != null) ShelfStore.Put(G);
        }

        /// <summary>True when the last successful Load could not use the save itself and read an older or unfinished copy of it.</summary>
        public static bool LoadedFallback { get; private set; }
        public const string FallbackNote = "Restored your last good save.";

        // slot.json, then a finished .tmp (the app was killed before the swap), then the save before it
        private static readonly string[] Copies = { ".json", ".json.tmp", ".json.bak" };

        /// <summary>The newest readable copy of a save, or null. A file that is missing, cut short or not a save is passed over.</summary>
        private static GameState Read(string slot, out string file)
        {
            foreach (var ext in Copies)
            {
                file = Path.Combine(Dir, slot + ext);
                try
                {
                    if (!File.Exists(file)) continue;
                    string json = File.ReadAllText(file);
                    // SaveVersion has a default, so a file without the field would otherwise pass for a save
                    if (json.IndexOf("\"SaveVersion\"", StringComparison.Ordinal) < 0) continue;
                    var s = JsonUtility.FromJson<GameState>(json);
                    if (s != null && s.SaveVersion >= 1) return s;
                }
                catch (Exception e) { Debug.LogWarning("Could not read " + Path.GetFileName(file) + ": " + e.Message); }
            }
            file = null;
            return null;
        }

        public static bool Load(string slot)
        {
            try
            {
                string file;
                var s = Read(slot, out file);
                if (s == null) return false;
                G = Game.FromState(s);
                InPractice = false;
                _parked = null;
                LoadedFallback = !file.EndsWith(".json", StringComparison.Ordinal);
                Speed = 0;
                _acc = 0;
                _suspendSavedAt = -999f;
                Synth.SetChime(G.S.Chime);
                Changed();
                return true;
            }
            catch (Exception e) { Debug.LogWarning("Load failed: " + e.Message); return false; }
        }

        /// <summary>Start-up: the save made when the app was last left, or (when no copy of it can be read) the newest autosave that can.</summary>
        public static bool LoadLatest()
        {
            if (Load("auto_latest")) return true;
            foreach (var s in Slots())
                if (s.Slot != "auto_latest" && s.Slot.StartsWith("auto_", StringComparison.Ordinal) && Load(s.Slot)) { LoadedFallback = true; return true; }
            return false;
        }

        /// <summary>The company's boot chime: four notes 0..7, or null / empty for the standard tune. Saved with the game.</summary>
        public static void SetChime(int[] notes)
        {
            if (G == null) return;
            G.S.Chime = notes != null && notes.Length == 4 ? (int[])notes.Clone() : new int[0];
            Synth.SetChime(G.S.Chime);
        }

        public sealed class SlotInfo
        {
            public string Slot, Company, Date;
            public double Cash;
            public int Color, Week;
            /// <summary>The company's best phone (or its first design), for the picture in the list.</summary>
            public Design Phone;
            public DateTime Written;
        }

        public static List<SlotInfo> Slots()
        {
            var list = new List<SlotInfo>();
            if (!Directory.Exists(Dir)) return list;
            var slots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in Directory.GetFiles(Dir))
                foreach (var ext in Copies)   // a save whose main file is gone still has a copy to load
                    if (f.EndsWith(ext, StringComparison.OrdinalIgnoreCase)) { string n = Path.GetFileName(f); slots.Add(n.Substring(0, n.Length - ext.Length)); break; }
            foreach (var slot in slots)
            {
                try
                {
                    string file;
                    var s = Read(slot, out file);
                    if (s != null) list.Add(new SlotInfo { Slot = slot, Company = s.CompanyName, Date = Game.DateString(s.Week), Cash = s.Cash, Color = s.CompanyColor, Week = s.Week, Phone = Flows.BestPhone(s), Written = File.GetLastWriteTime(file) });
                }
                catch (Exception) { }
            }
            list.Sort((a, b) => b.Written.CompareTo(a.Written));
            return list;
        }
    }
}
