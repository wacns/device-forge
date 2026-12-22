using System;
using DeviceForge.Client.App;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.InputSystem;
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
            var band = Market.BandOf(d.PlannedPrice, g.Year);
            return new BenchMarks
            {
                Cost = b.UnitCost, Heat = b.HeatRatio, Hours = b.Hours, Cells = b.BatteryCells,
                Score = 100 * Rating.Qx(b.Axis, g.Medians(band), Market.Omega(band, g.FracYear)),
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
        private Button _btnUndo, _btnBefore;
        private VisualElement _histRow;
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
        private static bool Pressing()
        {
            var m = Mouse.current;
            if (m != null && m.leftButton.isPressed) return true;
            var t = Touchscreen.current;
            if (t != null && t.press.isPressed) return true;
            var p = Pen.current;
            return p != null && p.tip.isPressed;
        }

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
            if (_hint != null && _hint.Before != null && !_hist.CanUndo) _hint = null;   // the suggestion itself was taken back
            DropNote();
            _board.Disarm();
            _board.Selection = -1;
            Reevaluate();
            RebuildList();
            Sfx.Tick(0.8f);
            Kit.Haptic();
            // short enough for the smallest phone's strip
            _undoNote = _hist.CanUndo ? "Undone: " + what : "All undone: as you opened it";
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
            _miniGame = G; _miniSeen = picks;
            if (_d == null) return;
            if (_locked) { if (_hist.CanUndo || _hist.Changed) _hist.Clear(); return; }
            var h = LiveHint();
            if (h != null && !h.Shown && h.Before != null) _hist.OpenFrom(h.Before, string.IsNullOrEmpty(h.Label) ? "the suggestion" : h.Label);
        }

        private Game _miniGame;
        private int _miniSeen;

        private void FollowMiniPicks()
        {
            Action<Design> shrink = d => { foreach (var k in G.S.MiniPicks) Bench.Miniaturise(d, (PartKind)k); };
            _hist.Rewrite(shrink);
            _openMarksOf = null;
            if (_hint == null) return;
            foreach (var d in new[] { _hint.Before, _hint.Target, _hint.Base }) if (d != null) shrink(d);
            _hint.TargetMarks = null;
        }

        private void RefreshHistory()
        {
            // a frozen design can never use them: the gauges get the room
            if (_histRow != null) _histRow.style.display = _locked ? DisplayStyle.None : DisplayStyle.Flex;
            _btnUndo?.SetEnabled(!_locked && _hist.CanUndo);
            _btnBefore?.SetEnabled(!_locked && _hist.Changed);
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

        /// <summary>The Undo and Before buttons as a pair. Before always has its word; the picture goes where there is no room.</summary>
        private VisualElement BuildHistoryButtons(bool roomy)
        {
            var row = Kit.Row(6);
            row.style.flexShrink = 0;
            _btnUndo = Kit.BenchToolButton(Kit.BenchGlyph.Undo, "", Undo);
            Kit.BenchTip(_btnUndo, () => _hist.CanUndo
                ? (Layout.Touch ? "" : "Ctrl+Z: ") + "takes back the last change (" + _hist.NextLabel + "). " + _hist.Count + (_hist.Count == 1 ? " step" : " steps") + " since you opened this design."
                : "Nothing to take back since you opened this design.");
            row.Add(_btnUndo);

            _btnBefore = Kit.BenchToolButton(Kit.BenchGlyph.Before, "Before", null);
            if (!roomy)
            {
                _btnBefore[0].style.display = DisplayStyle.None;
                _btnBefore.style.paddingLeft = _btnBefore.style.paddingRight = 7;
            }
            // no tip on touch: its long-press would fight the hold. A short tap shows Before for a moment and the board says what it is.
            if (!Layout.Touch) Kit.BenchTip(_btnBefore, () => _hist.Changed ? "Hold to see this design as it was when you opened it." : "Nothing has changed since you opened this design.");
            var b = _btnBefore;
            b.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0) return;
                _peekDown = Time.unscaledTime;
                _peekUntil = 0;
                BeginPeek();
            }, TrickleDown.TrickleDown);
            b.RegisterCallback<PointerUpEvent>(_ => ReleasePeek(), TrickleDown.TrickleDown);
            b.RegisterCallback<PointerCancelEvent>(_ => ReleasePeek(), TrickleDown.TrickleDown);
            b.RegisterCallback<PointerCaptureOutEvent>(_ => ReleasePeek());
            row.Add(b);
            _histRow = row;
            return row;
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
            _btnBefore?.EnableInClassList("df-btn--selected", true);
            var was = _hist.Opening.Clone();
            was.Name = _d.Name;
            // the usual refresh, on a frozen copy: every panel shows the old design and none can edit it
            _d = was;
            _locked = true;
            _s = BenchModel.Snap(G, was);
            _board.Peek(was, _s.B);
            _gauges.Set(_s);
            RefreshBinOnly();
            RefreshControls();
            RefreshIssues();
            RefreshBottom();
            RefreshEstChip();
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
            _btnBefore?.EnableInClassList("df-btn--selected", false);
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

        /// <summary>"edited", "undo", "before", "flood", "suggest", "remove" (a part, with its toast): bench changes that "clear" takes back.</summary>
        private bool DevHistoryState(string state)
        {
            if (_d == null || _locked) return false;
            if (state == "undo") { if (!_hist.CanUndo) return false; Undo(); return true; }
            if (state == "suggest")
            {
                if (_d.T + 2 > Defs.TMax) return false;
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
                    if (_d.W + 4 > Defs.WMax) break;
                    Chassis("width", () => _d.W += 4);
                }
                return _s.B.BatteryCells != before;
            }
            if (_d.T + 2 <= Defs.TMax) Chassis("thickness", () => _d.T += 2);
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
            _devFloor = -1;
            DropFlood();
            if (_d != null) Reevaluate();
        }
    }
}
