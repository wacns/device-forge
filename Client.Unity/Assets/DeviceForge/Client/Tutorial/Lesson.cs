using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.SetPieces;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Tutorial
{
    /// <summary>
    /// The lesson of the first company (docs/VISUAL.md §4): one step at a time, done with the real controls of the real game.
    /// The steps are data (LessonSteps.cs). This is the engine: it finds the target, dims the rest, holds the clock, watches
    /// the game for the step's own result, and moves on. Which step is next is always worked out from the game, so it
    /// survives a restart. It can never trap the player: a target that is missing is looked for again (its screen or sheet is
    /// opened again), and after that Pip offers to do the step himself.
    /// </summary>
    public static class Lesson
    {
        // ---------------------------------------------------------------- what others may read and call

        /// <summary>The lesson is running: hold tips, toasts, news, queued cards and first-time cards.</summary>
        public static bool Active { get { return _running; } }
        /// <summary>Only the lit thing takes input right now (hotkeys must do nothing).</summary>
        public static bool Locked { get { return _running && _ui != null && _ui.Light.Blocking; } }
        /// <summary>The launch and order sheets show only the simple controls (price tags, crates).</summary>
        public static bool Simple { get { return _running; } }
        /// <summary>The step on screen ("set_price"), or "".</summary>
        public static string StepId { get { return _step != null ? _step.Id : ""; } }
        /// <summary>Fires with the new step's id, and with "" at the end.</summary>
        public static event Action<string> StepChanged;
        /// <summary>A lesson was finished on this device (the "With lesson" switch starts off then).</summary>
        public static bool EverFinished { get { return LessonStore.Device("finished"); } }

        /// <summary>The price and the crate the player tapped (0: not chosen). Sheets may write them; the launch sheet reads the price.</summary>
        public static double ChosenPrice { get { return LessonStore.Number("price"); } set { LessonStore.SetNumber("price", value); } }
        public static int ChosenBatch { get { return (int)LessonStore.Number("batch"); } set { LessonStore.SetNumber("batch", value); } }

        /// <summary>The three price tags of the first launch, low to high: about 15% under the advice, the advice, 20% over it, ending in 9.</summary>
        public static double[] PriceTags(Game g, int productId)
        {
            double mid = g.FirstLaunchAdvice(productId).Price;
            double low = EndsInNine(mid * 0.85), high = EndsInNine(mid * 1.2);
            if (low >= mid) low = mid - 10;
            if (high <= mid) high = mid + 10;
            return new[] { low, mid, high };
        }

        private static double EndsInNine(double v) { return Math.Max(9, Math.Round((v + 1) / 10) * 10 - 1); }

        /// <summary>The three crates: half the advice, the advice, half again as many; never more than the cash can carry.</summary>
        public static int[] Crates(Game g, int productId)
        {
            int batch = g.FirstLaunchAdvice(productId).Batch;
            var p = g.ProductById(productId);
            var list = new[] { batch / 2, batch, batch * 3 / 2 };
            for (int i = 0; i < 3; i++)
            {
                int n = Math.Max(Defs.MinBatch, (int)Math.Round(list[i] / 500.0) * 500);
                while (p != null && n > Defs.MinBatch && g.BatchCost(n, p.UnitCost, false) > g.S.Cash) n = Math.Max(Defs.MinBatch, n - 500);
                list[i] = n;
            }
            return list;
        }

        /// <summary>A drawn thing (not an element) can be a target too: give its rect in panel coordinates, or null while it is hidden.</summary>
        public static void DrawnTarget(string name, Func<Rect?> panelRect)
        {
            if (panelRect == null) LessonTargets.Rects.Remove(name); else LessonTargets.Rects[name] = panelRect;
        }

        /// <summary>The owner of a sheet or set piece reports a step as done (only needed when no tap on a named element does it).</summary>
        public static void Complete(string stepId)
        {
            if (_running && _step != null && _step.Id == stepId) _forced = true;
        }

        /// <summary>Android Back and Esc: asks "Skip the lesson?". False when the lesson has nothing on screen (let Back do its normal job).</summary>
        public static bool HandleBack()
        {
            if (!_running || _ui == null || _resting) return false;
            if (_ui.CardName == LessonUi.ConfirmCard) { _ui.CloseCard(); Reenter(); }
            else AskSkip();
            return true;
        }

        /// <summary>Settings, "Play the lesson again": a practice company beside the player's own, which waits untouched.</summary>
        public static void StartPractice(Shell shell)
        {
            Session.StartPractice(new NewGameOptions
            {
                Seed = (ulong)UnityEngine.Random.Range(1000, 99999999), CompanyName = "Practice", Color = 3, Tutorial = true,
                RunId = "practice-" + Guid.NewGuid().ToString("N"),
            });
            shell.Show(ScreenId.Bench);
        }

        /// <summary>Ends the lesson now, as the Skip button does after its question. The missing radio is put in, nothing is lost.</summary>
        public static void SkipNow()
        {
            if (!_running) return;
            _c.Bind(_game);
            if (_c.D != null && !_c.Did(TutorialStep.FillSocket)) _game.PlaceFirstPart(_c.D.Id);
            if (_step != null && _step.Id == "spend_points") _game.PinGoal("");
            _game.SkipTutorial();
            LessonStore.MarkDevice("skipped");   // the three doors into the story are open from now on
            End(false);
        }

        // ---------------------------------------------------------------- state

        private static Shell _shell;
        private static LessonUi _ui;
        private static LessonStep[] _steps;
        private static LessonStep _step, _last;
        private static readonly LessonContext _c = new LessonContext();
        private static Game _game;
        private static bool _waiting, _running, _resting, _shown, _forced, _assist, _fresh, _pausedByGame, _playerPaused;
        private static int _generation = -1, _index, _errors, _holeTaps, _recovered;
        private static float _lastFrame, _lostSince, _ensuredAt, _holdUntil, _touchedAt, _weekAcc, _playAt, _awaySince;
        private static Func<bool> _hold, _appHold;
        private static readonly List<Rect> _rects = new List<Rect>(), _handRects = new List<Rect>(), _showRects = new List<Rect>();
        private static readonly List<LessonTargets.Hit> _hits = new List<LessonTargets.Hit>();

        internal static LessonContext Context { get { return _c; } }
        internal static LessonStep Step { get { return _step; } }
        internal static LessonUi Ui { get { return _ui; } }
        internal static IReadOnlyList<LessonTargets.Hit> Hits { get { return _hits; } }
        /// <summary>The step is up and waits for the player.</summary>
        internal static bool Showing { get { return _running && _shown && !_resting && Time.unscaledTime > _holdUntil; } }
        /// <summary>Another sheet or a set piece has the stage; the lesson waits for it to end.</summary>
        internal static bool Resting { get { return _running && _resting; } }
        /// <summary>The clock of a free wait stands because the player pressed pause.</summary>
        internal static bool PlayerPaused { get { return _playerPaused; } }
        /// <summary>Steps where a target was missing or taps did nothing, so Pip had to offer help (the smoke run reports them).</summary>
        internal static readonly List<string> Problems = new List<string>();

        [AppInit(80)]
        private static void Init(Shell shell)
        {
            _shell = shell;
            _c.Shell = shell;
            _steps = LessonSteps.Build();
            shell.Root.schedule.Execute(Frame).Every(16);

            // the lesson sees every touch before the control does; it never stops one
            var root = shell.Root;
            // A tap is read from the finger itself (down, up at the same place), on its way to the control: a Button runs its
            // action on pointer up and may leave the panel with its sheet, and then no ClickEvent ever comes. What is seen here
            // only moves the hand and the light; a step ends by what the game says.
            root.RegisterCallback<ClickEvent>(e => { if (Time.unscaledTime - _countedAt > 0.3f) Tapped(e.target as VisualElement); }, TrickleDown.TrickleDown);
            root.RegisterCallback<NavigationSubmitEvent>(e => Tapped(e.target as VisualElement), TrickleDown.TrickleDown);
            root.RegisterCallback<PointerDownEvent>(e =>
            {
                if (_pressId == e.pointerId) _pressId = -1;   // its last lift went to a button that held it
                _press = _pressId < 0 ? e.target as VisualElement : null;   // a second finger: no tap
                _pressId = e.pointerId; _pressAt = e.position;
                Finger(true, e.target as VisualElement);
            }, TrickleDown.TrickleDown);
            root.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (e.pointerId == _pressId && ((Vector2)e.position - _pressAt).sqrMagnitude > 100) _press = null;   // a swipe
            }, TrickleDown.TrickleDown);
            root.RegisterCallback<PointerUpEvent>(e =>
            {
                var t = e.pointerId == _pressId ? _press : null;
                _press = null; _pressId = -1;
                if (t != null && ((Vector2)e.position - _pressAt).sqrMagnitude <= 100) { _countedAt = Time.unscaledTime; Tapped(t); }
                Finger(false, null);
            }, TrickleDown.TrickleDown);
            root.RegisterCallback<PointerCancelEvent>(e => { _press = null; _pressId = -1; Finger(false, null); }, TrickleDown.TrickleDown);

            // a button captures the finger, and then neither the lift nor (when it closes its own sheet) the click passes here
            UI.Finger.Pressed += _ => { _countedAt = Time.unscaledTime; Tapped(UI.Finger.PressedElement); };
            UI.Finger.Ended += _ => { if (!UI.Finger.IsDown) Finger(false, null); };

            Flows.Quiet = () => Active;
            Flows.StartPractice = StartPractice;
            Flows.BackFirst = HandleBack;
        }

        private static VisualElement _press;
        private static Vector2 _pressAt;
        private static int _pressId = -1;
        private static float _countedAt = -10;

        private static void Finger(bool down, VisualElement target)
        {
            LessonTargets.FingerDown = down;
            if (!_running || _ui == null) return;
            _touchedAt = Time.unscaledTime;
            _ui.Hand.Finger(down);
            if (down && _shown && target != null && !_ui.Layer.Contains(target)) _holeTaps++;
        }

        private static void Tapped(VisualElement e)
        {
            if (!_running || _step == null) return;
            string inner = null;
            for (; e != null; e = e.parent)
            {
                if (string.IsNullOrEmpty(e.name)) continue;
                _c.Taps.Add(e.name);
                if (inner == null) _c.Last = inner = e.name;
                if (_step.Tapped != null) { string n = e.name; Try(() => _step.Tapped(_c, n)); }
            }
        }

        private static void Try(Action a)
        {
            try { a(); }
            catch (Exception x) { Debug.LogException(x); _errors++; }
        }

        private static bool Test(Func<LessonContext, bool> f, bool otherwise)
        {
            if (f == null) return otherwise;
            try { return f(_c); }
            catch (Exception x) { Debug.LogException(x); _errors++; return false; }
        }

        private static string PassKey(LessonStep s) { return "step." + s.Id; }

        // ---------------------------------------------------------------- every frame

        private static int _crashes;

        /// <summary>A fault in the lesson itself must never leave the screen blocked: let go, and after a few of them end it.</summary>
        private static void Frame()
        {
            try { Tick(); _crashes = 0; }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (_ui != null) _ui.Light.Blocking = false;
                if (++_crashes > 5 && _running) { _crashes = 0; Stop(); }
            }
        }

        private static void Tick()
        {
            if (_shell == null) return;
            float now = Time.unscaledTime, dt = Mathf.Clamp(now - _lastFrame, 0, 0.1f);
            _lastFrame = now;
            if (Session.Hold != _hold || _hold == null)
            {
                // the app's own rule stays; the lesson only adds its own
                _appHold = Session.Hold;
                _hold = () => (_appHold != null && _appHold()) || HoldsClock;
                Session.Hold = _hold;
            }

            var g = Session.G;
            if (g != _game)
            {
                if (_running) Stop();
                _game = g;
                _waiting = g != null && g.TutorialOn && !g.S.Bankrupt && !LessonStore.Has("over");
            }
            if (_waiting && !_shell.ModalOpen) { _waiting = false; Begin(now); }   // not behind the title screen
            if (!_running) return;
            // ended from outside, or the company is gone
            if (g.S.Bankrupt || (!g.TutorialOn && !g.TutorialStepDone(TutorialStep.NextPhone))) { Stop(); return; }

            if (_generation != Layout.Generation) BuildUi();
            else if (_ui.CardStale)
            {
                // the window changed under an open card: it is built again for the new size (the name card keeps what was typed)
                bool asked = _ui.CardName == LessonUi.ConfirmCard;
                _ui.CloseCard();
                if (asked) AskSkip();
            }
            if (_ui.CardName == LessonUi.ConfirmCard)
            {
                _ui.Light.Blocking = true;
                _ui.Light.Dark(true);
                _ui.Tick(dt, true);
                return;
            }
            if (now < _holdUntil) { _ui.Tick(dt, true); return; }   // a stamp or a greeting is playing
            if (_step == null && !Next(now)) { Finish(); return; }
            Run(now, dt);
        }

        /// <summary>The clock belongs to the lesson, except in steps that leave it free.</summary>
        private static bool HoldsClock { get { return _running && (_step == null || _step.Clock != LessonClock.Free); } }

        private static void Begin(float now)
        {
            _running = true;
            _resting = false;
            _errors = 0;
            _step = _last = null;
            LessonTargets.Clear();
            BuildUi();
            LessonStore.Mark("lesson");
            if (Session.Speed != 0) Session.SetSpeed(0);
            bool again = false;
            foreach (var s in _steps) again |= LessonStore.Has(PassKey(s));
            if (!again) return;
            _ui.Light.Blocking = true;
            _ui.Pip.Say("back", "Back again. We were here.", "pip_wave");
            _holdUntil = now + 1.5f;
        }

        private static void BuildUi()
        {
            _generation = Layout.Generation;
            _ui?.Remove();
            _ui = new LessonUi(_shell, AskSkip);
            _ui.Light.Missed = () =>
            {
                _ui.Light.Pulse();
                Sfx.Tick(0.7f);
                if (_shown) _ui.Hand.Again();
            };
            if (_step == null) return;
            _ui.Progress(_index, _steps.Length);
            if (_resting) _ui.Rest(); else Reenter();
        }

        /// <summary>The next step that is not done yet; steps the player already did are passed without a word.</summary>
        private static bool Next(float now)
        {
            for (int i = 0; i < _steps.Length; i++)
            {
                var s = _steps[i];
                if (LessonStore.Has(PassKey(s))) continue;
                _c.Bind(_game);
                _c.Fresh();
                if (!Test(s.When, true)) continue;
                if (Test(s.Done, false))
                {
                    LessonStore.Mark(PassKey(s));
                    if (s.Exit != null) Try(() => s.Exit(_c));
                    continue;
                }
                _index = i;
                Enter(s, now);
                return true;
            }
            return false;
        }

        private static void Enter(LessonStep s, float now)
        {
            // the sheet of the step before is finished with
            if (_last != null && !s.Stay && (_last.On == LessonPlace.Sheet || _last.On == LessonPlace.Either))
                for (int i = 0; i < 4 && _shell.ModalOpen && !SetPiece.IsOpen; i++) _shell.CloseTopModal();   // a sheet may have opened a second one
            _step = s;
            _forced = _assist = _playerPaused = _pausedByGame = _resting = false;
            _recovered = _holeTaps = _errors = 0;
            _weekAcc = 0;
            _lostSince = _touchedAt = _c.Since = now;
            _ensuredAt = _playAt = -10;
            _awaySince = 0;
            LessonTargets.Clear();
            LessonTargets.Free = !s.Lock;
            _ui.Progress(_index, _steps.Length);
            if (s.Enter != null) Try(() => s.Enter(_c));
            Reenter();
            StepChanged?.Invoke(s.Id);
        }

        private static void Reenter()
        {
            _shown = false;
            _fresh = true;
            _ui.Hand.Hide();
            _ui.Pip.Hide();
        }

        private static void Run(float now, float dt)
        {
            var s = _step;
            _c.Bind(_game);
            _c.T = now - _c.Since;
            _c.Idle = now - Mathf.Max(_c.Since, _touchedAt);
            _c.Nudge = !s.Lock && (_c.Idle > 10 || now - _playAt < 8);
            if (_forced || Test(s.Done, false)) { Pass(true); return; }
            if (_errors > 3) { Problem(s, "errors"); Pass(false); return; }

            // is the place of this step on screen?
            bool modal = _shell.ModalOpen, piece = SetPiece.IsOpen, here;
            switch (s.On)
            {
                case LessonPlace.Sheet: here = modal && !piece; break;
                case LessonPlace.Either: here = !piece; break;
                case LessonPlace.Piece: here = piece; break;
                case LessonPlace.Card: here = true; break;
                default: here = !modal; break;
            }
            if (!here && modal)
            {
                // another sheet or a set piece has the stage: step back until it is over
                _lostSince = now;
                if (_resting) return;
                _resting = true;
                _shown = false;
                _hits.Clear();
                _ui.Rest();
                return;
            }
            if (_resting) { _resting = false; _lostSince = now; Reenter(); }
            if (s.Screen.HasValue && s.Lock && !modal && _shell.Current != s.Screen.Value) _shell.Show(s.Screen.Value);
            // a step that leaves the player free, and he walked away from it: show the way back
            bool away = s.Back.HasValue && !modal && _shell.Current != s.Back.Value;
            if (away != _awaySince > 0) { _awaySince = away ? now : 0; _fresh = true; }
            if (!here && s.Ensure != null && now - _ensuredAt > 0.9f)
            {
                _ensuredAt = now;
                Try(() => s.Ensure(_c));
                _c.Bind(_game);
            }

            if (s.On == LessonPlace.Card)
            {
                if (!_ui.CardOpen) Try(() => s.Ensure(_c));
                _ui.Light.Blocking = true;
                _ui.Light.Dark(true);
                _shown = true;
            }
            else if (s.Targets == null)
            {
                _ui.Light.Blocking = s.Lock && _c.T < 40;   // a wait blocks taps, but never for good
                if (s.Show == null) _ui.Light.Dark(false); else Look(s);
                _shown = true;
            }
            else Aim(s, now);
            Clock(s, dt);
            if (_step != s) return;   // the week that passed ended the step

            Speak(s);
            float idle = _c.Idle;
            _ui.Light.Eager = idle > 20;
            if (_hits.Count > 0 && s.Lock && idle > 8 && now - _c.HopAt > 8) { _c.HopAt = now; _ui.Pip.Hop(); _ui.Hand.Again(); }
            // taps on the right thing that change nothing, or a very long wait: offer help as well
            int many = s.Tapped != null ? 24 : 8;   // changing one's mind about a price is not a problem
            if (!_assist && s.Lock && s.Targets != null && (_holeTaps >= many || _c.T > 75)) Assist(s, _holeTaps >= many ? "taps changed nothing" : null);
            if (!_assist && !s.Lock && s.Clock == LessonClock.Stopped && s.Targets != null && idle > 45) Assist(s, null);
            _ui.Tick(dt, s.Lock);
            _fresh = false;
        }

        private static readonly List<Rect> NoRects = new List<Rect>();

        /// <summary>A wait with something to look at: that is lit, without a ring, and takes no touches.</summary>
        private static void Look(LessonStep s)
        {
            _showRects.Clear();
            string[] show = null;
            Try(() => show = s.Show(_c));
            LessonTargets.Hit h;
            if (show != null) foreach (var n in show) if (LessonTargets.Find(_shell, n, out h)) _showRects.Add(_ui.Local(h.World));
            if (_showRects.Count > 0) _ui.Light.Light(NoRects, s.Dim, false, _fresh, _showRects); else _ui.Light.Dark(false);
        }

        /// <summary>Lights the step's targets; recovers when none can be found.</summary>
        private static void Aim(LessonStep s, float now)
        {
            _rects.Clear(); _handRects.Clear(); _showRects.Clear(); _hits.Clear();
            string[] names = null;
            bool away = _awaySince > 0;
            if (away) names = new[] { "rail-" + s.Back.Value }; else Try(() => names = s.Targets(_c));
            if (names == null || names.Length == 0)
            {
                // the step is playing its own show (a flip, a power-on): watch, and block nothing
                _ui.Hand.Hide();
                _ui.Light.Dark(false);
                _ui.Light.Blocking = false;
                _shown = false;
                if (_lostSince <= 0) _lostSince = now;
                if (now - _lostSince > 15 && !_assist) Assist(s, "the show did not end");
                return;
            }
            foreach (var n in names)
            {
                LessonTargets.Hit h;
                if (!LessonTargets.Find(_shell, n, out h)) continue;
                _hits.Add(h);
                _rects.Add(_ui.Local(h.World));
            }
            if (_rects.Count > 0)
            {
                _lostSince = 0;
                if (_assist && _recovered > 0) { _assist = false; _ui.Pip.Help(null, null); }   // it turned up after all
                _recovered = 0;
                _ui.Light.Blocking = s.Lock;
                if (s.Show != null)
                {
                    string[] show = null;
                    Try(() => show = s.Show(_c));
                    LessonTargets.Hit h;
                    if (show != null) foreach (var n in show) if (LessonTargets.Find(_shell, n, out h)) _showRects.Add(_ui.Local(h.World));
                }
                _ui.Light.Light(_rects, s.Dim && !away, true, _fresh || !_shown, _showRects);
                _shown = true;
                string[] hands = names;
                if (s.Hands != null && !away) Try(() => hands = s.Hands(_c));
                foreach (var n in hands)
                {
                    LessonTargets.Hit h;
                    if (!LessonTargets.Find(_shell, n, out h)) continue;
                    var r = _ui.Local(h.World);
                    if (s.HandAt != null) { var at = s.HandAt(h.Name); r = new Rect(r.x + r.width * at.x, r.y + r.height * at.y, 0, 0); }
                    _handRects.Add(r);
                }
                var gesture = s.Gesture == Gesture.Drag && _handRects.Count < 2 ? Gesture.Tap : s.Gesture;   // the goal is not on screen: a tap does it too
                if (!away && s.HandAfterIdle > 0 && now - Mathf.Max(_c.Since, _touchedAt) < s.HandAfterIdle) gesture = Gesture.None;
                if (away) gesture = Gesture.Tap;
                _ui.Hand.Point(s.Id + ":" + string.Join(",", hands), gesture, _handRects);
                return;
            }

            // nothing to point at
            _shown = false;
            _ui.Hand.Hide();
            _ui.Light.Dark(false);
            if (_lostSince <= 0) _lostSince = now;
            float lost = now - _lostSince;
            _ui.Light.Blocking = s.Lock && lost < 2;
            if (!s.Lock) return;
            if (lost > 2 && _recovered == 0)
            {
                // open its place again, from scratch
                _recovered = 1;
                LessonTargets.Clear();
                if (s.On == LessonPlace.Sheet && _shell.ModalOpen && !SetPiece.IsOpen) _shell.CloseTopModal();
                if (s.Screen.HasValue && !_shell.ModalOpen) _shell.Show(s.Screen.Value);
                if (s.Ensure != null && s.On != LessonPlace.Piece) { _ensuredAt = now; Try(() => s.Ensure(_c)); }
            }
            else if (lost > 4 && !_assist) { _recovered = 2; Assist(s, "target not found: " + string.Join(", ", names)); }
        }

        private static void Problem(LessonStep s, string why)
        {
            Problems.Add(s.Id + ": " + why);
            Debug.LogWarning("[Lesson] " + s.Id + ": " + why);
        }

        private static void Speak(LessonStep s)
        {
            string line = s.LineFor(_c), pose = s.PoseFor(_c);
            if (_assist && string.IsNullOrEmpty(line)) { line = s.Line.Length > 0 ? s.Line : "Shall I?"; pose = s.Pose; }   // the help button needs its bubble
            if (_awaySince > 0)
            {
                // the ring and the hand stay; the words come and go, so they do not hide the screen he is looking at
                bool say = _assist || _c.Nudge || Time.unscaledTime - _awaySince < 8;
                line = say ? s.BackLine : "";
                pose = say ? "pip_point" : "";
            }
            _ui.Pip.Say(s.Id, line, pose);
            // a new line takes the button away
            if (s.Leave.Length > 0) _ui.Pip.Help(s.Leave, DoIt);
            else if (_assist) _ui.Pip.Help(s.Act != null ? s.ActLabel : "Next", DoIt);
        }

        /// <summary>Pip offers to do the step himself, with the game's own verb.</summary>
        private static void Assist(LessonStep s, string why)
        {
            _assist = true;
            if (why != null) Problem(s, why);
            Speak(s);
        }

        /// <summary>Does the current step with the game's own verb and moves on, whatever happens.</summary>
        internal static void DoIt()
        {
            var s = _step;
            if (s == null) return;
            _c.Bind(_game);
            if (s.Act != null) Try(() => s.Act(_c));
            Session.Changed();
            if (_step == s) Pass(true);
        }

        private static void Pass(bool done)
        {
            var s = _step;
            float now = Time.unscaledTime;
            _c.Bind(_game);
            LessonStore.Mark(PassKey(s));
            if (s.Exit != null) Try(() => s.Exit(_c));   // also when the step was given up: the game must know it is behind the player
            _last = s;
            _step = null;
            if (done && !s.Quiet && (s.Targets != null || s.On == LessonPlace.Card))
            {
                var holes = _ui.Light.Holes;
                _ui.Stamp(holes.Count > 0 ? holes[s.Gesture == Gesture.Drag ? holes.Count - 1 : 0].center : Layout.Safe.center);
                Sfx.Note(Mathf.Clamp(_index * 8 / _steps.Length, 0, 7));
                Kit.Haptic(HapticKind.Snap);
                _holdUntil = now + (Tween.ReduceMotion ? 0.25f : 0.55f);
            }
            _ui.Progress(_index + 1, _steps.Length);
            _ui.CloseCard();
            _ui.Light.Dark(false);
            _ui.Light.Blocking = s.Lock;    // until the next step is up, half a second at most
            _ui.Hand.Hide();
            _hits.Clear();
            _shown = false;
            Save();
        }

        private static void Save()
        {
            if (!Session.InPractice) Session.Save("auto_latest");
        }

        // ---------------------------------------------------------------- the clock

        private static void Clock(LessonStep s, float dt)
        {
            if (s.Clock == LessonClock.Free) return;
            if (s.Clock == LessonClock.Stopped)
            {
                if (Session.Speed == 0) return;
                Session.SetSpeed(0);
                if (s.Lock || _c.T < 0.5f) return;
                // the player pressed play, but time waits for this step: tell him what is missing
                _playAt = Time.unscaledTime;
                _ui.Pip.Hop();
                _ui.Hand.Again();
                return;
            }
            if (_shell.ModalOpen || SetPiece.IsOpen) return;
            // in a free wait the player may look around, and may pause: only the game's own pauses are lifted
            _playerPaused = !s.Lock && Session.Speed == 0 && !_pausedByGame && _c.Weeks > 0;
            if (_playerPaused) return;
            _pausedByGame = false;
            if (Session.Speed == 0) Session.SetSpeed(1);
            _weekAcc += dt / Mathf.Max(0.05f, s.WeekSeconds);
            if (_weekAcc < 1) return;
            _weekAcc = 0;
            _c.Weeks++;
            Session.Step();                 // events, set pieces and screens react as always
            _pausedByGame = Session.Speed == 0;
            if (!_running || _step != s) return;
            if (s.Lock) _ui.Leaf(Month(_game.S.Week), _c.Weeks);
            _c.Bind(_game);
            if (_c.Weeks >= s.MaxWeeks && !Test(s.Done, false)) Pass(false);
        }

        private static string Month(int week)
        {
            string d = Game.DateString(week);
            int dot = d.LastIndexOf('·');
            if (dot >= 0) d = d.Substring(dot + 1).Trim();
            return d.Length > 3 ? d.Substring(0, 3) : d;
        }

        // ---------------------------------------------------------------- the end

        private static void AskSkip()
        {
            if (!_running || _ui.CardName == LessonUi.ConfirmCard) return;
            _ui.Hand.Hide();
            _ui.Pip.Hide();
            _ui.Ask("people/pip_worried", "Skip the lesson?", "Keep going", Reenter, "Skip", SkipNow);
        }

        private static void Finish()
        {
            LessonStore.MarkDevice("finished");
            if (_game.TutorialOn) _game.FinishTutorial();
            End(true);
        }

        private static void End(bool finished)
        {
            LessonStore.Mark("over");
            LessonStore.Mark(finished ? "finished" : "skipped");
            bool practice = Session.InPractice;
            Stop();
            for (int i = 0; i < 6 && _shell.ModalOpen; i++) _shell.CloseTopModal();
            if (practice) Session.EndPractice(); else Save();
            _shell.Show(ScreenId.Home);
            Session.Changed();
        }

        private static void Stop()
        {
            _running = _resting = _shown = false;
            _step = _last = null;
            _hits.Clear();
            _holdUntil = 0;
            _generation = -1;
            _ui?.Remove();
            _ui = null;
            if (Session.Speed != 0) Session.SetSpeed(0);
            StepChanged?.Invoke("");
        }
    }
}
