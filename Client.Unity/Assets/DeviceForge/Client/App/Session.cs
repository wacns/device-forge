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
        private static float _acc;   // how much of the running week has gone by, 0 to 1: the same at every speed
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
            _companySavedAt = -999f;
            Save("auto_latest");   // a crash from here on comes back to this company, not to the one before
            Changed();
        }

        /// <summary>0 pause, 1 to 3 the speeds, 4 skip to the next event. Skip is one journey, not a speed: Play goes on at the speed before it.</summary>
        public static void SetSpeed(int s)
        {
            if (s > 0 && s < 4) LastSpeed = s;
            Speed = s;
            Changed();
        }

        public static void TogglePause() { SetSpeed(Speed == 0 ? LastSpeed : 0); }

        public static void Changed() { OnChanged?.Invoke(); }

        /// <summary>True while the clock must wait: a sheet or a dialog covers the game (a phone sheet hides the date and pause).</summary>
        public static Func<bool> Hold;

        /// <summary>Off only in a test that shows what happens without it.</summary>
        public static bool WaitsForFinger = true;
        private static float _rested, _heldBack;   // seconds: since a finger came down, and for this one week

        /// <summary>Called every frame by GameApp with unscaled delta time.</summary>
        public static void Update(float dt)
        {
            if (!Finger.IsDown) _rested = 0;
            if (G == null || Speed == 0 || G.S.Bankrupt || (Hold != null && Hold())) return;
            // a long frame (resume from background, a hitch) never fast-forwards weeks. Counted in weeks, not seconds: a faster
            // speed goes on from the same day, it does not spend the seconds of the slow one on several weeks at once.
            _acc += Mathf.Min(dt, 0.25f) / SecondsPerWeek[Mathf.Clamp(Speed, 0, 4)];
            // A new week builds the screens anew, and the button under a pressing finger would be gone before it is let go: the
            // week waits for the finger, but not for long, so a thumb that rests on the glass does not stop the game. A press of
            // another finger beside that thumb is waited for as well.
            if (_acc >= 1 && WaitsForFinger && Finger.IsDown && (_rested < 1.5f || _heldBack < 4 && Finger.DownWithin(1.5f)))
            {
                _rested += dt; _heldBack += dt; _acc = 1;
                return;
            }
            int guard = 0;
            while (_acc >= 1 && Speed > 0 && guard++ < 8 && !(Hold != null && Hold()))
            {
                _acc -= 1;
                _heldBack = 0;
                Step();
            }
            // An event or a card stopped the weeks: a long frame of a skip holds two of them, and the second one must not pass
            // the moment the player presses play.
            if (Speed == 0 || _acc >= 1) _acc = 0;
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
                    // people: only what waits for an answer
                    case EventKind.TalentDue: case EventKind.DoorKnock: pause |= PauseOnDilemma; break;
                    case EventKind.PersonTired: pause |= PauseOnDilemma && G.RestQuestion != null; break;
                    case EventKind.PhoneDropped: case EventKind.ChapterOpens: case EventKind.EraEnd: pause = true; break;
                    case EventKind.ExpoInvite: case EventKind.Insolvency: case EventKind.Bankrupt: case EventKind.ResearchDone: case EventKind.OverdraftWarning: case EventKind.FacilityUnlocked: pause = true; break;
                    // the clone card: with another card already open it waits its turn, and that card holds the clock anyway
                    case EventKind.RivalClone: pause |= Hold == null || !Hold(); break;
                }
            }
            foreach (var e in evs)
                if (e.Kind == EventKind.ChapterOpens && e.Id > 1) SaveChapter(e.Id);
                else if (Speed == 4 && !Small(e.Kind)) pause = true;
            if (pause) Speed = 0;   // LastSpeed keeps the speed to go on with
            OnWeek?.Invoke(evs);
            Changed();
        }

        /// <summary>News that a skip does not stop for: nothing to answer, and a toast says it.</summary>
        private static bool Small(EventKind k)
        {
            return k == EventKind.PersonLevelUp || k == EventKind.TierUnlocked || k == EventKind.CandidatesRefreshed || k == EventKind.Info;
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
                SaveCard.Write(path, G);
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

        private static float _companySavedAt = -999f;

        private static void Autosave(string kind)
        {
            // while skipping, a month passes in half a second: one weekly save every few seconds is enough
            float now = Time.realtimeSinceStartup;
            if (kind == "weekly" && Speed == 4 && now - _companySavedAt < 5f) return;
            _companySavedAt = now;
            int n = kind == "yearly" ? 10 : 4;
            int idx = kind == "yearly" ? (G.Year % n) : (G.S.Week / 4) % n;
            Save("auto_" + kind + "_" + idx);
            if (OverrideSaveDir == null || ResumeState.OverrideDir != null) ShelfStore.Put(G);
        }

        // ---------------------------------------------------------------- chapter saves

        public const string ChapterPrefix = "chapter_";
        private const int ChapterSaves = 10;

        /// <summary>Which company a save belongs to, as part of a file name.</summary>
        private static string RunKey(GameState s)
        {
            string run = string.IsNullOrEmpty(s.RunId) ? "s" + s.Seed.ToString("x") : s.RunId;
            return run.Length > 8 ? run.Substring(0, 8) : run;
        }

        /// <summary>
        /// Keeps the company as it stands on the first day of a chapter, so that any part of the long story can be played
        /// again: "chapter_3_ab12cd34". One a chapter and company; the oldest go when there are more than ten.
        /// </summary>
        private static void SaveChapter(int chapter)
        {
            if (!Save(ChapterPrefix + chapter + "_" + RunKey(G.S))) return;
            try
            {
                var files = new List<FileInfo>(new DirectoryInfo(Dir).GetFiles(ChapterPrefix + "*.json"));
                files.Sort((a, b) => b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));
                for (int i = ChapterSaves; i < files.Count; i++) DeleteFiles(Path.GetFileNameWithoutExtension(files[i].Name));
            }
            catch (Exception e) { Debug.LogWarning("Old chapter saves not cleared: " + e.Message); }
        }

        /// <summary>The chapter of a chapter save, or 0.</summary>
        public static int ChapterOfSlot(string slot)
        {
            int n;
            if (slot == null || !slot.StartsWith(ChapterPrefix, StringComparison.Ordinal)) return 0;
            int end = slot.IndexOf('_', ChapterPrefix.Length);
            return end > 0 && int.TryParse(slot.Substring(ChapterPrefix.Length, end - ChapterPrefix.Length), out n) && n >= 1 && n <= Defs.Chapters.Length ? n : 0;
        }

        /// <summary>The chapter saves of the running company: chapter to slot.</summary>
        public static Dictionary<int, string> ChapterSlots()
        {
            var d = new Dictionary<int, string>();
            if (G == null) return d;
            for (int c = 1; c <= Defs.Chapters.Length; c++)
            {
                string slot = ChapterPrefix + c + "_" + RunKey(G.S);
                if (File.Exists(Path.Combine(Dir, slot + ".json"))) d[c] = slot;
            }
            return d;
        }

        private static void DeleteFiles(string slot)
        {
            foreach (var ext in new[] { ".json", ".json.tmp", ".json.bak", SaveCard.Ext })
            {
                string f = Path.Combine(Dir, slot + ext);
                if (File.Exists(f)) File.Delete(f);
            }
        }

        /// <summary>True when the last successful Load could not use the save itself and read an older or unfinished copy of it.</summary>
        public static bool LoadedFallback { get; private set; }
        public const string FallbackNote = "Restored your last good save.";

        /// <summary>
        /// What the list of saves shows of one save, in a small file beside it (slot.card). It only counts while it belongs to
        /// the save as it is now (same length); without it the list reads the save itself.
        /// </summary>
        [Serializable]
        private sealed class SaveCard
        {
            public const string Ext = ".card";
            public long Length;
            public string Company = "";
            public double Cash;
            public int Color, Week;
            public bool HasPhone;
            public Design Phone;

            private static string For(string save) { return save.Substring(0, save.Length - ".json".Length) + Ext; }

            public static void Write(string save, Game g)
            {
                try
                {
                    var phone = Flows.BestPhone(g.S);
                    var c = new SaveCard { Length = new FileInfo(save).Length, Company = g.S.CompanyName, Cash = g.S.Cash, Color = g.S.CompanyColor, Week = g.S.Week, HasPhone = phone != null, Phone = phone };
                    File.WriteAllText(For(save), JsonUtility.ToJson(c));
                }
                catch (Exception e) { Debug.LogWarning("Save card not written: " + e.Message); }
            }

            public static SaveCard Read(string save)
            {
                try
                {
                    string f = For(save);
                    if (!File.Exists(f) || !File.Exists(save)) return null;
                    var c = JsonUtility.FromJson<SaveCard>(File.ReadAllText(f));
                    if (c == null || c.Length != new FileInfo(save).Length) return null;
                    if (c.HasPhone && c.Phone != null) c.Phone.Repair();
                    return c;
                }
                catch (Exception) { return null; }
            }
        }

        // slot.json, then a finished .tmp (the app was killed before the swap), then the save before it
        private static readonly string[] Copies = { ".json", ".json.tmp", ".json.bak" };

        /// <summary>The newest readable copy of a save, or null. A file that is missing, cut short or not a save is passed over.</summary>
        private static GameState Read(string slot, out string file)
        {
            foreach (var ext in Copies)
            {
                file = Path.Combine(Dir, slot + ext);
                var s = ReadFile(file);
                if (s != null) return s;
            }
            file = null;
            return null;
        }

        private static GameState ReadFile(string file)
        {
            try
            {
                if (!File.Exists(file)) return null;
                string json = File.ReadAllText(file);
                // SaveVersion has a default, so a file without the field would otherwise pass for a save
                if (json.IndexOf("\"SaveVersion\"", StringComparison.Ordinal) < 0) return null;
                var s = JsonUtility.FromJson<GameState>(json);
                return s != null && s.SaveVersion >= 1 ? s : null;
            }
            catch (Exception e) { Debug.LogWarning("Could not read " + Path.GetFileName(file) + ": " + e.Message); return null; }
        }

        private static void Take(GameState s, bool fallback)
        {
            G = Game.FromState(s);
            InPractice = false;
            _parked = null;
            LoadedFallback = fallback;
            Speed = 0;
            _acc = 0;
            _suspendSavedAt = -999f;
            _companySavedAt = -999f;
            SelectedDesignId = SelectedProductId = -1;
            Synth.SetChime(G.S.Chime);
        }

        public static bool Load(string slot)
        {
            try
            {
                string file;
                var s = Read(slot, out file);
                if (s == null) return false;
                Take(s, !file.EndsWith(".json", StringComparison.Ordinal));
                // from here on this is the company to come back to, also when the app dies before the next save
                if (slot != "auto_latest") Save("auto_latest");
                Changed();
                return true;
            }
            catch (Exception e) { Debug.LogWarning("Load failed: " + e.Message); return false; }
        }

        /// <summary>
        /// Start-up: the newest save the game made by itself that can be read, whichever that is. The one from leaving the app
        /// is older than an autosave when the app died in the foreground. LoadedFallback: a newer file could not be used.
        /// </summary>
        public static bool LoadLatest()
        {
            try
            {
                if (!Directory.Exists(Dir)) return false;
                var files = new List<FileInfo>();
                foreach (var f in new DirectoryInfo(Dir).GetFiles("auto_*"))
                {
                    if (f.Name.StartsWith("auto_previous", StringComparison.Ordinal)) continue;   // the company before this one
                    foreach (var ext in Copies) if (f.Name.EndsWith(ext, StringComparison.OrdinalIgnoreCase)) { files.Add(f); break; }
                }
                files.Sort((a, b) =>
                {
                    int t = b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc);
                    return t != 0 ? t : a.Name.Length.CompareTo(b.Name.Length);   // the same moment: the finished file before its copies
                });
                bool skipped = false;
                foreach (var f in files)
                {
                    var s = ReadFile(f.FullName);
                    if (s == null) { skipped = true; continue; }
                    try { Take(s, skipped || !f.Name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)); }
                    catch (Exception e) { Debug.LogWarning("Load failed: " + e.Message); skipped = true; continue; }
                    Changed();
                    return true;
                }
            }
            catch (Exception e) { Debug.LogWarning("No save could be opened: " + e.Message); }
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
            /// <summary>1 to 5 for the save made at the start of that chapter, else 0.</summary>
            public int Chapter;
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
                    string main = Path.Combine(Dir, slot + ".json");
                    var card = SaveCard.Read(main);   // a long company is megabytes: the list reads its small card instead
                    if (card != null)
                    {
                        list.Add(new SlotInfo { Slot = slot, Chapter = ChapterOfSlot(slot), Company = card.Company, Date = Game.DateString(card.Week), Cash = card.Cash, Color = card.Color, Week = card.Week, Phone = card.HasPhone ? card.Phone : null, Written = File.GetLastWriteTime(main) });
                        continue;
                    }
                    var s = Read(slot, out file);
                    if (s != null) list.Add(new SlotInfo { Slot = slot, Chapter = ChapterOfSlot(slot), Company = s.CompanyName, Date = Game.DateString(s.Week), Cash = s.Cash, Color = s.CompanyColor, Week = s.Week, Phone = Flows.BestPhone(s), Written = File.GetLastWriteTime(file) });
                }
                catch (Exception) { }
            }
            list.Sort((a, b) => b.Written.CompareTo(a.Written));
            return list;
        }
    }
}
