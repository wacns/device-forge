using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.Tutorial;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>What a suggestion touches on the bench.</summary>
    public enum BenchControl { Width, Height, Thickness, Input, Screen, Clock, Price, Soc, Radio, Display, Cells, Memory, Storage, Camera, Software, Body, Board }

    /// <summary>
    /// A suggested change on the open design: which controls glow, and (when it is not applied yet) where the gauges would
    /// land. An applied one has no notch: the white ticks mark the values before it. It goes when it is undone.
    /// </summary>
    public sealed class BenchHint
    {
        public int DesignId;
        public string Label;                 // "22 mm thick"
        public Design Target;                // the open design with the suggestion on it
        public Design Base;                  // the design without it (what the notches are compared with)
        public Design Before;                // set when the suggestion was applied on the way in: the copy without it
        public readonly List<BenchControl> Controls = new List<BenchControl>();
        internal bool Shown;
        internal BenchMarks TargetMarks;
        internal int MarksWeek = -1;
    }

    /// <summary>
    /// Ways into the Bench from other screens (Home's successor line, the review's "Try it on the bench"). Call them only
    /// from the player's tap: they may add a design. Close your own sheet first.
    /// </summary>
    public sealed partial class BenchScreen
    {
        private static BenchHint _hint;

        /// <summary>The suggestion on the bench now, or null.</summary>
        public static BenchHint Hint { get { return _hint; } }

        /// <summary>
        /// Opens the bench on a design. With a change, its controls glow once and the gauges carry a notch where the change
        /// would land; the design itself is not touched.
        /// </summary>
        public static bool Open(int designId, Action<Design> change = null, string label = null)
        {
            var d = Session.G != null ? Session.G.DesignById(designId) : null;
            if (d == null || d.Owner >= 0) return false;
            _hint = null;
            if (change != null)
            {
                var target = d.Clone();
                change(target);
                _hint = MakeHint(d.Id, d, target, target, label);
            }
            ShowBench(d);
            return true;
        }

        /// <summary>Opens the bench on a design with its spec sheet.</summary>
        public static bool OpenSpecs(int designId)
        {
            if (!Open(designId)) return false;
            var b = GameApp.I != null && GameApp.I.Shell != null ? GameApp.I.Shell.CurrentScreen as BenchScreen : null;
            if (b != null && b._d != null) b.SelectTab(TabSpecs);
            return true;
        }

        /// <summary>The same with the sheet of one line open.</summary>
        public static bool OpenLine(int designId, LineId line)
        {
            if (!OpenSpecs(designId)) return false;
            var b = GameApp.I != null && GameApp.I.Shell != null ? GameApp.I.Shell.CurrentScreen as BenchScreen : null;
            if (b != null && b._d != null) b.OpenLineSheet(line);
            return true;
        }

        /// <summary>
        /// The successor of a phone: its unlocked copy if one is on the bench, otherwise a new duplicate. Never makes a
        /// second copy. Selects it and shows the bench.
        /// </summary>
        public static Design OpenSuccessor(Product p, out bool existed)
        {
            existed = false;
            var g = Session.G;
            if (g == null) return null;
            var d = g.StartSuccessor(p, out existed);
            if (d == null) return null;
            _hint = null;
            string note = null;
            if (!existed && !Lesson.Active)   // in the lesson Pip's bubble stands there and says what to do
            {
                int clear = g.CooldownEnds(d.PlannedPrice);
                note = clear > g.S.Week   // one line on a phone, whatever the name
                    ? "A copy. Testers want something new until " + SuccessorFlow.Month(clear) + "."
                    : "A copy of " + p.Name + ". Make it better!";
            }
            ShowBench(d, note);
            return d;
        }

        /// <summary>
        /// "Try it on the bench": opens the phone's successor with the suggestion on it. A new copy gets the change (one
        /// Undo takes it back). A copy that was already there opens as the player left it, with the change only marked. A note
        /// on the board says what happened.
        /// </summary>
        public static Design TryOnBench(Product p, Action<Design> change, string label, out bool existed)
        {
            existed = false;
            var g = Session.G;
            if (g == null) return null;
            var d = g.StartSuccessor(p, out existed);
            if (d == null) return null;
            _hint = null;
            string note = null;
            string what = string.IsNullOrEmpty(label) ? "the suggested change" : label;
            if (change != null && !existed)
            {
                var before = d.Clone();
                change(d);
                _hint = MakeHint(d.Id, before, d, d.Clone(), label);
                _hint.Before = before;
                note = "Now " + what + ". Stars: " + g.RateNow(before, before.PlannedPrice).R.ToString("0.0") + " to " + g.RateNow(d, d.PlannedPrice).R.ToString("0.0") + ". "
                    + NewWarning(g.Evaluate(before), g.Evaluate(d));
            }
            else if (change != null)
            {
                DraftFix fit;
                var controls = new List<BenchControl>();
                var target = OnDraft(g, p.Design, change, d, controls, out fit);
                note = "Still as you left it. ";
                if (fit == DraftFix.Has) note += "It has this change already.";
                else if (fit == DraftFix.NoGain) note += "This change would not lift its score.";
                else
                {
                    _hint = new BenchHint { DesignId = d.Id, Label = label, Target = target, Base = d.Clone() };
                    _hint.Controls.AddRange(controls);
                    note += "The amber marks show what " + what + " would do.";
                }
            }
            ShowBench(d, note);
            return d;
        }

        /// <summary>What a suggestion can still do for a design the player already has on the bench.</summary>
        public enum DraftFix { Marked, Has, NoGain }

        /// <summary>
        /// A phone's suggestion put on the player's own draft. The change is worked out on the phone it was suggested for, then
        /// only the values this draft does not meet yet are raised. A pure query: returns the changed clone, or an unchanged
        /// one when the draft has it already or would not gain from it.
        /// </summary>
        public static Design OnDraft(Game g, Design phone, Action<Design> change, Design draft, List<BenchControl> controls, out DraftFix fit)
        {
            var with = phone.Clone();
            change(with);
            var target = draft.Clone();
            bool arrange = false;
            foreach (var c in Diff(phone, with))
            {
                if (c == BenchControl.Board) arrange = true;
                else if (Raise(c, with, target)) controls.Add(c);
            }
            fit = DraftFix.Has;
            if (controls.Count == 0) return draft.Clone();
            var packed = target.Clone();
            if (arrange && Bench.AutoArrange(packed, g.Tech()) && packed.Parts.Count == draft.Parts.Count) { target = packed; controls.Add(BenchControl.Board); }
            else BenchModel.ClampIntoBoard(target);
            fit = DraftFix.Marked;
            if (g.RateNow(target, target.PlannedPrice).R >= g.RateNow(draft, draft.PlannedPrice).R + 0.05) return target;
            fit = DraftFix.NoGain;
            controls.Clear();
            return draft.Clone();
        }

        /// <summary>A sentence about a warning the change brings with it, or "".</summary>
        private static string NewWarning(BenchResult before, BenchResult after)
        {
            if (after.ThrottleFactor < before.ThrottleFactor) return "It runs hot now and the chip slows down. ";
            if (after.HotSpots > before.HotSpots) return "It has a hot spot now. ";
            return "";
        }

        private static void ShowBench(Design d, string note = null)
        {
            Session.SelectedDesignId = d.Id;
            var shell = GameApp.I != null ? GameApp.I.Shell : null;
            if (shell == null) return;
            _note = note; _noteFor = d.Id; _noteUntil = Time.unscaledTime + NoteSeconds;
            shell.Show(ScreenId.Bench);
            Session.Changed();
        }

        // the note a way in leaves on the board: kept here because the first layout may rebuild the board
        private const float NoteSeconds = 9;
        private static string _note;
        private static int _noteFor = -1;
        private static float _noteUntil;

        private void ShowNote()
        {
            bool on = _note != null && _d != null && _d.Id == _noteFor && Time.unscaledTime < _noteUntil;
            if (!on) _note = null;
            _board.Note(_note, _noteUntil - Time.unscaledTime);
        }

        private void DropNote()
        {
            _note = null;
            _board?.Note(null, 0);
        }

        private static BenchHint MakeHint(int id, Design from, Design with, Design target, string label)
        {
            var h = new BenchHint { DesignId = id, Label = label, Target = target, Base = from.Clone() };
            h.Controls.AddRange(Diff(from, with));
            return h;
        }

        private static bool Differ(double a, double b) { return Math.Abs(a - b) > 1e-6; }

        /// <summary>The controls whose values differ between two designs.</summary>
        private static List<BenchControl> Diff(Design a, Design b)
        {
            var l = new List<BenchControl>();
            if (Differ(a.W, b.W)) l.Add(BenchControl.Width);
            if (Differ(a.H, b.H)) l.Add(BenchControl.Height);
            if (Differ(a.T, b.T)) l.Add(BenchControl.Thickness);
            if (a.Input != b.Input) l.Add(BenchControl.Input);
            if (Differ(a.Diagonal, b.Diagonal)) l.Add(BenchControl.Screen);
            if (Differ(a.Clock, b.Clock)) l.Add(BenchControl.Clock);
            if (Differ(a.PlannedPrice, b.PlannedPrice)) l.Add(BenchControl.Price);
            if (a.SocTier != b.SocTier) l.Add(BenchControl.Soc);
            if (a.RadioTier != b.RadioTier) l.Add(BenchControl.Radio);
            if (a.DisplayTier != b.DisplayTier) l.Add(BenchControl.Display);
            if (a.CellsTier != b.CellsTier) l.Add(BenchControl.Cells);
            if (a.MemoryTier != b.MemoryTier) l.Add(BenchControl.Memory);
            if (a.StorageTier != b.StorageTier) l.Add(BenchControl.Storage);
            if (a.CameraTier != b.CameraTier) l.Add(BenchControl.Camera);
            if (a.SoftwareTier != b.SoftwareTier) l.Add(BenchControl.Software);
            if (a.BodyTier != b.BodyTier) l.Add(BenchControl.Body);
            if (!BenchHistory.SameParts(a, b)) l.Add(BenchControl.Board);
            return l;
        }

        /// <summary>Lifts one value to the suggested one (every suggestion is a step up). False when the design is there already.</summary>
        private static bool Raise(BenchControl c, Design from, Design to)
        {
            bool Up(ref double v, double want) { if (v >= want - 1e-6) return false; v = want; return true; }
            bool UpTier(ref int v, int want) { if (v >= want) return false; v = want; return true; }
            switch (c)
            {
                case BenchControl.Width: return Up(ref to.W, from.W);
                case BenchControl.Height: return Up(ref to.H, from.H);
                case BenchControl.Thickness: return Up(ref to.T, from.T);
                case BenchControl.Screen:   // the draft's own face may be smaller
                    return Up(ref to.Diagonal, Math.Min(from.Diagonal, Math.Floor(Bench.MaxDiagonal(to, to.DisplayTier) * 10) / 10.0));
                case BenchControl.Clock: return Up(ref to.Clock, from.Clock);
                case BenchControl.Soc: return UpTier(ref to.SocTier, from.SocTier);
                case BenchControl.Radio: return UpTier(ref to.RadioTier, from.RadioTier);
                case BenchControl.Display: return UpTier(ref to.DisplayTier, from.DisplayTier);
                case BenchControl.Cells: return UpTier(ref to.CellsTier, from.CellsTier);
                case BenchControl.Memory: return UpTier(ref to.MemoryTier, from.MemoryTier);
                case BenchControl.Storage: return UpTier(ref to.StorageTier, from.StorageTier);
                case BenchControl.Camera: return UpTier(ref to.CameraTier, from.CameraTier);
                case BenchControl.Software: return UpTier(ref to.SoftwareTier, from.SoftwareTier);
                case BenchControl.Body: return UpTier(ref to.BodyTier, from.BodyTier);
                default: return false;
            }
        }

        // ---------------------------------------------------------------- on the bench

        /// <summary>The hint for the design on the bench, or null (a hint for another design is dropped).</summary>
        private BenchHint LiveHint()
        {
            if (_hint == null || _d == null) return null;
            if (_peeking) return _hint;   // the design shown is a frozen copy
            if (_hint.DesignId != _d.Id || _locked) { _hint = null; return null; }
            if (_hint.Shown && _hint.Before == null && BenchHistory.Same(_d, _hint.Target)) { _hint = null; return null; }   // the player did it
            return _hint;
        }

        /// <summary>First refresh after a suggestion opened the bench: brings its controls into view and lets them glow once.</summary>
        private void ShowHint()
        {
            var h = LiveHint();
            if (h == null || h.Shown) return;
            h.Shown = true;
            if (h.Controls.Count == 0) return;
            VisualElement first = null;
            int tab = TabBody;
            var glow = new List<VisualElement>();
            foreach (var c in h.Controls)
            {
                var e = ControlFor(c);
                if (e == null) continue;
                glow.Add(e);
                if (first == null && e != _btnAuto) { first = e; tab = TabOf(c); }
            }
            if (first != null) SelectTab(tab);
            // after the slide-in and the layout of a page that was hidden
            Root.schedule.Execute(() =>
            {
                if (_hint != h || Root == null || Root.panel == null) return;
                var sv = first != null ? first.GetFirstAncestorOfType<ScrollView>() : null;
                if (sv != null && first.panel != null) sv.ScrollTo(first);
                foreach (var e in glow) Kit.BenchGlow(e);
            }).StartingIn(Tween.ReduceMotion ? 60 : 340);
        }

        private VisualElement ControlFor(BenchControl c)
        {
            switch (c)
            {
                case BenchControl.Width: return _stW;
                case BenchControl.Height: return _stH;
                case BenchControl.Thickness: return _stT;
                case BenchControl.Input: return _shapeRow;
                case BenchControl.Price: return _stPrice;
                case BenchControl.Clock: case BenchControl.Soc: return _bin.TileOf((int)PartKind.Soc);
                case BenchControl.Radio: return _bin.TileOf((int)PartKind.Radio);
                case BenchControl.Cells: return _bin.TileOf(BenchBin.Battery);
                case BenchControl.Display: case BenchControl.Screen: return SpecRowOf(LineId.Screen);
                case BenchControl.Memory: return SpecRowOf(LineId.Memory);
                case BenchControl.Storage: return SpecRowOf(LineId.Storage);
                case BenchControl.Camera: return SpecRowOf(LineId.Camera);
                case BenchControl.Software: return SpecRowOf(LineId.Software);
                case BenchControl.Body: return SpecRowOf(LineId.Body);
                default: return _btnAuto;
            }
        }

        /// <summary>The page a control is on.</summary>
        private static int TabOf(BenchControl c)
        {
            switch (c)
            {
                case BenchControl.Screen: case BenchControl.Display: case BenchControl.Memory: case BenchControl.Storage: case BenchControl.Camera: case BenchControl.Software: case BenchControl.Body: return TabSpecs;
                case BenchControl.Price: return TabCheck;
                case BenchControl.Clock: case BenchControl.Soc: case BenchControl.Radio: case BenchControl.Cells: return TabParts;
                default: return TabBody;
            }
        }
    }
}
