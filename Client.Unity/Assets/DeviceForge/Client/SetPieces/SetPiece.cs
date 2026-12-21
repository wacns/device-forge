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
    /// opened through Shell.OpenModal, so Esc closes it and the speed keys stay blocked while it shows.
    /// A stage can hold several phases in a row (Launch, then Review reveal), each with its own fatigue key.
    /// </summary>
    public sealed class SetPieceStage
    {
        public readonly Shell Shell;
        /// <summary>The full-screen surface. Phases build into it.</summary>
        public readonly VisualElement Root;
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
        /// <summary>Called once when the stage leaves the screen, however it was closed.</summary>
        public Action OnClosed;

        private int _gen;
        private readonly int _prevSpeed;

        internal SetPieceStage(Shell shell)
        {
            Shell = shell;
            Root = new VisualElement();
            Root.style.position = Position.Absolute;
            Root.style.left = 0; Root.style.right = 0; Root.style.top = 0; Root.style.bottom = 0;
            Root.style.overflow = Overflow.Hidden;
            Root.style.backgroundColor = Theme.Hex(0x0B0D10);
            Root.RegisterCallback<ClickEvent>(_ => Skip());
            Alive = true;
            _prevSpeed = Session.Speed;
            if (Session.Speed > 0) Session.SetSpeed(0);
        }

        /// <summary>Starts a phase: counts a view for its key and decides full or short (fatigue rule).</summary>
        public void BeginPhase(string key, int fullViews)
        {
            _gen++;
            Key = key;
            Finished = false;
            OnSkip = null;
            Short = SetPiece.ShouldShorten(key, fullViews);
            Reduced = Tween.ReduceMotion;
            SetPiece.CountView(key);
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

        /// <summary>Adds the "click to skip" hint in the corner.</summary>
        public void AddSkipHint() { Root.Add(SetPiece.SkipHint()); }

        /// <summary>Skips to the end state of the current phase (counts a skip for its fatigue key).</summary>
        public void Skip()
        {
            if (!Alive || Finished) return;
            _gen++;
            Finished = true;
            SetPiece.CountSkip(Key);
            var s = OnSkip;
            OnSkip = null;
            s?.Invoke();
        }

        public void Close()
        {
            if (!Alive) return;
            Shell.CloseModal(Card);
        }

        internal void Detached()
        {
            if (!Alive) return;
            if (!Finished && Key != null) SetPiece.CountSkip(Key);
            Alive = false;
            _gen++;
            if (_prevSpeed > 0 && Session.Speed == 0) Session.SetSpeed(_prevSpeed);
            try { OnClosed?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
            PlayerPrefs.Save();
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
            try { build(stage); }
            catch (Exception e) { Debug.LogException(e); stage.Close(); }
            return true;
        }

        internal static SetPieceStage OpenStage(Shell shell)
        {
            var stage = new SetPieceStage(shell);
            var card = shell.OpenModal(stage.Root, 10, false);
            stage.Card = card;
            Tween.Cancel(card);
            card.RemoveFromClassList("df-card");
            card.style.position = Position.Absolute;
            card.style.left = 0; card.style.right = 0; card.style.top = 0; card.style.bottom = 0;
            card.style.width = StyleKeyword.Auto;
            card.style.maxHeight = StyleKeyword.None;
            card.style.paddingLeft = card.style.paddingRight = card.style.paddingTop = card.style.paddingBottom = 0;
            card.style.backgroundColor = Theme.Hex(0x0B0D10);
            Kit.Radius(card, 0);
            Kit.Border(card, new Color(0, 0, 0, 0), 0);
            card.style.opacity = 1;
            card.style.scale = new Scale(Vector3.one);
            card.RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                stage.Detached();
                if (_open == stage) _open = null;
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

        public static int Views(string key) { return PlayerPrefs.GetInt(ViewsKey(key), 0); }
        public static int Skips(string key) { return PlayerPrefs.GetInt(SkipsKey(key), 0); }
        // smoke runs always show the full version and leave the player's fatigue counters alone
        public static void CountView(string key) { if (!Smoke) PlayerPrefs.SetInt(ViewsKey(key), Views(key) + 1); }
        public static void CountSkip(string key) { if (!Smoke) PlayerPrefs.SetInt(SkipsKey(key), Skips(key) + 1); }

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
            double diag = d.Diagonal * 25.4;
            float sw = (float)(diag * 0.6) * s, sh = (float)(diag * 0.8) * s;
            float zone = (float)Defs.InputZoneMm[Mathf.Clamp(d.Input, 0, 2)] * s;
            float sy = h * 0.5f - 0.12f - sh * 0.5f - (h - zone - sh) * 0.08f;
            float cx = size / 2, cy = size / 2 - (sy - 0.15f) * px;
            return new Rect(cx - sw * px / 2, cy - sh * px / 2, sw * px, sh * px);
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

        /// <summary>A soft radial glow (concentric discs), drawn behind devices and under spotlights.</summary>
        public sealed class Glow : Drawn
        {
            public Color Color = Theme.Amber;
            public float Strength = 1;

            public Glow() { pickingMode = PickingMode.Ignore; }

            protected override void Draw(Painter2D p, Rect r)
            {
                var c = r.center;
                float rad = Mathf.Min(r.width, r.height) / 2;
                const int n = 22;
                for (int i = n; i >= 1; i--)
                {
                    float k = i / (float)n;
                    float a = Strength * 0.055f * (1 - k) * (1 - k) * 2.2f;
                    Circle(p, c, rad * k, new Color(Color.r, Color.g, Color.b, Mathf.Clamp01(a)));
                }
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

        /// <summary>A muted "Click or Esc to skip" hint in the corner, hidden once the phase is done.</summary>
        public static Label SkipHint()
        {
            var l = Kit.Caps("Click to skip  ·  Esc to close", Theme.TextFaint);
            l.style.position = Position.Absolute;
            l.style.right = 32; l.style.bottom = 24;
            l.pickingMode = PickingMode.Ignore;
            return l;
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
            float zone = (float)Defs.InputZoneMm[Mathf.Clamp(Design.Input, 0, 2)] / (float)Design.H * body.height;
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
