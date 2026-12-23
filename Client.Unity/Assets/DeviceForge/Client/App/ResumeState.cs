using System;
using System.Collections.Generic;
using System.IO;
using DeviceForge.Client.Screens;
using DeviceForge.Core;
using UnityEngine;

namespace DeviceForge.Client.App
{
    /// <summary>The last thing the player did, for the one line shown on reopening. Stored as a number: append only.</summary>
    public enum LastAction { None, EditedDesign, StartedPrototype, OrderedBatch, SetPrice, CommittedLaunch, SetMarketing, StartedResearch, AnsweredDilemma, ImprovedPart, Hired }

    /// <summary>
    /// Where the player was when the app was last left: the screen, design, product and bench tab, plus the last action.
    /// Phones kill background apps, so this is written together with the suspend save, to resume.json beside the saves
    /// folder (a .json inside it would be listed as a save). It is only used when it matches the save it was written with.
    /// </summary>
    [Serializable]
    public sealed class ResumeState
    {
        public const int CurrentVersion = 2;

        public int Version = CurrentVersion;
        public ulong Seed;
        public int Week = -1;
        public int Screen;               // ScreenId
        public int DesignId = -1;
        public int ProductId = -1;
        public int BenchTab;
        public int LastAction;           // App.LastAction
        public int LastActionId = -1;    // design, product, line * 16 + generation, or person
        public int LastActionWeek = -1;
        public bool Quit;                // the player closed the game (not the system): the next start shows the title
        public long Written;             // UTC ticks

        /// <summary>Scripted runs write somewhere else (null: persistentDataPath).</summary>
        public static string OverrideDir;
        /// <summary>The folder of the files that live beside the saves (resume, shelf).</summary>
        public static string Folder { get { return OverrideDir ?? Application.persistentDataPath; } }
        private static string FilePath { get { return Path.Combine(Folder, "resume.json"); } }

        // ---------------------------------------------------------------- write and read

        /// <summary>Stores where the player is. Call it after the suspend save, so week and seed match that save.</summary>
        public static void Write(Shell shell, bool quit = false)
        {
            var g = Session.G;
            if (g == null || shell == null || Session.InPractice) return;
            if (TitleScreen.IsOpen) return;   // nothing was played: the place stored before still holds
            try
            {
                Watch();
                var bench = shell.ScreenOf(ScreenId.Bench) as BenchScreen;
                var r = new ResumeState
                {
                    Seed = g.S.Seed, Week = g.S.Week, Screen = (int)shell.Current,
                    DesignId = Session.SelectedDesignId, ProductId = Session.SelectedProductId,
                    BenchTab = bench != null ? bench.ResumeTab : 0,
                    LastAction = (int)_action, LastActionId = _actionId, LastActionWeek = _actionWeek,
                    Quit = quit, Written = DateTime.UtcNow.Ticks,
                };
                string path = FilePath;
                File.WriteAllText(path + ".tmp", JsonUtility.ToJson(r));
                Session.Promote(path + ".tmp", path);
            }
            catch (Exception e) { Debug.LogWarning("Resume state not saved: " + e.Message); }
        }

        /// <summary>The stored state if it belongs to the running game (same version, seed and week), else null.</summary>
        public static ResumeState Read()
        {
            var g = Session.G;
            if (g == null) return null;
            try
            {
                if (!File.Exists(FilePath)) return null;
                var r = JsonUtility.FromJson<ResumeState>(File.ReadAllText(FilePath));
                if (r == null || r.Version < 1 || r.Version > CurrentVersion || r.Seed != g.S.Seed || r.Week != g.S.Week) return null;
                return r;
            }
            catch (Exception e) { Debug.LogWarning("Resume state not read: " + e.Message); return null; }
        }

        /// <summary>
        /// True when the system closed the app in the middle of play a short while ago (a phone does that in the background):
        /// the game then opens where it was, without the title.
        /// </summary>
        public static bool Interrupted()
        {
            var r = Read();
            if (r == null || r.Quit) return false;
            long age = DateTime.UtcNow.Ticks - r.Written;
            return age >= 0 && age < TimeSpan.TicksPerHour * 6;
        }

        /// <summary>
        /// Opens the screen, design, product and bench tab the player left. False (and nothing changed) when there is no
        /// matching state, or the design or product it names is gone. The game stays paused.
        /// </summary>
        public static bool Apply(Shell shell)
        {
            var g = Session.G;
            var r = Read();
            if (r == null || g.S.Bankrupt || !Enum.IsDefined(typeof(ScreenId), r.Screen)) return false;
            if (r.DesignId >= 0 && g.DesignById(r.DesignId) == null) return false;
            if (r.ProductId >= 0 && g.ProductById(r.ProductId) == null) return false;
            Session.SelectedDesignId = r.DesignId;
            Session.SelectedProductId = r.ProductId;
            Rebase(g);
            _action = Enum.IsDefined(typeof(LastAction), r.LastAction) ? (LastAction)r.LastAction : App.LastAction.None;
            _actionId = r.LastActionId;
            _actionWeek = r.LastActionWeek;
            shell.Show((ScreenId)r.Screen);
            var bench = shell.CurrentScreen as BenchScreen;
            if (bench != null)
            {
                bench.ResumeTab = r.BenchTab;
                // the first layout pass may rebuild the bench for its real size, on its first tab
                shell.Root.schedule.Execute(() => { if (shell.CurrentScreen == bench && shell.ResumeLineOpen) bench.ResumeTab = r.BenchTab; }).StartingIn(250);
            }
            shell.ShowResumeLine(r.Line(g));
            return true;
        }

        /// <summary>One line about the last action, or null. Only facts: never how long the player was away or what they meant to do.</summary>
        public string Line(Game g)
        {
            bool fresh = LastActionWeek == g.S.Week;
            string pre = fresh ? "You had just " : "Last thing you did: ";
            var a = (LastAction)LastAction;
            var d = a == App.LastAction.EditedDesign ? g.DesignById(LastActionId) : null;
            var p = a != App.LastAction.EditedDesign && LastActionId >= 0 ? g.ProductById(LastActionId) : null;
            switch (a)
            {
                case App.LastAction.EditedDesign:
                    if (d != null) return fresh ? "You were working on " + d.Name + "." : pre + "changed " + d.Name + " on the bench.";
                    break;
                case App.LastAction.StartedPrototype: if (p != null) return pre + "started the " + p.Name + " prototype."; break;
                case App.LastAction.OrderedBatch: if (p != null) return pre + "ordered a batch of " + p.Name + "."; break;
                case App.LastAction.SetPrice: if (p != null) return pre + "set the price of " + p.Name + "."; break;
                case App.LastAction.CommittedLaunch: if (p != null) return pre + "committed the launch of " + p.Name + "."; break;
                case App.LastAction.SetMarketing: if (p != null) return pre + "set the marketing of " + p.Name + "."; break;
                case App.LastAction.StartedResearch:
                {
                    // a resume file from before 0.3 has track * 16 + tier here: then the names could be wrong, so it says less
                    int line = LastActionId / 16;
                    var gen = Version >= 2 && LastActionId >= 0 && line < Lines.Count ? Lines.Gen((LineId)line, LastActionId % 16) : null;
                    return gen != null ? pre + "started to invent " + gen.Name + "." : pre + "started to invent something.";
                }
                case App.LastAction.ImprovedPart: return pre + "made your parts better.";
                case App.LastAction.Hired:
                {
                    var who = LastActionId >= 0 ? g.PersonById(LastActionId) : null;
                    if (who != null) return pre + "hired " + Game.FirstName(who) + ".";
                    break;
                }
                case App.LastAction.AnsweredDilemma: return pre + "answered a question.";
            }
            if (Screen == (int)ScreenId.Bench)
            {
                var open = g.DesignById(DesignId);
                if (open != null) return "You had " + open.Name + " open on the bench.";
            }
            return null;
        }

        // ---------------------------------------------------------------- the last action
        // Every verb ends in Session.Changed(), so the last action is read from what changed in the game since the call
        // before it. The screens need no hooks, and an action that was refused never counts.

        private static LastAction _action;
        private static int _actionId = -1, _actionWeek = -1;
        private static Game _seen;
        private static int _seenWeek;
        private static readonly Dictionary<int, long> Designs = new Dictionary<int, long>();
        private static readonly Dictionary<int, ProductMark> Marks = new Dictionary<int, ProductMark>();
        private static readonly HashSet<int> Projects = new HashSet<int>(), Team = new HashSet<int>();
        private static double _spent;
        private static int _dilemmas;

        private struct ProductMark { public double Price, Marketing; public int Batches; public bool Committed; }

        [AppInit]
        private static void Init(Shell shell) { Session.OnChanged += Watch; }

        /// <summary>Compares the game with the last look and notes the newest player action.</summary>
        public static void Watch()
        {
            var g = Session.G;
            if (g == null) return;
            if (g != _seen)
            {
                _action = App.LastAction.None; _actionId = -1; _actionWeek = -1;
                Rebase(g);
                return;
            }
            // bench edits do not announce themselves, and the simulation never touches a design: they count at any time
            foreach (var d in g.S.Designs)
            {
                long was;
                if (d.Owner < 0 && (!Designs.TryGetValue(d.Id, out was) || was != Hash(d))) Note(App.LastAction.EditedDesign, d.Id);
            }
            if (g.S.Week == _seenWeek)   // after a week has run, stock and prices also move without the player
            {
                foreach (var p in g.S.Products)
                {
                    if (p.Owner >= 0) continue;
                    ProductMark m;
                    if (!Marks.TryGetValue(p.Id, out m)) { Note(App.LastAction.StartedPrototype, p.Id); continue; }
                    if (p.LaunchCommitted && !m.Committed) Note(App.LastAction.CommittedLaunch, p.Id);
                    else if (p.Batches.Count > m.Batches) Note(App.LastAction.OrderedBatch, p.Id);
                    else if (p.Price != m.Price) Note(App.LastAction.SetPrice, p.Id);
                    else if (p.Marketing != m.Marketing) Note(App.LastAction.SetMarketing, p.Id);
                }
                bool started = false;
                foreach (var p in g.S.Tech.Projects) if (!Projects.Contains(p.Id)) { started = true; Note(App.LastAction.StartedResearch, (int)p.Line * 16 + p.Gen); }
                if (!started && g.S.People.RpSpent > _spent + 0.5) Note(App.LastAction.ImprovedPart, -1);
                foreach (var p in g.Team()) if (!Team.Contains(p.Id)) Note(App.LastAction.Hired, p.Id);
                if (g.S.Dilemmas.Count < _dilemmas) Note(App.LastAction.AnsweredDilemma, -1);
            }
            Rebase(g);
        }

        private static void Note(LastAction a, int id) { _action = a; _actionId = id; _actionWeek = Session.G.S.Week; }

        private static void Rebase(Game g)
        {
            _seen = g;
            _seenWeek = g.S.Week;
            _dilemmas = g.S.Dilemmas.Count;
            Designs.Clear();
            foreach (var d in g.S.Designs) if (d.Owner < 0) Designs[d.Id] = Hash(d);
            Marks.Clear();
            foreach (var p in g.S.Products)
                if (p.Owner < 0) Marks[p.Id] = new ProductMark { Price = p.Price, Marketing = p.Marketing, Batches = p.Batches.Count, Committed = p.LaunchCommitted };
            Projects.Clear();
            foreach (var p in g.S.Tech.Projects) Projects.Add(p.Id);
            Team.Clear();
            foreach (var p in g.Team()) Team.Add(p.Id);
            _spent = g.S.People.RpSpent;
        }

        private static long Hash(Design d)
        {
            unchecked
            {
                long h = 17;
                h = h * 31 + (d.Name ?? "").GetHashCode();
                h = h * 31 + d.W.GetHashCode(); h = h * 31 + d.H.GetHashCode(); h = h * 31 + d.T.GetHashCode();
                h = h * 31 + d.Input; h = h * 31 + d.BatteryX; h = h * 31 + d.BatteryY;
                h = h * 31 + d.Diagonal.GetHashCode(); h = h * 31 + d.Clock.GetHashCode(); h = h * 31 + d.PlannedPrice.GetHashCode();
                h = h * 31 + d.SocTier; h = h * 31 + d.RadioTier; h = h * 31 + d.DisplayTier; h = h * 31 + d.CellsTier;
                h = h * 31 + d.ShellColor; h = h * 31 + d.MemoryTier; h = h * 31 + d.StorageTier; h = h * 31 + d.CameraTier; h = h * 31 + d.SoftwareTier; h = h * 31 + d.BodyTier;
                h = h * 31 + (d.Flash ? 1 : 0); h = h * 31 + (d.Seal ? 1 : 0);
                foreach (var p in d.Parts) { h = h * 31 + p.Kind; h = h * 31 + p.X; h = h * 31 + p.Y; h = h * 31 + p.W; h = h * 31 + p.H; }
                return h;
            }
        }
    }
}
