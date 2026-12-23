using System;
using System.Collections.Generic;
using System.Reflection;
using DeviceForge.Core;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// The bench's Undo and Before: the state of the open design before each change (up to 50 steps) and the design as it
    /// was when it was opened. Plain C#, never saved. A step is recorded after the change, from a clone taken before it, so
    /// a change that changes nothing leaves no step.
    ///
    /// Identity is not part of the history: Id, Owner, Locked, the name, the predecessor, the makers and the small upgrades stay as they are:
    /// after an Undo the owner calls Game.Refresh, which gives every generation the small upgrades the company owns.
    /// </summary>
    public sealed class BenchHistory
    {
        public const int MaxSteps = 50;

        private sealed class Step
        {
            public Design State;     // before the change
            public string Label;     // "thickness", "move"
            public int Gesture;      // changes of one held gesture share a step; 0 = never shared
        }

        private readonly List<Step> _steps = new List<Step>();
        private Design _design;

        /// <summary>The design as it was when it was opened (a clone), or null.</summary>
        public Design Opening { get; private set; }
        public int Count { get { return _steps.Count; } }
        public bool CanUndo { get { return _steps.Count > 0; } }
        /// <summary>The newest step as an opaque handle: compare it later to know whether Undo would still take back that change. Null = no step.</summary>
        public object Newest { get { return _steps.Count > 0 ? _steps[_steps.Count - 1] : null; } }
        /// <summary>What Undo would take back ("thickness"), or null.</summary>
        public string NextLabel { get { return _steps.Count > 0 ? _steps[_steps.Count - 1].Label : null; } }

        /// <summary>Starts a new history when another design comes onto the bench; the same design keeps its history.</summary>
        public void Open(Design d)
        {
            if (ReferenceEquals(d, _design)) return;
            _design = d;
            Clear();
        }

        /// <summary>Forgets every step; the design as it is now becomes the opening state.</summary>
        public void Clear()
        {
            _steps.Clear();
            Opening = _design != null ? _design.Clone() : null;
        }

        /// <summary>Puts an earlier state under the history as its opening, reached by one step (a suggestion applied on the way in).</summary>
        public void OpenFrom(Design before, string label)
        {
            _steps.Clear();
            if (_design == null || before == null || Same(before, _design)) { Clear(); return; }
            Opening = before.Clone();
            _steps.Add(new Step { State = before.Clone(), Label = label });
        }

        /// <summary>
        /// Applies a change that did not come from the bench (the company now builds a part smaller) to the opening state and
        /// to every step, so Undo never brings the old part back and Before shows only what the player changed.
        /// </summary>
        public void Rewrite(Action<Design> change)
        {
            if (Opening != null) change(Opening);
            foreach (var s in _steps) change(s.State);
        }

        /// <summary>
        /// Records a finished change from its state before. Changes with the same label and gesture (a held stepper, a slider
        /// drag) make one step. Returns true if the design really changed.
        /// </summary>
        public bool Commit(Design before, string label, int gesture)
        {
            if (_design == null || before == null || Same(before, _design)) return false;
            var last = _steps.Count > 0 ? _steps[_steps.Count - 1] : null;
            if (gesture != 0 && last != null && last.Gesture == gesture && last.Label == label)
            {
                if (Same(last.State, _design)) _steps.RemoveAt(_steps.Count - 1);   // back where the gesture began
                return true;
            }
            // the first step is the way back to the opening state, so the second-oldest makes room
            if (_steps.Count >= MaxSteps) _steps.RemoveAt(1);
            _steps.Add(new Step { State = before, Label = label, Gesture = gesture });
            return true;
        }

        /// <summary>Takes back the last step in the design itself (the save and the board hold that object). Returns its label, or null.</summary>
        public string Undo()
        {
            if (_design == null || _steps.Count == 0) return null;
            var s = _steps[_steps.Count - 1];
            _steps.RemoveAt(_steps.Count - 1);
            Restore(s.State, _design);
            return s.Label;
        }

        /// <summary>True when the design differs from its opening state.</summary>
        public bool Changed { get { return _design != null && Opening != null && !Same(Opening, _design); } }

        // ---------------------------------------------------------------- fields

        private static readonly FieldInfo[] Fields = EditableFields();

        private static FieldInfo[] EditableFields()
        {
            var list = new List<FieldInfo>();
            foreach (var f in typeof(Design).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                switch (f.Name)
                {
                    case nameof(Design.Id): case nameof(Design.Owner): case nameof(Design.Locked):
                    case nameof(Design.Name): case nameof(Design.PredecessorId): case nameof(Design.Parts): continue;
                    // the small upgrades follow the generations and the company (Game.Refresh), the makers sign at the start: neither is an edit
                    case nameof(Design.Strong): case nameof(Design.Lean): case nameof(Design.Refine): case nameof(Design.Team): case nameof(Design.Signed): continue;
                }
                if (!f.IsInitOnly) list.Add(f);
            }
            return list.ToArray();
        }

        /// <summary>Copies every editable field and the parts from one design into another.</summary>
        public static void Restore(Design from, Design to)
        {
            foreach (var f in Fields) f.SetValue(to, f.GetValue(from));
            var parts = new List<Placement>(from.Parts.Count);
            foreach (var p in from.Parts) parts.Add(p.Clone());
            to.Parts = parts;
        }

        /// <summary>Whether two designs are the same phone: every editable field and every placement, in order.</summary>
        public static bool Same(Design a, Design b)
        {
            foreach (var f in Fields) if (!Equals(f.GetValue(a), f.GetValue(b))) return false;
            return SameParts(a, b);
        }

        public static bool SameParts(Design a, Design b)
        {
            if (a.Parts.Count != b.Parts.Count) return false;
            for (int i = 0; i < a.Parts.Count; i++)
            {
                var p = a.Parts[i]; var q = b.Parts[i];
                if (p.Kind != q.Kind || p.X != q.X || p.Y != q.Y || p.W != q.W || p.H != q.H) return false;
            }
            return true;
        }
    }
}
