using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.SetPieces
{
    /// <summary>
    /// One running set piece (GAME_DESIGN §13.3): a full-screen stage on the shell's modal layer. It is
    /// opened through Shell.OpenModal, so Esc / Back closes it and the speed keys stay blocked while it shows.
    /// A stage can hold several phases in a row (Launch, then Review reveal), each with its own fatigue key.
    ///
    /// Geometry (docs/LAYOUT.md §1.4, §4.10): <see cref="Root"/> covers the whole screen, safe-area insets
    /// included, and clips. Backdrops (gradients, stage art, light) go on <see cref="Back"/>, which bleeds to
    /// the edges. Every text element and control goes on <see cref="Safe"/>, inset by Layout.Insets; lay it
    /// out from <see cref="W"/> x <see cref="H"/> (the safe size in u), never from a fixed 1920 x 1080 frame.
    /// </summary>
    public sealed class SetPieceStage
    {
        public readonly Shell Shell;
        /// <summary>The full-screen surface (bleeds under the safe-area insets, clips). Holds Back and Safe.</summary>
        public readonly VisualElement Root;
        /// <summary>Backdrop layer: fills the whole screen, never interactive. Root[0], so a click on it bubbles to Root.</summary>
        public readonly VisualElement Back;
        /// <summary>Content layer: inset by the safe area. All text, buttons and callouts go here.</summary>
        public readonly VisualElement Safe;
        internal VisualElement Card;

        public string Key { get; private set; }
        /// <summary>True when the fatigue rule picked the short version for the current phase.</summary>
        public bool Short { get; private set; }
        /// <summary>Reduce motion: build the end state and crossfade it in over 1 s.</summary>
        public bool Reduced { get; private set; }
        public bool Alive { get; private set; }
        /// <summary>True once the current phase's timeline has run out (or was skipped).</summary>
        public bool Finished { get; private set; }
        /// <summary>Called on a click (or Skip) before the phase finished: jump to its end state.</summary>
        public Action OnSkip;
        /// <summary>Called by the Skip button (touch) once the phase has finished, for pieces that page on (Expo night).</summary>
        public Action OnAdvance;
        /// <summary>
        /// Asked first on every tap of the stage (not for the Skip button): true = the tap was used, do not skip. For a piece
        /// that waits for the player's own tap (a key to press, cards to turn).
        /// </summary>
        public Func<bool> TapFirst;
        /// <summary>Called once when the stage leaves the screen, however it was closed.</summary>
        public Action OnClosed;
        /// <summary>
        /// Rebuilds the current phase in its end state after the safe size or the size class changed (window resize,
        /// rotation with an asymmetric notch, UI size). The stage clears Back and Safe first. Null: keep the old layout.
        /// Set it in the phase's build; it must not count a view, subscribe events or restart the timeline.
        /// </summary>
        public Action Relayout;

        /// <summary>Safe width / height (u) the current phase was laid out for.</summary>
        public float W { get; private set; }
        public float H { get; private set; }
        public SizeClass Class { get; private set; }
        public bool Compact { get { return Class == SizeClass.Compact; } }
        public bool Regular { get { return Class == SizeClass.Regular; } }
        public bool Wide { get { return Class == SizeClass.Wide; } }
        /// <summary>Width kept clear at the top right of Safe for the touch Skip button (0 with a mouse).</summary>
        public float SkipReserve { get { return Layout.Touch ? 112 : 0; } }

        /// <summary>A tap within this long (seconds) after a phase starts does not skip it (the tap that opened it).</summary>
        public const float TapGuard = 0.4f;

        private int _gen;
        private readonly int _prevSpeed;
        private readonly Game _game = Session.G;
        private float _phaseAt;
        private IVisualElementScheduledItem _relayoutItem;
        private bool _quiet;

        internal SetPieceStage(Shell shell)
        {
            Shell = shell;
            Root = new VisualElement();
            Root.name = "setpiece";
            Root.style.position = Position.Absolute;
            Root.style.left = 0; Root.style.right = 0; Root.style.top = 0; Root.style.bottom = 0;
            Root.style.overflow = Overflow.Hidden;
            Kit.PaintGradient(Root, World.Stage.Top, World.Stage.Bottom);
            Root.style.backgroundColor = World.Stage.Bottom;
            Back = SetPiece.Fill();
            Back.name = "setpiece-back";
            Root.Add(Back);
            Safe = SetPiece.Fill();
            Safe.name = "setpiece-safe";
            Root.Add(Safe);
            ApplyInsets();
            Root.RegisterCallback<ClickEvent>(e =>
            {
                if (Guarded || SetPiece.FromTip(e.target as VisualElement, Root)) return;
                if (TapFirst != null && TapFirst()) return;
                Skip();
            });
            Alive = true;
            _phaseAt = Time.unscaledTime;
            _prevSpeed = Session.Speed > 0 ? Session.Speed : SetPiece.TakeSpeed();
            if (Session.Speed > 0) Session.SetSpeed(0);
            Layout.Changed += OnLayoutChanged;
        }

        /// <summary>True for 400 ms after the stage opened or a phase began: root taps are ignored then (LAYOUT §4.10).</summary>
        public bool Guarded { get { return Time.unscaledTime - _phaseAt < TapGuard; } }

        /// <summary>Starts a phase: counts a view for its key and decides full or short (fatigue rule).</summary>
        public void BeginPhase(string key, int fullViews)
        {
            _gen++;
            Key = key;
            Finished = false;
            OnSkip = null;
            OnAdvance = null;
            TapFirst = null;
            Relayout = null;
            _phaseAt = Time.unscaledTime;
            Measure();
            if (_quiet) return;
            Short = SetPiece.ShouldShorten(key, fullViews);
            Reduced = Tween.ReduceMotion;
            SetPiece.CountView(key);
        }

        /// <summary>Takes the current safe size and class as the ones to lay out for (BeginPhase does this).</summary>
        public void Measure()
        {
            var s = SafeSize;
            W = Mathf.Max(1, s.x);
            H = Mathf.Max(1, s.y);
            Class = Layout.Class;
        }

        /// <summary>Clears both layers (for a new phase on the same stage).</summary>
        public void Clear()
        {
            Back.Clear();
            Safe.Clear();
            Back.style.opacity = 1;
            Safe.style.opacity = 1;
        }

        /// <summary>Runs an action at a time (seconds) into the current phase, unless the phase was skipped or the stage closed.</summary>
        public void At(float seconds, Action a)
        {
            int gen = _gen;
            Root.schedule.Execute(() => { if (Alive && gen == _gen) a(); }).StartingIn((long)(Mathf.Max(0, seconds) * 1000));
        }

        /// <summary>Wraps a callback (a tween's done, a sound) so it only runs while this phase is still live.</summary>
        public Action Guard(Action a)
        {
            int gen = _gen;
            return () => { if (Alive && gen == _gen) a(); };
        }

        /// <summary>Marks the phase's timeline as complete: clicks stop counting as skips.</summary>
        public void Done() { Finished = true; }

        /// <summary>Same as Done (kept for callers written against the first draft of this API).</summary>
        public void Complete() { Finished = true; }

        /// <summary>
        /// Opens a stage synchronously and starts its first phase (fatigue key, full views before the short
        /// version). Unlike SetPiece.Run it does not queue behind an open piece; it stacks on top.
        /// </summary>
        public static SetPieceStage Open(Shell shell, string key, int fullViews = 3)
        {
            var stage = SetPiece.OpenStage(shell);
            stage.BeginPhase(key, fullViews);
            return stage;
        }

        /// <summary>Adds the skip control (see <see cref="SkipControl"/>).</summary>
        public void AddSkipHint() { SkipControl(); }

        /// <summary>
        /// Adds the skip control to Safe and returns it (hide it when the phase is done). Touch: a visible
        /// [Skip ›] ghost button, 44 u, top right inside the safe area; once the phase has finished it calls
        /// OnAdvance. Mouse: the muted "Click to skip" hint, bottom right.
        /// </summary>
        public VisualElement SkipControl()
        {
            if (Layout.Touch)
            {
                var b = Kit.Button("Skip ›", Advance, Kit.BtnKind.Ghost);
                b.name = "setpiece-skip";
                b.style.position = Position.Absolute;
                b.style.right = 0; b.style.top = 0;
                b.style.minWidth = Theme.T.MinTarget;
                // readable over any backdrop (the lab, the spotlight), and it looks like a button
                b.style.backgroundColor = new Color(Theme.Frame.r, Theme.Frame.g, Theme.Frame.b, 0.72f);
                b.style.color = Theme.Text;
                b.RegisterCallback<ClickEvent>(e => e.StopPropagation());
                Safe.Add(b);
                return b;
            }
            var l = SetPiece.SkipHint();
            Safe.Add(l);
            return l;
        }

        /// <summary>The Skip button: skips the running phase, or (once it finished) moves on via OnAdvance.</summary>
        public void Advance()
        {
            if (!Alive) return;
            if (!Finished) Skip();
            else OnAdvance?.Invoke();
        }

        /// <summary>Skips to the end state of the current phase (counts a skip for its fatigue key).</summary>
        public void Skip()
        {
            if (!Alive || Finished) return;
            _gen++;
            Finished = true;
            if (!_quiet) SetPiece.CountSkip(Key);
            var s = OnSkip;
            OnSkip = null;
            s?.Invoke();
        }

        public void Close()
        {
            if (!Alive) return;
            Shell.CloseModal(Card);
        }

        // ---------------------------------------------------------------- geometry

        /// <summary>A point in Safe coordinates expressed in Root (Back) coordinates.</summary>
        public Vector2 ToRoot(Vector2 safePoint)
        {
            var ins = StageInsets;
            return safePoint + new Vector2(ins.x, ins.y);
        }

        /// <summary>
        /// A breathing margin inside the safe area on handheld classes, so kickers, skip and footer buttons never sit
        /// flush against a notch, the rounded corners or the screen edge (Wide keeps today's composed frame).
        /// </summary>
        public static float StageMargin { get { return Layout.Wide ? 0f : Layout.Compact ? 12f : 16f; } }

        /// <summary>Layout.Insets plus the stage margin: where Safe sits inside the full-screen stage.</summary>
        public static Vector4 StageInsets
        {
            get { var i = Layout.Insets; float m = StageMargin; return new Vector4(i.x + m, i.y + m, i.z + m, i.w + m); }
        }

        /// <summary>The size of Safe in u (the safe area less the stage margin).</summary>
        public static Vector2 SafeSize
        {
            get { var s = Layout.Safe; float m = StageMargin; return new Vector2(s.width - 2 * m, s.height - 2 * m); }
        }

        /// <summary>The whole screen in u (what Back covers).</summary>
        public Vector2 Screen { get { return Layout.Canvas; } }

        internal void ApplyInsets()
        {
            var ins = StageInsets;
            Safe.style.left = ins.x; Safe.style.top = ins.y; Safe.style.right = ins.z; Safe.style.bottom = ins.w;
            ins = Layout.Insets;
            if (Card != null)
            {
                // the modal card sits in the shell's SafeRoot: pull it out to the screen edges so backdrops bleed
                Card.style.left = -ins.x; Card.style.top = -ins.y; Card.style.right = -ins.z; Card.style.bottom = -ins.w;
            }
        }

        private void OnLayoutChanged()
        {
            if (!Alive) return;
            ApplyInsets();
            var s = SafeSize;
            bool moved = Layout.Class != Class || Mathf.Abs(s.x - W) > 1f || Mathf.Abs(s.y - H) > 1f;
            if (!moved || Relayout == null) return;
            _relayoutItem?.Pause();
            _relayoutItem = Root.schedule.Execute(RelayoutNow).StartingIn(150);
        }

        /// <summary>Re-lays the current phase out for the new size, in its end state (no view or skip counted).</summary>
        private void RelayoutNow()
        {
            if (!Alive || Relayout == null) return;
            var r = Relayout;
            var key = Key;
            _gen++;
            _quiet = true;
            try
            {
                Clear();
                Measure();
                using (Theme.Use(World.Stage)) r();
                Finished = true;
                if (Key == key && Relayout == null) Relayout = r;
            }
            catch (Exception e) { Debug.LogException(e); }
            finally { _quiet = false; }
        }

        /// <summary>True while RelayoutNow rebuilds a phase: builders skip their timeline and go straight to the end state.</summary>
        public bool Relaying { get { return _quiet; } }

        internal void Detached()
        {
            if (!Alive) return;
            Layout.Changed -= OnLayoutChanged;
            _relayoutItem?.Pause();
            if (!Finished && Key != null) SetPiece.CountSkip(Key);
            Alive = false;
            _gen++;
            // with another piece waiting the clock stays still; that one gives the speed back
            if (_prevSpeed > 0 && Session.Speed == 0 && Session.G == _game) { if (SetPiece.Waiting) SetPiece.KeepSpeed(_prevSpeed); else Session.SetSpeed(_prevSpeed); }
            try { OnClosed?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
            LocalPrefs.Save();
        }
    }

    /// <summary>
    /// Set-piece plumbing (§13.3): a full-screen overlay that pauses the clock, is skippable with a click
    /// or Esc, keeps a per-moment fatigue counter in PlayerPrefs, queues pieces that arrive together and
    /// falls back to a 1 s crossfade under reduce motion. Also small timing helpers that do not depend on
    /// Tween (whose durations are clamped under reduce motion).
    /// </summary>
    public static class SetPiece
    {
        private static SetPieceStage _open;
        private static readonly Queue<Action> Pending = new Queue<Action>();

        public static bool IsOpen { get { return _open != null && _open.Alive; } }

        /// <summary>Another piece opens as soon as this one closes.</summary>
        internal static bool Waiting { get { return Pending.Count > 0; } }
        private static int _keptSpeed;
        internal static void KeepSpeed(int s) { _keptSpeed = s; }
        internal static int TakeSpeed() { int s = _keptSpeed; _keptSpeed = 0; return s; }

        /// <summary>Forgets the pieces that wait for their turn: they belong to a company that is no longer on screen.</summary>
        public static void DropPending() { Pending.Clear(); _keptSpeed = 0; }

        /// <summary>The stage on screen, or null.</summary>
        public static SetPieceStage Current { get { return IsOpen ? _open : null; } }

        /// <summary>
        /// Smoke runs play no set pieces (they wait for clicks), except while the scripted run sets this to
        /// screenshot one. Every stage opened in a smoke run also closes itself after SmokeLife seconds.
        /// </summary>
        public static bool SmokeAllow;
        public const float SmokeLife = 30;
        private static bool Smoke { get { return GameApp.I != null && GameApp.I.SmokeDir != null; } }

        /// <summary>
        /// Opens a stage and runs build on it. Returns false (and does nothing) during a smoke run, so the
        /// caller can fall back to a toast. If a piece is already showing, this one waits its turn.
        /// </summary>
        public static bool Run(Shell shell, Action<SetPieceStage> build)
        {
            if (shell == null || Session.G == null) return false;
            if (Smoke && !SmokeAllow) return false;
            if (IsOpen && Smoke) _open.Close();   // never queue behind a stage in a scripted run
            if (IsOpen) { Pending.Enqueue(() => Run(shell, build)); return true; }

            var stage = OpenStage(shell);
            try { using (Theme.Use(World.Stage)) build(stage); }
            catch (Exception e) { Debug.LogException(e); stage.Close(); }
            return true;
        }

        internal static SetPieceStage OpenStage(Shell shell)
        {
            SetPieceStage stage;
            VisualElement card;
            using (Theme.Use(World.Stage))
            {
                stage = new SetPieceStage(shell);
                card = shell.OpenModal(stage.Root, 10, false);
            }
            stage.Card = card;
            Tween.Cancel(card);
            card.RemoveFromClassList("df-card");
            card.style.position = Position.Absolute;
            card.style.width = StyleKeyword.Auto;
            card.style.overflow = Overflow.Hidden;
            card.style.maxHeight = StyleKeyword.None;
            card.style.paddingLeft = card.style.paddingRight = card.style.paddingTop = card.style.paddingBottom = 0;
            card.style.backgroundColor = World.Stage.Bottom;
            Kit.Radius(card, 0);
            Kit.Border(card, new Color(0, 0, 0, 0), 0);
            card.style.opacity = 1;
            card.style.scale = new Scale(Vector3.one);
            stage.ApplyInsets();   // the card bleeds to the screen edges, Safe is inset again
            card.RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                stage.Detached();
                if (_open == stage) _open = null;
                if (_open == null && Pending.Count == 0) Art.Release("scenes/set_");
                NextLater(shell);
            });
            _open = stage;
            if (Smoke) stage.Root.schedule.Execute(() => stage.Close()).StartingIn((long)(SmokeLife * 1000));
            return stage;
        }

        private static void NextLater(Shell shell)
        {
            if (Pending.Count == 0) return;
            var next = Pending.Dequeue();
            shell.Root.schedule.Execute(() => next()).StartingIn(250);
        }

        // ---------------------------------------------------------------- fatigue (§13.3)

        private static string ViewsKey(string key) { return "df.setpiece." + key + ".views"; }
        private static string SkipsKey(string key) { return "df.setpiece." + key + ".skips"; }

        public static int Views(string key) { return LocalPrefs.GetInt(ViewsKey(key), 0); }
        public static int Skips(string key) { return LocalPrefs.GetInt(SkipsKey(key), 0); }
        // smoke runs always show the full version and leave the player's fatigue counters alone
        public static void CountView(string key) { if (!Smoke) LocalPrefs.SetInt(ViewsKey(key), Views(key) + 1); }
        public static void CountSkip(string key) { if (!Smoke) LocalPrefs.SetInt(SkipsKey(key), Skips(key) + 1); }

        /// <summary>
        /// The fatigue rule: the short version after fullViews viewings (3 for most moments; 1 per venue
        /// for Launch), or once the moment has been skipped more than half the time after 4 views.
        /// </summary>
        public static bool ShouldShorten(string key, int fullViews)
        {
            if (Smoke) return false;
            int v = Views(key), s = Skips(key);
            if (v >= fullViews) return true;
            return v >= 4 && s * 2 > v;
        }

        // ---------------------------------------------------------------- timing helpers (independent of Tween)

        /// <summary>Opacity fade over real seconds, not clamped by reduce motion (the 1 s crossfade).</summary>
        public static void Fade(VisualElement e, float from, float to, float seconds, Action done = null)
        {
            float t0 = Time.unscaledTime;
            e.style.opacity = from;
            IVisualElementScheduledItem item = null;
            item = e.schedule.Execute(() =>
            {
                float k = Mathf.Clamp01((Time.unscaledTime - t0) / Mathf.Max(0.01f, seconds));
                e.style.opacity = Mathf.Lerp(from, to, k);
                if (k >= 1) { item.Pause(); done?.Invoke(); }
            }).Every(16);
        }

        /// <summary>Types text into a label at a steady rate (characters a second).</summary>
        public static void Type(Label l, string text, float cps = 55, Action done = null)
        {
            if (Tween.ReduceMotion) { l.text = text; done?.Invoke(); return; }
            float t0 = Time.unscaledTime;
            l.text = "";
            IVisualElementScheduledItem item = null;
            item = l.schedule.Execute(() =>
            {
                int n = Mathf.Clamp(Mathf.FloorToInt((Time.unscaledTime - t0) * cps), 0, text.Length);
                l.text = text.Substring(0, n);
                if (n >= text.Length) { item.Pause(); done?.Invoke(); }
            }).Every(16);
        }

        // ---------------------------------------------------------------- shared visuals

        public static VisualElement Abs(float left, float top, float width, float height)
        {
            var e = new VisualElement();
            e.style.position = Position.Absolute;
            e.style.left = left; e.style.top = top;
            if (width >= 0) e.style.width = width;
            if (height >= 0) e.style.height = height;
            e.pickingMode = PickingMode.Ignore;
            return e;
        }

        public static VisualElement Fill()
        {
            var e = new VisualElement();
            e.style.position = Position.Absolute;
            e.style.left = 0; e.style.right = 0; e.style.top = 0; e.style.bottom = 0;
            e.pickingMode = PickingMode.Ignore;
            return e;
        }

        public static Color ShellColor(Design d)
        {
            return Theme.Shells[Mathf.Clamp(d != null ? d.ShellColor : 0, 0, Theme.Shells.Length - 1)];
        }

        /// <summary>
        /// The device on the studio turntable (GameApp.I.Preview), square, or a drawn front view of the
        /// same design when the 3D preview is not available. Call RestorePreview when the stage closes.
        /// </summary>
        public static VisualElement DeviceView(Design d, float size, float yaw, bool spin)
        {
            VisualElement view;
            var prev = Preview;
            if (prev != null)
            {
                prev.ShowDesign(d, ShellColor(d));
                prev.Spin = spin;
                prev.SetYaw(yaw);
                view = DevicePreview.View(prev.Target);
            }
            else view = new SetPieceDeviceFront { Design = d };
            view.style.width = size; view.style.height = size;
            view.style.flexShrink = 0;
            view.pickingMode = PickingMode.Ignore;
            return view;
        }

        /// <summary>The live turntable, or null when there is none (compile checks, -noart runs).</summary>
        public static DevicePreview Preview
        {
            get { var p = GameApp.I != null ? GameApp.I.Preview : null; return p != null && p.Target != null ? p : null; }
        }

        /// <summary>Sets the turntable to an angle, then turns it smoothly to face front (or three-quarter).</summary>
        public static void TurnPreview(float fromYaw, float seconds, bool threeQuarter = false)
        {
            var prev = Preview;
            if (prev == null) return;
            prev.Spin = false;
            prev.SetYaw(fromYaw);
            prev.FaceFront(seconds, threeQuarter);
        }

        /// <summary>Puts the turntable back as the other screens expect it: screen on, spinning.</summary>
        public static void RestorePreview()
        {
            var prev = Preview;
            if (prev == null) return;
            if (prev.PoweringOn) prev.SkipPowerOn();
            prev.ScreenPower = 1;
            prev.Spin = true;
        }

        /// <summary>
        /// Where the device's screen sits inside a square DeviceView of the given size, facing front
        /// (camera 7.2 units away, 30° field of view, 1/36 unit per mm, as DevicePreview builds it).
        /// </summary>
        public static Rect ScreenRect(Design d, float size)
        {
            float s = 1f / 36f;
            float viewH = 2f * 7.2f * Mathf.Tan(15f * Mathf.Deg2Rad);
            float px = size / viewH;
            float h = (float)d.H * s;
            float sw = (float)Bench.ScreenWidthMm(d) * s, sh = (float)Bench.ScreenHeightMm(d) * s;
            if (d.Input >= (int)InputKind.Touch)
            {
                // a slab: the glass sits in the middle of the face
                var body = BodyRect(d, size);
                return new Rect(body.center.x - sw * px / 2, body.center.y - sh * px / 2, sw * px, sh * px);
            }
            float zone = (float)Bench.ZoneMm(d.Input) * s;
            float sy = h * 0.5f - 0.12f - sh * 0.5f - (h - zone - sh) * 0.08f;
            float cx = size / 2, cy = size / 2 - (sy - 0.15f) * px;
            return new Rect(cx - sw * px / 2, cy - sh * px / 2, sw * px, sh * px);
        }

        /// <summary>
        /// How far down the turntable's (or a thumbnail's) square frame the device's base sits, 0..1, from the
        /// framing in DevicePreview (FitDistance and Frame). Use it to stand a device on a pedestal.
        /// </summary>
        public static float BaseFraction(Design d)
        {
            if (d == null) return 0.8f;
            const float s = 1f / 36f;
            float hu = ((float)d.H + 7f) * s, half = Mathf.Max(hu * 0.5f / 0.8f, (float)d.W * s * 0.9f) + 0.2f;
            return 0.5f + ((float)d.H * s * 0.5f - 0.06f * hu) / (2f * half);
        }

        /// <summary>The device body's outline inside a square DeviceView of the given size, facing front.</summary>
        public static Rect BodyRect(Design d, float size)
        {
            float s = 1f / 36f;
            float viewH = 2f * 7.2f * Mathf.Tan(15f * Mathf.Deg2Rad);
            float px = size / viewH;
            float w = (float)d.W * s * px, h = (float)d.H * s * px;
            float cy = size / 2 + 0.15f * px;
            return new Rect(size / 2 - w / 2, cy - h / 2, w, h);
        }

        /// <summary>
        /// A soft radial glow behind devices and under spotlights: one cached radial-alpha texture (smooth falloff,
        /// dithered by about one 8-bit step so the 8-bit framebuffer shows no rings), tinted Color x Strength.
        /// It replaces the old 22 concentric discs, whose edges read as bands. The element's box is the glow's extent;
        /// a non-square box gives an elliptical pool.
        /// </summary>
        public sealed class Glow : VisualElement
        {
            private Color _color = Theme.Amber;
            private float _strength = 1;

            public Color Color { get { return _color; } set { _color = value; Redraw(); } }
            /// <summary>0..1: the centre's opacity is about 0.6 x Strength.</summary>
            public float Strength { get { return _strength; } set { _strength = value; Redraw(); } }

            public Glow()
            {
                pickingMode = PickingMode.Ignore;
                style.backgroundImage = new StyleBackground(GlowTexture);
                Redraw();
            }

            /// <summary>Applies Color and Strength (kept as a method: the set pieces animate it like a Drawn).</summary>
            public void Redraw()
            {
                style.unityBackgroundImageTintColor = new Color(_color.r, _color.g, _color.b, Mathf.Clamp01(_strength));
                style.visibility = _strength <= 0.002f ? Visibility.Hidden : Visibility.Visible;
            }
        }

        private static Texture2D _glowTex;

        /// <summary>White with a radial alpha: a(r) = 1 - exp(-0.95 (1 - r)^3), dithered with triangular noise (about ±1 LSB).</summary>
        public static Texture2D GlowTexture
        {
            get
            {
                if (_glowTex != null) return _glowTex;
                const int n = 512;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
                {
                    name = "SetPieceGlow", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave,
                };
                var px = new Color32[n * n];
                var rng = new System.Random(1301);
                float c = (n - 1) / 2f;
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float dx = (x - c) / c, dy = (y - c) / c;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float f = r >= 1 ? 0 : (1 - r) * (1 - r) * (1 - r);
                        float a = 1 - Mathf.Exp(-0.95f * f);
                        float v = a * 255f;
                        if (v > 0.01f) v += (float)(rng.NextDouble() + rng.NextDouble() - 1.0);   // triangular dither, ±1 LSB
                        px[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.Clamp(Mathf.RoundToInt(v), 0, 255));
                    }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                _glowTex = tex;
                return tex;
            }
        }

        /// <summary>A big caps headline used across the set pieces.</summary>
        public static Label Headline(string text, int size = 64, Color? color = null)
        {
            var l = Kit.Display(text, size, color ?? Theme.Text, true);
            l.style.letterSpacing = 2f;
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
            return l;
        }

        /// <summary>
        /// The mouse hint "Click to skip", bottom right (absolute; add it to a stage's Safe).
        /// Prefer <see cref="SetPieceStage.SkipControl"/>, which shows a [Skip ›] button on touch instead.
        /// </summary>
        public static Label SkipHint()
        {
            var l = Kit.Dim("Click to skip", Theme.FsSmall);
            l.name = "setpiece-hint";
            l.style.position = Position.Absolute;
            l.style.right = Theme.Sp(32); l.style.bottom = Theme.Sp(24);
            l.pickingMode = PickingMode.Ignore;
            return l;
        }

        /// <summary>
        /// A font size for a set-piece headline: today's number on Wide, the class token elsewhere
        /// (pass a Theme.Fs* constant; Kit maps it: FsGiant is 48 / 72, FsHuge 32 / 44, FsTitle 20 / 26).
        /// </summary>
        public static int Fs(int wideToday, int token) { return Layout.Wide ? wideToday : token; }

        /// <summary>True when the tap landed on (or inside) an element with a tip on a touch device: the tap opens the tip and does nothing else.</summary>
        public static bool FromTip(VisualElement target, VisualElement stop)
        {
            if (!Layout.Touch) return false;
            for (var e = target; e != null && e != stop; e = e.parent)
            {
                if (e.ClassListContains("df-has-tip")) return true;
                if (e is Button || e.ClassListContains("df-hit")) return false;
            }
            return false;
        }

        /// <summary>
        /// A label centred horizontally at a given top (absolute), in a wrapper that keeps the label as wide as its text
        /// (so it never overlaps the Skip button's text box). reserve keeps that much clear on each side.
        /// </summary>
        public static VisualElement Centered(VisualElement label, float top, float reserve = 0)
        {
            var w = new VisualElement();
            w.pickingMode = PickingMode.Ignore;
            w.style.position = Position.Absolute;
            w.style.left = reserve; w.style.right = reserve; w.style.top = top;
            w.style.alignItems = Align.Center;
            if (label is Label l) l.style.unityTextAlign = TextAnchor.MiddleCenter;
            w.Add(label);
            return w;
        }
    }

    /// <summary>
    /// A beat list on real (unscaled) time: At(seconds, action) schedules, JumpTo(t) fires every beat up to
    /// t at once (for a skip), Stop cancels the rest. Done is true when every beat has fired.
    /// </summary>
    public sealed class Beats
    {
        private sealed class Beat { public float T; public Action A; public bool Fired; }
        private readonly VisualElement _host;
        private readonly List<Beat> _list = new List<Beat>();
        private readonly float _t0;
        private IVisualElementScheduledItem _item;
        private bool _stopped;

        public Beats(VisualElement host)
        {
            _host = host;
            _t0 = Time.unscaledTime;
            _item = host.schedule.Execute(Tick).Every(16);
        }

        public bool Done
        {
            get { foreach (var b in _list) if (!b.Fired) return false; return true; }
        }

        public void At(float seconds, Action a) { _list.Add(new Beat { T = seconds, A = a }); }

        private void Tick()
        {
            if (_stopped) return;
            Run(Time.unscaledTime - _t0);
        }

        private void Run(float upTo)
        {
            for (int i = 0; i < _list.Count; i++)
            {
                var b = _list[i];
                if (b.Fired || b.T > upTo) continue;
                b.Fired = true;
                try { b.A?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
            }
        }

        public void JumpTo(float t) { if (!_stopped) Run(t); }

        public void Stop()
        {
            _stopped = true;
            _item?.Pause();
        }
    }

    /// <summary>A drawn front view of a design (shell, bezel, screen, keypad) for when the 3D turntable is absent.</summary>
    public sealed class SetPieceDeviceFront : Drawn
    {
        public Design Design;
        public float Lit = 1;

        protected override void Draw(Painter2D p, Rect r)
        {
            if (Design == null) return;
            var body = SetPiece.BodyRect(Design, r.width);
            body.position += r.position;
            var shell = SetPiece.ShellColor(Design);
            FillRoundRect(p, new Rect(body.x + 6, body.y + 10, body.width, body.height), body.width * 0.16f, new Color(0, 0, 0, 0.35f));
            FillRoundRect(p, body, body.width * 0.16f, shell);
            StrokeRoundRect(p, body, body.width * 0.16f, new Color(1, 1, 1, 0.18f), 1.5f);
            var scr = SetPiece.ScreenRect(Design, r.width);
            scr.position += r.position;
            FillRoundRect(p, new Rect(scr.x - 3, scr.y - 3, scr.width + 6, scr.height + 6), 4, Theme.Hex(0x0A0C10));
            FillRoundRect(p, scr, 3, Color.Lerp(Theme.Hex(0x10141A), Theme.Hex(0x2A3A5A), Lit));
            if (Design.Input >= (int)InputKind.Touch) return;   // no keys
            float zone = (float)Bench.ZoneMm(Design.Input) / (float)Design.H * body.height;
            float top = body.yMax - zone - 2;
            for (int row = 0; row < 4; row++)
                for (int col = 0; col < 3; col++)
                {
                    float kw = body.width * 0.18f, kh = zone / 6.5f;
                    float x = body.center.x + (col - 1) * body.width * 0.24f - kw / 2;
                    float y = top + zone * 0.12f + row * zone * 0.2f;
                    FillRoundRect(p, new Rect(x, y, kw, kh), kh / 2, new Color(0, 0, 0, 0.28f));
                }
        }
    }
}
