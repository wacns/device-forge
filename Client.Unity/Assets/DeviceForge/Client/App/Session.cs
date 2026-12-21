using System;
using System.Collections.Generic;
using System.IO;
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
            G = Game.NewGame(seed, name, color);
            Speed = 0;
            _acc = 0;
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
            if (G == null) return false;
            try
            {
                Directory.CreateDirectory(Dir);
                string path = Path.Combine(Dir, slot + ".json");
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(G.S));
                if (File.Exists(path)) { File.Copy(path, path + ".bak", true); File.Delete(path); }
                File.Move(tmp, path);
                return true;
            }
            catch (Exception e) { Debug.LogWarning("Save failed: " + e.Message); return false; }
        }

        private static float _suspendSavedAt = -999f;
        private static int _suspendSavedWeek = -1;

        /// <summary>
        /// Save when the app is suspended (Android/iOS background, Windows focus loss). Android sends both focus-lost and
        /// pause for one switch, so a second call within a few seconds for the same week is skipped.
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
        public static void Resumed() { _acc = 0; }

        private static void Autosave(string kind)
        {
            int n = kind == "yearly" ? 10 : 4;
            int idx = kind == "yearly" ? (G.Year % n) : (G.S.Week / 4) % n;
            Save("auto_" + kind + "_" + idx);
        }

        public static bool Load(string slot)
        {
            try
            {
                string path = Path.Combine(Dir, slot + ".json");
                if (!File.Exists(path)) return false;
                var s = JsonUtility.FromJson<GameState>(File.ReadAllText(path));
                if (s == null || s.SaveVersion < 1) return false;
                G = Game.FromState(s);
                Speed = 0;
                Changed();
                return true;
            }
            catch (Exception e) { Debug.LogWarning("Load failed: " + e.Message); return false; }
        }

        public sealed class SlotInfo
        {
            public string Slot, Company, Date;
            public double Cash;
            public DateTime Written;
        }

        public static List<SlotInfo> Slots()
        {
            var list = new List<SlotInfo>();
            if (!Directory.Exists(Dir)) return list;
            foreach (var f in Directory.GetFiles(Dir, "*.json"))
            {
                try
                {
                    var s = JsonUtility.FromJson<GameState>(File.ReadAllText(f));
                    list.Add(new SlotInfo { Slot = Path.GetFileNameWithoutExtension(f), Company = s.CompanyName, Date = Game.DateString(s.Week), Cash = s.Cash, Written = File.GetLastWriteTime(f) });
                }
                catch { }
            }
            list.Sort((a, b) => b.Written.CompareTo(a.Written));
            return list;
        }
    }
}
