using System;
using DeviceForge.Client.App;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>The five figures the gauges can carry a mark for. NaN = no mark.</summary>
    public sealed class BenchMarks
    {
        public double Cost = double.NaN, Score = double.NaN, Heat = double.NaN, Hours = double.NaN, Cells = double.NaN;

        /// <summary>The figures of a design against today's shelf.</summary>
        public static BenchMarks Of(Game g, Design d)
        {
            var b = g.Evaluate(d);
            var shelf = g.ShelfAt(d.PlannedPrice);
            return new BenchMarks
            {
                Cost = b.UnitCost, Heat = b.HeatRatio, Hours = b.Hours, Cells = b.BatteryCells,
                Score = 100 * Rating.Qx(b.Axis, shelf.Medians, shelf.Omega),
            };
        }

        /// <summary>Drops the figures that hardly differ from another set.</summary>
        public void KeepChanged(BenchMarks from)
        {
            if (Near(Cost, from.Cost)) Cost = double.NaN;
            if (Near(Score, from.Score)) Score = double.NaN;
            if (Near(Heat, from.Heat)) Heat = double.NaN;
            if (Near(Hours, from.Hours)) Hours = double.NaN;
            if (Near(Cells, from.Cells)) Cells = double.NaN;
        }

        private static bool Near(double a, double b) { return Math.Abs(a - b) <= 0.005 * Math.Max(1e-6, Math.Abs(b)); }
    }

    /// <summary>
    /// Undo, Before and the battery flood on the bench. Every edit ends in <see cref="Finish"/>: it records the step,
    /// refreshes every gauge, and lets the battery cells light up once the finger is off the glass.
    /// </summary>
    public sealed partial class BenchScreen
    {
        private readonly BenchHistory _hist = new BenchHistory();
        private VisualElement _btnUndo, _btnBefore;
        private string _undoNote;
        private int _gesture = 1;             // one per press: a held stepper or a slider drag is one step
        private Design _boardPre;             // the design before the board's write
        private BenchResult _floodFrom;       // the battery before the gesture
        private bool _floodPending;
        private BenchMarks _openMarks;
        private Design _openMarksOf;
        private int _openMarksWeek;
        // Before
        private bool _peeking;
        private Design _peekReal;
        private float _peekDown, _peekUntil;  // _peekUntil: 0 while held; a short tap leaves Before up for a moment
        private const float TapPeek = 0.3f, PeekLinger = 1.6f;
        private int _devFloor = -1;           // Undo steps before the first dev edit, -1 = none

        // ================================================================ edits

        /// <summary>True while a finger or the mouse button is down.</summary>
        private static bool Pressing() { return Kit.BenchPressing(); }

        /// <summary>A press anywhere on the bench: a new gesture, the flood jumps to its end, and Before ends unless it is its own button.</summary>
        private void OnRootDown(PointerDownEvent e)
        {
            _gesture++;
            _board?.EndFlood();
            var t = e.target as VisualElement;
            if (_peeking && (t == null || _btnBefore == null || (t != _btnBefore && !_btnBefore.Contains(t)))) EndPeek();
        }

        /// <summary>Ends an edit: one Undo step (shared by a held press), every gauge, then the battery flood.</summary>
        private void Finish(Design before, string label)
        {
            _hist.Commit(before, label, Pressing() ? _gesture : 0);
            _board.Unsay(_undoNote);   // "as you opened it" stops being true
            DropNote();
            _board.EndFlood();
            if (!_floodPending) _floodFrom = _s != null ? _s.B : null;
            _floodPending = true;
            Reevaluate();
            if (!Pressing()) PlayFlood();
        }

        private void PlayFlood()
        {
            var from = _floodFrom;
            _floodPending = false;
            _floodFrom = null;
            if (from == null || _d == null || _locked || _peeking) return;
            _board.Flood(from);
        }

        private void DropFlood()
        {
            _floodPending = false;
            _floodFrom = null;
            _board?.EndFlood();
        }

        // ================================================================ Undo

        /// <summary>Steps back one bench change (the button, Ctrl+Z and the "took it off" toast).</summary>
        public void Undo()
        {
            EndPeek();
            if (_d == null || _locked || _board == null || !_hist.CanUndo) return;
            _board.CancelDrag();
            DropFlood();
            string what = _hist.Undo();
            G.Refresh(_d);   // the generations that came back bring the small upgrades the company has today
            if (_hint != null && _hint.Before != null && !_hist.CanUndo) _hint = null;   // the suggestion itself was taken back
            DropNote();
            _board.Disarm();
            _board.Selection = -1;
            Reevaluate();
            RebuildList();
            Sfx.Tick(0.8f);
            Kit.Haptic();
            // short enough for the smallest phone's strip
            _undoNote = _hist.CanUndo ? "Undone: " + what : "Back to the start";
            _board.Say(_undoNote, Theme.TextDim, 2f);
        }

        /// <summary>The label of the step Undo would take back, or null.</summary>
        public string UndoLabel { get { return _hist.NextLabel; } }
        public int UndoSteps { get { return _hist.Count; } }

        /// <summary>Called whenever the design on the bench is resolved: another design or a started prototype clears the steps.</summary>
        private void SyncHistory()
        {
            _hist.Open(_d);
            // a miniaturise pick shrinks the part in the design itself: the steps have to follow
            int picks = G.S.MiniPicks.Count;
            if (_miniGame == G && picks != _miniSeen) FollowMiniPicks();
            int bought = Bought();
            if (_miniGame == G && bought != _boughtSeen) FollowUpgrade();
            _miniGame = G; _miniSeen = picks; _boughtSeen = bought;
            if (_d == null) return;
            if (_locked) { if (_hist.CanUndo || _hist.Changed) _hist.Clear(); return; }
            var h = LiveHint();
            if (h != null && !h.Shown && h.Before != null) _hist.OpenFrom(h.Before, string.IsNullOrEmpty(h.Label) ? "the suggestion" : h.Label);
        }

        private Game _miniGame;
        private int _miniSeen, _boughtSeen;

        /// <summary>How many small upgrades the company has, wherever they were bought.</summary>
        private int Bought()
        {
            int n = 0;
            foreach (int v in G.S.Tech.Strong) n += v;
            foreach (int v in G.S.Tech.Lean) n += v;
            foreach (int v in G.S.Tech.Refine) n += v;
            return n;
        }

        private void FollowMiniPicks()
        {
            Action<Design> shrink = d => { foreach (var k in G.S.MiniPicks) Bench.Miniaturise(d, (PartKind)k); };
            _hist.Rewrite(shrink);
            _openMarksOf = null;
            if (_hint == null) return;
            foreach (var d in new[] { _hint.Before, _hint.Target, _hint.Base }) if (d != null) shrink(d);
            _hint.TargetMarks = null;
        }

        /// <summary>A small upgrade was bought: earlier states of this phone have it too, so neither Undo nor the marks take it for an edit.</summary>
        private void FollowUpgrade()
        {
            _hist.Rewrite(d => G.Refresh(d));
            _openMarksOf = null;
            if (_hint == null) return;
            foreach (var d in new[] { _hint.Before, _hint.Target, _hint.Base }) if (d != null) G.Refresh(d);
            _hint.TargetMarks = null;
        }

        private void RefreshHistory()
        {
            // a frozen design can never use them
            bool real = !_locked || _peeking;
            if (_btnUndo != null) _btnUndo.style.display = real ? DisplayStyle.Flex : DisplayStyle.None;
            if (_btnBefore != null) _btnBefore.style.display = real ? DisplayStyle.Flex : DisplayStyle.None;
            Kit.BenchEnable(_btnUndo, !_locked && _hist.CanUndo);
            Kit.BenchEnable(_btnBefore, _peeking || (!_locked && _hist.Changed));
            BenchMarks open = null, target = null;
            if (!_locked && _hist.Changed)
            {
                if (_openMarks == null || _openMarksOf != _hist.Opening || _openMarksWeek != G.S.Week)
                {
                    _openMarks = BenchMarks.Of(G, _hist.Opening);
                    _openMarksOf = _hist.Opening;
                    _openMarksWeek = G.S.Week;
                }
                open = _openMarks;
            }
            var h = LiveHint();
            if (h != null && h.Before == null)
            {
                if (h.TargetMarks == null || h.MarksWeek != G.S.Week)
                {
                    h.TargetMarks = BenchMarks.Of(G, h.Target);
                    h.TargetMarks.KeepChanged(BenchMarks.Of(G, h.Base));
                    h.MarksWeek = G.S.Week;
                }
                target = h.TargetMarks;
            }
            _gauges.SetMarks(open, target);
        }

        /// <summary>The Undo button and the Before button (press and hold to look at the design as it was opened).</summary>
        private void MakeHistoryButtons()
        {
            _btnUndo = Kit.BenchTool("icons/act_undo", Undo, () => _hist.CanUndo
                ? "Undo" + (Layout.Touch ? "" : " (Ctrl+Z)") + ": takes back the last change (" + _hist.NextLabel + ")."
                : "Undo: nothing to take back.");
            // no tip on touch: its long-press would fight the hold. A short tap shows Before for a moment and the board says what it is.
            _btnBefore = Kit.BenchTool("icons/act_compare", null, Layout.Touch ? (Func<string>)null : () => _hist.Changed ? "Before: hold to see this phone as it was when you opened it." : "Before: nothing has changed yet.");
            var b = _btnBefore;
            b.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0 || !_hist.Changed) return;
                b.CapturePointer(e.pointerId);
                _peekDown = Time.unscaledTime;
                _peekUntil = 0;
                BeginPeek();
            });
            b.RegisterCallback<PointerUpEvent>(e => { ReleasePeek(); if (b.HasPointerCapture(e.pointerId)) b.ReleasePointer(e.pointerId); });
            b.RegisterCallback<PointerCancelEvent>(_ => ReleasePeek());
            b.RegisterCallback<PointerCaptureOutEvent>(_ => ReleasePeek());
        }

        // ================================================================ Before

        private void BeginPeek()
        {
            if (_peeking || _d == null || _locked || _board == null || !_hist.Changed) return;
            _board.CancelDrag();
            DropFlood();
            _peeking = true;
            _peekReal = _d;
            DropNote();
            if (_btnBefore != null) _btnBefore.style.backgroundColor = Theme.AmberDeep;
            var was = _hist.Opening.Clone();
            was.Name = _d.Name;
            G.Refresh(was);
            // the usual refresh, on a frozen copy: every panel shows the old design and none can edit it
            _d = was;
            _locked = true;
            _s = BenchModel.Snap(G, was);
            _board.Peek(was, _s.B);
            _gauges.Set(_s);
            RefreshBinOnly();
            RefreshControls();
            RefreshCheck();
            _specsDirty = true;
            RefreshSpecs();
            RefreshEstimate();
            _previewDirty = true;
        }

        private void ReleasePeek()
        {
            if (!_peeking || _peekUntil > 0) return;
            if (Time.unscaledTime - _peekDown < TapPeek) { _peekUntil = Time.unscaledTime + PeekLinger; _board?.PeekTapped(); }
            else EndPeek();
        }

        private void EndPeek()
        {
            if (!StopPeek()) return;
            Reevaluate();
        }

        /// <summary>Puts the real design back without refreshing the panels. True if Before was up.</summary>
        private bool StopPeek()
        {
            if (!_peeking) return false;
            _peeking = false;
            if (_btnBefore != null) _btnBefore.style.backgroundColor = Theme.Raised2;
            _d = _peekReal;
            _peekReal = null;
            _locked = _d != null && _d.Locked;
            _board?.Unpeek();
            _previewDirty = true;
            return true;
        }

        /// <summary>Per frame: ends a short tap's Before, and floods the battery once a held stepper or slider is let go.</summary>
        private void StepHistory()
        {
            if (_peeking && _peekUntil > 0 && Time.unscaledTime > _peekUntil) EndPeek();
            if (_floodPending && !Pressing()) PlayFlood();
        }

        // ================================================================ dev states (see DevState)

        private double TMax { get { double a, b, c, d, e, f; Bench.BodyLimits(_d.BodyTier, 0, _d.Input, out a, out b, out c, out d, out e, out f); return f; } }
        private double HMax { get { double a, b, c, d, e, f; Bench.BodyLimits(_d.BodyTier, 0, _d.Input, out a, out b, out c, out d, out e, out f); return d; } }

        /// <summary>"edited", "undo", "before", "flood", "suggest", "remove" (a part, with its toast): bench changes that "clear" takes back.</summary>
        private bool DevHistoryState(string state)
        {
            if (_d == null || _locked) return false;
            if (state == "undo") { if (!_hist.CanUndo) return false; Undo(); return true; }
            if (state == "suggest")
            {
                if (_d.T + 2 > TMax) return false;
                var target = _d.Clone();
                target.T += 2;
                _hint = MakeHint(_d.Id, _d, target, target, target.T.ToString("0.#") + " mm thick");
                Reevaluate();
                ShowHint();
                return true;
            }
            if (_devFloor < 0) _devFloor = _hist.Count;
            if (state == "remove")
            {
                int at = _d.Parts.FindIndex(p => p.Kind == (int)PartKind.Vibration);   // the longest name
                if (at < 0) at = _d.Parts.Count - 1;
                if (at < 0) return false;
                _board.FlashPart(at);
                _board.RemoveSelected();
                return true;
            }
            if (state == "flood")
            {
                int before = _s.B.BatteryCells;
                for (int i = 0; i < 4 && _s.B.BatteryCells == before; i++)
                {
                    if (_d.H + 8 > HMax) break;
                    Chassis("height", () => _d.H += 8);
                }
                return _s.B.BatteryCells != before;
            }
            if (_d.T + 2 <= TMax) Chassis("thickness", () => _d.T += 2);
            Edit("clock", () => _d.Clock = _d.Clock > 0.8 ? 0.7 : 0.9);
            if (state == "before") { _peekDown = Time.unscaledTime; _peekUntil = 0; BeginPeek(); return _peeking; }
            return true;
        }

        private void DevClearHistory()
        {
            EndPeek();
            if (_hint != null && _hint.Before == null) { _hint = null; if (_d != null) Reevaluate(); }
            if (_devFloor < 0) return;
            while (_hist.Count > _devFloor && !_locked) _hist.Undo();
            if (_d != null) G.Refresh(_d);
            _devFloor = -1;
            DropFlood();
            if (_d != null) Reevaluate();
        }
    }
}
