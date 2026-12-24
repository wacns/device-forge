using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace DeviceForge.Client.UI
{
    /// <summary>
    /// What a finger really did, judged once at the very top of the panel, before any control sees the event. One rule for
    /// all screens: a press counts only when the finger went down, stayed within <see cref="Slop"/> (a little more where nothing scrolls) and was lifted by the
    /// player. A swipe that starts on a button only scrolls; how long the finger rests does not matter; a touch the system
    /// takes away (a gesture, a call, leaving the app) does nothing.
    ///
    /// UI Toolkit alone does not do this: its click has no distance limit, and a cancelled touch arrives as a normal
    /// "finger up". So a click that was no tap is stopped here (this covers every hand-written ClickEvent too), Kit.Button
    /// asks <see cref="Tap"/>, and a cancelled touch is turned into a real PointerCancelEvent.
    /// Presses that come from code or keys (NavigationSubmit, a ClickEvent without a finger) always count.
    /// </summary>
    public static class Finger
    {
        /// <summary>How far a finger may slide and still tap, in u: the distance at which Unity's ScrollView starts to scroll.</summary>
        public const float Slop = 10;
        /// <summary>The same where nothing can scroll (the top bar, a card on its own): a thumb that rolls still presses.</summary>
        public const float LooseSlop = 18;
        /// <summary>A second tap on the same spot this soon after a sheet closed was meant for the sheet.</summary>
        public const float GuardSeconds = 0.3f;
        private const float GuardRadius = 40;

        private sealed class Press
        {
            public Vector2 Down, At;
            public float Travel, Limit = Slop;
            public bool Finger, Over = true, Cancelled, Void;
            public int EndFrame = -10;
            public float Since;
            public bool Moved { get { return Finger && Travel > Limit; } }
            public bool Ok { get { return !Cancelled && !Void && !Moved; } }
        }

        private static readonly Press[] Presses = new Press[PointerId.maxPointers];
        private static VisualElement _top;
        private static float _quietSince;
        private static float _lastEnd = -10, _guardUntil = -10;
        private static Vector2 _lastAt, _guardAt;

        /// <summary>Runs for every accepted press of a kit control, just before its action (so also when the action removes the control). The name, or "".</summary>
        public static event Action<string> Pressed;
        /// <summary>The control during <see cref="Pressed"/>.</summary>
        public static VisualElement PressedElement { get; private set; }
        /// <summary>A pointer went down (position in u) or ended, however it ended. Raised before the controls see it.</summary>
        public static event Action<int, Vector2> WentDown;
        public static event Action<int> Ended;

        // ---------------------------------------------------------------- questions

        /// <summary>
        /// The first line of a hand-written handler: true when the event ends a real tap (or does not come from a finger).
        /// Works for ClickEvent and PointerUpEvent.
        /// </summary>
        public static bool Tap(EventBase e)
        {
            var p = e as IPointerEvent;
            if (p == null) return true;
            var s = Of(p.pointerId);
            // a press that ended in an earlier frame has nothing to do with this event: it was sent by code
            return s == null || (s.Over && s.EndFrame != Time.frameCount) || s.Ok;
        }

        /// <summary>The touch was taken away by the system (or the app lost the screen).</summary>
        public static bool Cancelled(int pointerId) { var s = Of(pointerId); return s != null && s.Cancelled; }
        /// <summary>The finger slid too far for a tap (never true for a mouse).</summary>
        public static bool Moved(int pointerId) { var s = Of(pointerId); return s != null && s.Moved; }
        /// <summary>The press is still a tap in the making: down, not moved, not cancelled.</summary>
        public static bool Holding(int pointerId) { var s = Of(pointerId); return s != null && !s.Over && s.Ok; }
        /// <summary>How far the finger is from where it went down, in u.</summary>
        public static Vector2 Offset(int pointerId) { var s = Of(pointerId); return s == null ? Vector2.zero : s.At - s.Down; }
        /// <summary>The finger (or mouse button) is down.</summary>
        public static bool Down(int pointerId) { var s = Of(pointerId); return s != null && !s.Over; }
        public static bool IsDown { get { foreach (var s in Presses) if (s != null && !s.Over) return true; return false; } }
        /// <summary>A finger is down that came down less than this long ago (another one may rest on the glass meanwhile).</summary>
        public static bool DownWithin(float seconds) { foreach (var s in Presses) if (s != null && !s.Over && Time.unscaledTime - s.Since < seconds) return true; return false; }
        /// <summary>Seconds since the last touch ended; 0 while one is down. For cards that must not appear under a finger.</summary>
        public static float QuietFor { get { return IsDown ? 0 : Time.unscaledTime - _quietSince; } }

        private static Press Of(int id) { return id >= 0 && id < Presses.Length ? Presses[id] : null; }

        // ---------------------------------------------------------------- called by the kit and the shell

        internal static void Fire(VisualElement e)
        {
            if (Pressed == null || e == null) return;
            var was = PressedElement;
            PressedElement = e;
            try { Pressed(e.name ?? ""); }
            catch (Exception x) { Debug.LogException(x); }
            PressedElement = was;
        }

        /// <summary>A sheet just closed: the second half of a double tap must not press what lies under it.</summary>
        internal static void Guard()
        {
            if (Time.unscaledTime - _lastEnd > 0.1f) return;   // not closed by a tap
            _guardAt = _lastAt;
            _guardUntil = Time.unscaledTime + GuardSeconds;
        }

        /// <summary>The app loses the screen: whatever is down now will not become a press or a drop.</summary>
        internal static void CancelAll()
        {
            for (int i = 0; i < Presses.Length; i++)
            {
                var s = Presses[i];
                if (s == null || s.Over) continue;
                s.Cancelled = true;
                End(i, s);
                var held = _top != null && _top.panel != null ? _top.panel.GetCapturingElement(i) as VisualElement : null;
                if (held != null) held.ReleasePointer(i);   // the control hears PointerCaptureOut and lets go
            }
        }

        // ---------------------------------------------------------------- the tracker

        /// <summary>Once, before the shell is built: nothing may listen earlier. Tips live on the visual tree itself, so this must too.</summary>
        public static void Install(VisualElement root)
        {
            if (root.panel == null)
            {
                EventCallback<AttachToPanelEvent> later = null;
                later = _ => { root.UnregisterCallback(later); Install(root); };
                root.RegisterCallback(later);
                return;
            }
            var top = root.panel.visualTree;
            if (_top == top) return;
            _top = top;
            top.RegisterCallback<PointerDownEvent>(OnDown, TrickleDown.TrickleDown);
            top.RegisterCallback<PointerMoveEvent>(OnMove, TrickleDown.TrickleDown);
            top.RegisterCallback<PointerUpEvent>(OnUp, TrickleDown.TrickleDown);
            top.RegisterCallback<PointerCancelEvent>(OnCancel, TrickleDown.TrickleDown);
            top.RegisterCallback<ClickEvent>(OnClick, TrickleDown.TrickleDown);
            top.RegisterCallback<PointerCaptureEvent>(OnCapture, TrickleDown.TrickleDown);
            InputState.onChange -= OnInput;
            InputState.onChange += OnInput;
        }

        private static void OnDown(PointerDownEvent e)
        {
            if (e.button != 0 || e.pointerId < 0 || e.pointerId >= Presses.Length) return;
            var s = Presses[e.pointerId] ?? (Presses[e.pointerId] = new Press());
            s.Down = s.At = e.position;
            s.Travel = 0;
            s.Since = Time.unscaledTime;
            s.Finger = e.pointerType != UnityEngine.UIElements.PointerType.mouse;
            s.Over = s.Cancelled = false;
            s.Limit = LooseSlop;
            for (var p = e.target as VisualElement; p != null; p = p.hierarchy.parent) if (p is ScrollView) { s.Limit = Slop; break; }
            s.Void = Time.unscaledTime < _guardUntil && (s.Down - _guardAt).magnitude < GuardRadius;
            WentDown?.Invoke(e.pointerId, s.Down);
        }

        /// <summary>
        /// A control that captured the pointer (every Unity button, slider and dragged part) gets the moves and the lift alone:
        /// they do not pass through the tree, so the tracker never saw them. It listens on that control too, before the control
        /// itself does. Registering again changes nothing.
        /// </summary>
        private static void OnCapture(PointerCaptureEvent e)
        {
            var held = e.target as VisualElement;
            if (held == null || held == _top) return;
            held.RegisterCallback<PointerMoveEvent>(OnMove, TrickleDown.TrickleDown);
            held.RegisterCallback<PointerUpEvent>(OnUp, TrickleDown.TrickleDown);
            held.RegisterCallback<PointerCancelEvent>(OnCancel, TrickleDown.TrickleDown);
        }

        private static void Follow(Press s, Vector2 at)
        {
            s.At = at;
            float d = (at - s.Down).magnitude;
            if (d > s.Travel) s.Travel = d;
        }

        private static void OnMove(PointerMoveEvent e)
        {
            var s = Of(e.pointerId);
            if (s != null && !s.Over) Follow(s, e.position);
        }

        private static void OnUp(PointerUpEvent e)
        {
            var s = Of(e.pointerId);
            if (e.button != 0 || s == null || s.Over) return;
            Follow(s, e.position);
            if (s.Finger && TakeCancel(e.position)) s.Cancelled = true;
            End(e.pointerId, s);
            if (!s.Cancelled) return;
            // the Input System's UI module reports a cancelled touch as a lifted finger: pass on what it really was, so that
            // buttons, scroll views and dragged parts all let go without acting
            e.StopImmediatePropagation();
            var to = e.target as VisualElement;
            if (to == null || to.panel == null) return;
            using (var c = PointerCancelEvent.GetPooled(e)) { c.target = to; to.SendEvent(c); }
        }

        private static void OnCancel(PointerCancelEvent e)
        {
            var s = Of(e.pointerId);
            if (s == null || s.Over) return;
            s.Cancelled = true;
            End(e.pointerId, s);
        }

        private static void End(int id, Press s)
        {
            s.Over = true;
            s.EndFrame = Time.frameCount;
            _quietSince = _lastEnd = Time.unscaledTime;
            _lastAt = s.At;
            Ended?.Invoke(id);
        }

        private static void OnClick(ClickEvent e) { if (!Tap(e)) e.StopImmediatePropagation(); }

        // ---------------------------------------------------------------- cancelled touches, from the Input System

        private struct Lost { public int Touch; public Vector2 At; public float Time; }
        private static readonly List<Lost> Losts = new List<Lost>();
        private static readonly HashSet<int> Known = new HashSet<int>();   // a slot keeps its last phase: each touch counts once

        private static void OnInput(InputDevice device, InputEventPtr _)
        {
            var screen = device as Touchscreen;
            if (screen == null) return;
            foreach (var t in screen.touches)
            {
                var phase = t.phase.ReadValue();
                if (phase != TouchPhase.Canceled && phase != TouchPhase.Began) continue;
                int id = t.touchId.ReadValue();
                if (phase == TouchPhase.Began) { Known.Remove(id); continue; }   // a system that uses its numbers again
                if (!Known.Add(id)) continue;
                if (Known.Count > 64) { Known.Clear(); Known.Add(id); }
                Losts.Add(new Lost { Touch = id, At = t.position.ReadValue(), Time = Time.unscaledTime });
            }
        }

        /// <summary>True once for each cancelled touch, matched by where the finger was (the panel numbers fingers in its own way).</summary>
        private static bool TakeCancel(Vector2 at)
        {
            float now = Time.unscaledTime;
            Losts.RemoveAll(l => now - l.Time > 0.5f);
            for (int i = 0; i < Losts.Count; i++)
            {
                var u = new Vector2(Losts[i].At.x / Layout.Scale, (Screen.height - Losts[i].At.y) / Layout.Scale);
                if ((u - at).magnitude > 24) continue;
                Losts.RemoveAt(i);
                return true;
            }
            return false;
        }
    }

    /// <summary>The click logic of Kit.Button: Unity's own, but a press that was no tap ends like a cancelled one. Also guards handlers added with `clicked +=`.</summary>
    internal sealed class TapClickable : Clickable
    {
        public TapClickable(Action first) : base(first) { }

        protected override void ProcessUpEvent(EventBase evt, Vector2 localPosition, int pointerId)
        {
            if (Finger.Tap(evt)) base.ProcessUpEvent(evt, localPosition, pointerId);
            else ProcessCancelEvent(evt, pointerId);
        }
    }
}
