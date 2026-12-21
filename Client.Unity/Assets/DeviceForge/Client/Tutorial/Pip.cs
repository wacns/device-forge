using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Tutorial
{
    /// <summary>Pip's face: the founder's battered yellow multimeter, with two LCD eyes that blink.</summary>
    public sealed class PipFace : Drawn
    {
        private float _blinkUntil;
        private float _nextBlink;

        public PipFace(float height = 42)
        {
            style.width = height * 0.8f; style.height = height;
            style.flexShrink = 0;
            pickingMode = PickingMode.Ignore;
            _nextBlink = Time.unscaledTime + 1.5f + UnityEngine.Random.value * 2f;
            schedule.Execute(() =>
            {
                float now = Time.unscaledTime;
                if (now >= _nextBlink) { _blinkUntil = now + 0.13f; _nextBlink = now + 2.8f + UnityEngine.Random.value * 3.5f; Redraw(); }
                else if (_blinkUntil > 0 && now > _blinkUntil) { _blinkUntil = 0; Redraw(); }
            }).Every(50);
        }

        public void Blink() { _blinkUntil = Time.unscaledTime + 0.13f; Redraw(); }

        protected override void Draw(Painter2D p, Rect r)
        {
            float s = Mathf.Min(r.width / 24f, r.height / 30f);
            var o = new Vector2(r.x + (r.width - 24 * s) / 2, r.y + (r.height - 30 * s) / 2);
            Rect R(float x, float y, float w, float h) { return new Rect(o.x + x * s, o.y + y * s, w * s, h * s); }
            Vector2 P(float x, float y) { return o + new Vector2(x * s, y * s); }

            FillRoundRect(p, R(1.2f, 2, 22, 28), 4 * s, new Color(0, 0, 0, 0.35f));                   // shadow
            FillRoundRect(p, R(0.5f, 0.5f, 22.5f, 28.5f), 4.2f * s, Theme.Hex(0xA9781F));             // rubber bumper
            FillRoundRect(p, R(2, 2, 19.5f, 25.5f), 3.2f * s, Theme.Hex(0xE6B23A));                   // body
            FillRoundRect(p, R(2.8f, 3, 3, 22), 1.5f * s, new Color(1, 1, 1, 0.28f));                 // key light
            FillRoundRect(p, R(4.5f, 4.5f, 14.5f, 8.5f), 1.4f * s, Theme.Hex(0x2E3A28));              // display bezel
            FillRoundRect(p, R(5.3f, 5.3f, 12.9f, 6.9f), 1f * s, Theme.Hex(0xA9BD92));                // display
            bool blink = _blinkUntil > 0 && Time.unscaledTime < _blinkUntil;
            var eye = Theme.Hex(0x1C2418);
            if (blink)
            {
                Line(p, P(7.6f, 9), P(10.2f, 9), eye, 1.1f * s);
                Line(p, P(13.3f, 9), P(15.9f, 9), eye, 1.1f * s);
            }
            else
            {
                FillRoundRect(p, R(7.6f, 6.6f, 2.6f, 4.2f), 1.1f * s, eye);
                FillRoundRect(p, R(13.3f, 6.6f, 2.6f, 4.2f), 1.1f * s, eye);
                Circle(p, P(8.4f, 7.5f), 0.45f * s, new Color(1, 1, 1, 0.7f));
                Circle(p, P(14.1f, 7.5f), 0.45f * s, new Color(1, 1, 1, 0.7f));
            }
            Line(p, P(17.2f, 5.6f), P(15.6f, 8.2f), new Color(1, 1, 1, 0.35f), 0.5f * s);              // a crack in the glass
            Circle(p, P(11.75f, 19), 4.3f * s, Theme.Hex(0x2A2A2A));                                    // dial
            Circle(p, P(11.75f, 19), 3.2f * s, Theme.Hex(0x3A3A3A));
            Line(p, P(11.75f, 19), P(14, 16.6f), Theme.Hex(0xEDEDED), 1f * s);
            Circle(p, P(7.4f, 25.6f), 1.2f * s, Theme.Hex(0xC23A30));                                  // probe jacks
            Circle(p, P(16.1f, 25.6f), 1.2f * s, Theme.Hex(0x161616));
            FillRoundRect(p, R(-0.4f, 13.5f, 6, 3.2f), 0.6f * s, new Color(0.88f, 0.85f, 0.78f, 0.9f)); // tape
        }
    }

    /// <summary>
    /// Pip, the founder's battered multimeter (GAME_DESIGN §12.3): one-line captions placed next to the
    /// thing they mean, never a wall of text and never in the way. Pip watches the game and points at
    /// the next real action (the Bench, a batch, research, a restock, the first offer...). Each line
    /// can be dismissed and stays dismissed for that company; "Pip: off" is remembered on this device.
    /// Other screens call <see cref="Say"/> for their own lines (the board's fit rules, the price dot).
    /// </summary>
    public static class Pip
    {
        private const string PrefOn = "df.pip.on";

        /// <summary>Pip on or off (PlayerPrefs). Settings can bind a toggle straight to this.</summary>
        public static bool Enabled
        {
            get { return PlayerPrefs.GetInt(PrefOn, 1) == 1; }
            set
            {
                PlayerPrefs.SetInt(PrefOn, value ? 1 : 0);
                PlayerPrefs.Save();
                if (!value) HideBubble(true);
            }
        }

        private sealed class Step
        {
            public string Id;
            public Func<Game, bool> When;
            public Func<VisualElement> Target;
            public string Text;
            public ScreenId? NotOn;        // hidden while this screen is open (its own lines take over)
        }

        private static Shell _shell;
        private static VisualElement _layer, _bubble, _ring, _tail, _close;
        private static Label _text;
        private static PipFace _face;
        private static readonly List<Step> Steps = new List<Step>();
        private static readonly HashSet<string> Shown = new HashSet<string>();

        // what is on screen
        private static VisualElement _target;
        private static string _shownKey;
        private static float _shownAt;

        // the latest Say
        private static VisualElement _sayTarget;
        private static string _sayText;
        private static float _sayVisible;     // seconds the current Say has actually been on screen
        private static float _lastFrame;
        private const float SayLife = 14f;

        private static int _tick;
        private static Step _auto;
        private static ulong _seed;

        private static int _builtGeneration = -1;

        [AppInit(90)]
        private static void Init(Shell shell)
        {
            _shell = shell;
            BuildLayer();
            DefineSteps();
            shell.Root.schedule.Execute(Frame).Every(40);
            Layout.Changed += OnLayoutChanged;
        }

        /// <summary>A new size class or input profile: rebuild the bubble with that class's sizes (text, ✕ hit box).</summary>
        private static void OnLayoutChanged()
        {
            if (_shell == null || _builtGeneration == Layout.Generation) return;
            _layer?.RemoveFromHierarchy();
            _shownKey = null;
            _target = null;
            _hiding = false;
            BuildLayer();
        }

        // ---------------------------------------------------------------- public API

        /// <summary>
        /// Shows a one-line caption next to <paramref name="target"/>. Safe to call every refresh: the same
        /// text only follows its target, a dismissed line stays dismissed (per company), and a line
        /// fades by itself after a while. Does nothing when Pip is off.
        /// </summary>
        public static void Say(VisualElement target, string text)
        {
            if (_shell == null || target == null || string.IsNullOrEmpty(text) || !Enabled) return;
            if (IsDone(SayKey(text))) return;
            if (_sayText == text) { _sayTarget = target; return; }
            _sayText = text;
            _sayTarget = target;
            _sayVisible = 0;
        }

        /// <summary>Hides a caption shown by <see cref="Say"/> (all of them when text is null) without marking it seen.</summary>
        public static void Hide(string text = null)
        {
            if (text != null && text != _sayText) return;
            _sayText = null;
            _sayTarget = null;
        }

        /// <summary>Forgets every dismissed line for the current company, so the guided hour plays again.</summary>
        public static void Replay()
        {
            var g = Session.G;
            if (g == null) return;
            PlayerPrefs.SetInt(Prefix(g.S.Seed) + "gen", PlayerPrefs.GetInt(Prefix(g.S.Seed) + "gen", 0) + 1);
            PlayerPrefs.Save();
            Shown.Clear();
        }

        // ---------------------------------------------------------------- steps of the guided hour

        private static void DefineSteps()
        {
            Steps.Clear();
            Steps.Add(new Step { Id = "bench", NotOn = ScreenId.Bench, Target = () => Rail(ScreenId.Bench),
                Text = "The Pip 1 sketch is on the bench. Let's make it real.",
                When = g => !HasProduct(g) });
            Steps.Add(new Step { Id = "launch", NotOn = ScreenId.Products, Target = () => Rail(ScreenId.Products),
                Text = "It powers on. Now give it a price.",
                When = g => Any(g, p => p.Stage == (int)ProductStage.Ready && !p.LaunchCommitted) });
            Steps.Add(new Step { Id = "order", NotOn = ScreenId.Products, Target = () => Rail(ScreenId.Products),
                Text = "Order a batch while it's on the bench. Too many is worse than too few.",
                When = g => Any(g, p => (p.Stage == (int)ProductStage.Prototyping || p.Stage == (int)ProductStage.Ready) && p.Batches.Count == 0 && p.Stock <= 0) });
            Steps.Add(new Step { Id = "research", NotOn = ScreenId.Research, Target = () => Rail(ScreenId.Research),
                Text = "Research raises the ceiling. You still build to it.",
                When = g => { foreach (var b in g.S.Bays) if (b.Track < 0) return true; return false; } });
            Steps.Add(new Step { Id = "restock", NotOn = ScreenId.Products, Target = () => Rail(ScreenId.Products),
                Text = "Four weeks to arrive. Count backwards.",
                When = g => Any(g, p => p.Stage == (int)ProductStage.OnSale && p.Weekly.Count > 0 && p.Batches.Count == 0 && g.WeeksOfStock(p) < g.LeadTime(10000, false) + 2) });
            Steps.Add(new Step { Id = "review", NotOn = ScreenId.Products, Target = () => Rail(ScreenId.Products),
                Text = "Read why, not just what. The breakdown is free.",
                When = g => Any(g, p => p.Review != null && p.LaunchWeek >= 0 && g.S.Week - p.LaunchWeek <= 3) });
            Steps.Add(new Step { Id = "offer", NotOn = ScreenId.Offers, Target = () => Rail(ScreenId.Offers),
                Text = "Someone wants a deal. They're close; don't get greedy.",
                When = g => g.OpenOffers() > 0 });
            Steps.Add(new Step { Id = "dilemma", Target = () => Named("home-dilemmas") ?? Rail(ScreenId.Home),
                Text = "Every choice here has a price. It's printed on the card.",
                When = g => g.S.Dilemmas.Count > 0 });
            Steps.Add(new Step { Id = "expo", Target = () => Named("home-expo") ?? Rail(ScreenId.Home),
                Text = "Expo season. Only stand holders can win awards.",
                When = g => g.S.ExpoInviteOpen });
            Steps.Add(new Step { Id = "rival", NotOn = ScreenId.Market, Target = () => Rail(ScreenId.Market),
                Text = "Rivals answer launches. Their moves land on the Market board.",
                When = g => AnyRival(g, p => p.LaunchWeek > 0) && HasProduct(g) });
            Steps.Add(new Step { Id = "workshop", NotOn = ScreenId.Company, Target = () => Rail(ScreenId.Company),
                Text = "We've outgrown the garage. The Workshop is for sale.",
                When = g => { string why; return g.S.Facility == 1 && g.CanUpgradeFacility(out why); } });
        }

        private static bool HasProduct(Game g) { foreach (var p in g.S.Products) if (p.Owner < 0) return true; return false; }

        /// <summary>Whether any of the player's own products matches.</summary>
        private static bool Any(Game g, Func<Product, bool> f)
        {
            foreach (var p in g.S.Products) if (p.Owner < 0 && f(p)) return true;
            return false;
        }

        private static bool AnyRival(Game g, Func<Product, bool> f)
        {
            foreach (var p in g.S.Products) if (p.Owner >= 0 && f(p)) return true;
            return false;
        }

        // ---------------------------------------------------------------- persistence (per company seed)

        private static string Prefix(ulong seed) { return "df.pip." + seed + "."; }

        private static string Key(string id)
        {
            var g = Session.G;
            ulong seed = g != null ? g.S.Seed : 0;
            return Prefix(seed) + PlayerPrefs.GetInt(Prefix(seed) + "gen", 0) + "." + id;
        }

        private static string SayKey(string text)
        {
            uint h = 2166136261;
            foreach (char c in text) { h ^= c; h *= 16777619; }
            return "say" + h.ToString("x8");
        }

        // scripted smoke runs replay the same seed: keep their progress in memory, not on this PC
        private static readonly HashSet<string> Ephemeral = new HashSet<string>();
        private static bool Smoke { get { return GameApp.I != null && GameApp.I.SmokeDir != null; } }

        private static bool IsDone(string id)
        {
            return Smoke ? Ephemeral.Contains(Key(id)) : PlayerPrefs.GetInt(Key(id), 0) == 1;
        }

        private static void MarkDone(string id)
        {
            if (Smoke) { Ephemeral.Add(Key(id)); return; }
            PlayerPrefs.SetInt(Key(id), 1);
            PlayerPrefs.Save();
        }

        // ---------------------------------------------------------------- targets

        /// <summary>The rail item for a screen, by name ("rail-Bench"): the Compact rail starts with ⌂ and may scroll.</summary>
        private static VisualElement Rail(ScreenId id)
        {
            var e = _shell.Root.Q("rail-" + id);
            if (e != null) return e;
            var list = _shell.Root.Query(className: "df-rail-btn").ToList();
            int i = (int)id;
            return i >= 0 && i < list.Count ? list[i] : null;
        }

        private static VisualElement Named(string name)
        {
            var e = _shell.Root.Q(name);
            if (e == null || e.panel == null || e.resolvedStyle.display == DisplayStyle.None) return null;
            return Usable(e) ? e : null;
        }

        private static bool Usable(VisualElement e)
        {
            if (e == null || e.panel == null) return false;
            var wb = e.worldBound;
            if (float.IsNaN(wb.width) || wb.width < 2 || wb.height < 2) return false;
            for (var p = e; p != null; p = p.parent)
                if (p.resolvedStyle.display == DisplayStyle.None || p.resolvedStyle.visibility == Visibility.Hidden) return false;
            return true;
        }

        // ---------------------------------------------------------------- the bubble

        private static VisualElement _body;

        /// <summary>
        /// Away from Home, a guided step that points at a rail button shows only the breathing ring on that
        /// button: the bubble (and even Pip's face) would sit over the open screen's title and first column.
        /// The full line shows on Home.
        /// </summary>
        private static void SetRingOnly(bool ringOnly)
        {
            if (_body == null) return;
            var d = ringOnly ? DisplayStyle.None : DisplayStyle.Flex;
            if (_body.style.display != d) _body.style.display = d;
            if (_face != null && _face.style.display != d) _face.style.display = d;
        }

        /// <summary>
        /// The bubble per size class (docs/LAYOUT.md §3.8). Compact: anchored to the bottom left of the instrument area,
        /// at most 320 x 96 u, Fs 14, no tail, a 44 u ✕. Regular: beside its target, 44 u ✕. Wide: today's bubble.
        /// </summary>
        private static void BuildLayer()
        {
            _builtGeneration = Layout.Generation;
            var t = Theme.T;
            bool compact = Layout.Compact;
            bool smallClose = Layout.Wide && !Layout.Touch;

            _layer = new VisualElement();
            _layer.name = "pip-layer";
            _layer.pickingMode = PickingMode.Ignore;
            _layer.style.position = Position.Absolute;
            _layer.style.left = 0; _layer.style.top = 0; _layer.style.right = 0; _layer.style.bottom = 0;

            _ring = new VisualElement();
            _ring.pickingMode = PickingMode.Ignore;
            _ring.style.position = Position.Absolute;
            Kit.Border(_ring, Theme.Amber, 2);
            Kit.Radius(_ring, 12);
            _ring.style.display = DisplayStyle.None;
            _layer.Add(_ring);

            _bubble = new VisualElement();
            _bubble.name = "pip-bubble";
            _bubble.pickingMode = PickingMode.Ignore;
            _bubble.style.position = Position.Absolute;
            _bubble.style.flexDirection = FlexDirection.Row;
            _bubble.style.alignItems = Align.Center;
            _bubble.style.display = DisplayStyle.None;
            if (compact) { _bubble.style.maxWidth = 320; _bubble.style.maxHeight = 96; }

            float faceH = compact ? 36 : 44;
            _face = new PipFace(faceH);
            _bubble.Add(_face);

            var body = new VisualElement();
            _body = body;
            body.pickingMode = PickingMode.Ignore;
            body.style.marginLeft = 8;
            body.style.flexDirection = FlexDirection.Row;
            body.style.alignItems = smallClose ? Align.FlexStart : Align.Center;
            body.style.flexShrink = 1;
            body.style.backgroundColor = Theme.Raised2;
            Kit.Border(body, new Color(1f, 0.69f, 0.18f, 0.45f));
            Kit.Radius(body, t.Radius - 2);
            body.style.paddingLeft = compact ? 10 : 12; body.style.paddingRight = smallClose ? 6 : 2;
            body.style.paddingTop = smallClose ? 8 : 4; body.style.paddingBottom = smallClose ? 9 : 4;
            body.style.maxWidth = compact ? 320 - faceH * 0.8f - 8 : 330 + (smallClose ? 0 : 24);
            if (compact) { body.style.maxHeight = 96; body.style.overflow = Overflow.Hidden; }

            var col = new VisualElement();
            col.pickingMode = PickingMode.Ignore;
            col.style.flexShrink = 1;
            var cap = Kit.Caps("Pip", Theme.Amber);
            cap.pickingMode = PickingMode.Ignore;
            col.Add(cap);
            _text = Kit.Text("", Layout.Wide ? Theme.FsSmall : Theme.Fs, Theme.Text);   // 14 on Compact, 16 Regular, 15 Wide
            _text.pickingMode = PickingMode.Ignore;
            _text.style.marginTop = 2;
            col.Add(_text);
            body.Add(col);

            // the ✕: 44 u on Compact / Regular / touch (a hit box around a small glyph), today's 24 with a mouse on Wide
            float cs = smallClose ? 24 : t.MinTarget;
            _close = new VisualElement();
            _close.name = "pip-close";
            _close.style.width = cs; _close.style.height = cs; _close.style.marginLeft = smallClose ? 6 : 2;
            _close.style.flexShrink = 0;
            _close.style.alignItems = Align.Center; _close.style.justifyContent = Justify.Center;
            Kit.Radius(_close, smallClose ? 6 : t.RadiusCtl);
            var x = new Icon(IconKind.Close, smallClose ? 12 : 16, Theme.TextDim);
            _close.Add(x);
            _close.RegisterCallback<PointerEnterEvent>(_ => { _close.style.backgroundColor = Theme.Raised; x.SetColor(Theme.Text); });
            _close.RegisterCallback<PointerLeaveEvent>(_ => { _close.style.backgroundColor = new Color(0, 0, 0, 0); x.SetColor(Theme.TextDim); });
            Kit.Click(_close, Dismiss);
            Kit.Tip(_close, () => "Got it. (Pip's tips can be switched off in Settings.)");
            body.Add(_close);
            _bubble.Add(body);

            _tail = new VisualElement();
            _tail.pickingMode = PickingMode.Ignore;
            _tail.style.position = Position.Absolute;
            _tail.style.width = 10; _tail.style.height = 10;
            _tail.style.backgroundColor = Theme.Raised2;
            _tail.style.borderLeftWidth = 1; _tail.style.borderBottomWidth = 1;
            _tail.style.borderLeftColor = new Color(1f, 0.69f, 0.18f, 0.45f); _tail.style.borderBottomColor = new Color(1f, 0.69f, 0.18f, 0.45f);
            _tail.style.rotate = new Rotate(new Angle(45, AngleUnit.Degree));
            _bubble.Add(_tail);

            _layer.Add(_bubble);
            _shell.Root.Add(_layer);
        }

        private static void Dismiss()
        {
            if (_shownKey != null) MarkDone(_shownKey);
            if (_shownKey != null && _sayText != null && _shownKey == SayKey(_sayText)) { _sayText = null; _sayTarget = null; }
            HideBubble(false);
        }

        private static bool _hiding;

        private static void HideBubble(bool instant)
        {
            _target = null;
            if (_bubble == null) return;
            bool hidden = _bubble.style.display == DisplayStyle.None;
            if (_shownKey == null && (hidden || (_hiding && !instant))) return;
            _shownKey = null;
            _ring.style.display = DisplayStyle.None;
            if (instant || Tween.ReduceMotion)
            {
                Tween.Cancel(_bubble);
                _hiding = false;
                _bubble.style.display = DisplayStyle.None;
                return;
            }
            _hiding = true;
            Tween.To(0.16f, k => _bubble.style.opacity = 1 - k, Tween.Linear, () =>
            {
                _hiding = false;
                if (_shownKey == null) _bubble.style.display = DisplayStyle.None;
            }, 0, _bubble);
        }

        private static void Show(string key, string text, VisualElement target)
        {
            _target = target;
            if (_shownKey == key) return;
            _shownKey = key;
            _hiding = false;
            _shownAt = Time.unscaledTime;
            _text.text = text;
            _bubble.style.display = DisplayStyle.Flex;
            _ring.style.display = DisplayStyle.Flex;
            _bubble.style.opacity = 0;
            Tween.PopIn(_bubble, 0.34f, 0.05f);
            _face.Blink();
            Sfx.Tick(1.6f);
        }

        // ---------------------------------------------------------------- the watcher

        private static void Frame()
        {
            var g = Session.G;
            if (_shell == null) return;
            if (g == null || !Enabled || g.S.Bankrupt) { HideBubble(true); return; }
            if (g.S.Seed != _seed) { _seed = g.S.Seed; Shown.Clear(); _sayText = null; _sayTarget = null; }

            float now = Time.unscaledTime;
            float dt = Mathf.Clamp(now - _lastFrame, 0, 0.2f);
            _lastFrame = now;

            // a caption another screen asked for wins while its target is on screen; it retires
            // after it has been visible for a while
            if (_sayText != null && _sayVisible > SayLife) { MarkDone(SayKey(_sayText)); _sayText = null; _sayTarget = null; }
            if (_sayText != null && Usable(_sayTarget) && !UnderModal(_sayTarget))
            {
                _sayVisible += dt;
                SetRingOnly(false);
                Show(SayKey(_sayText), _sayText, _sayTarget);
                Place();
                return;
            }

            // the guided steps, evaluated a few times a second
            if (_tick++ % 6 == 0) _auto = PickStep(g);
            if (_auto == null || _shell.ModalOpen) { HideBubble(false); return; }
            var t = _auto.Target();
            if (!Usable(t)) { HideBubble(false); return; }
            SetRingOnly(_shell.Current != ScreenId.Home && t.ClassListContains("df-rail-btn"));
            Show(_auto.Id, _auto.Text, t);
            Place();
        }

        /// <summary>True when a modal or sheet is open and the target is not inside it (the bubble would float over the sheet).</summary>
        private static bool UnderModal(VisualElement target)
        {
            var top = _shell.TopModal;
            if (top == null) return false;
            for (var e = target; e != null; e = e.parent) if (e == top) return false;
            return true;
        }

        private static Step PickStep(Game g)
        {
            // steps that were shown and whose condition has passed are done for good
            foreach (var s in Steps)
            {
                if (!Shown.Contains(s.Id)) continue;
                bool now;
                try { now = s.When(g); } catch { now = false; }
                if (!now) { MarkDone(s.Id); Shown.Remove(s.Id); }
            }
            foreach (var s in Steps)
            {
                if (IsDone(s.Id)) continue;
                bool now;
                try { now = s.When(g); } catch { now = false; }
                if (!now) continue;
                if (s.NotOn.HasValue && _shell.Current == s.NotOn.Value)
                {
                    // Pip pointed there and the player went: that step has done its job
                    if (Shown.Contains(s.Id)) { MarkDone(s.Id); Shown.Remove(s.Id); continue; }
                    return null;
                }
                Shown.Add(s.Id);
                return s;
            }
            return null;
        }

        /// <summary>
        /// Keeps the bubble placed and the ring on its target. Compact: the bubble sits at the bottom left of the instrument
        /// area (above Home's timer chips) and the ring alone marks the target. Regular / Wide: beside the target, right of
        /// it when there is room, else below, above or left. Always inside the safe area.
        /// </summary>
        private static void Place()
        {
            if (_target == null) return;
            var wb = _target.worldBound;
            var tl = _layer.WorldToLocal(new Vector2(wb.xMin, wb.yMin));
            var tr = new Rect(tl.x, tl.y, wb.width, wb.height);
            float bw = _bubble.resolvedStyle.width, bh = _bubble.resolvedStyle.height;
            if (float.IsNaN(bw) || bw < 10) { bw = Layout.Compact ? 320 : 380; bh = 60; }
            var safe = Layout.Safe;
            float m = Layout.Compact ? 4 : 8;
            const float gap = 14;
            float x, y; int side;
            if (Layout.Compact)
            {
                var area = Area();
                x = area.xMin + Theme.T.Pad + 6;   // inside the lab's frame, not across its edge
                y = area.yMax - Theme.T.Pad - 6 - bh;
                side = -1;
            }
            else if (tr.xMax + gap + bw < safe.xMax - m) { x = tr.xMax + gap; y = tr.center.y - bh / 2; side = 0; }
            else if (tr.yMax + gap + bh < safe.yMax - m) { x = tr.center.x - bw / 2; y = tr.yMax + gap; side = 1; }
            else if (tr.yMin - gap - bh > safe.yMin + m) { x = tr.center.x - bw / 2; y = tr.yMin - gap - bh; side = 2; }
            else { x = tr.xMin - gap - bw; y = tr.center.y - bh / 2; side = 3; }
            if (side == 0 && _shell.Current == ScreenId.Home && !_shell.ModalOpen)
            {
                // the upper rail items sit level with the lab's name plate: drop under it (the ring marks the target)
                var plate = _shell.Root.Q("home-plate");
                if (Usable(plate))
                {
                    var pb = plate.worldBound;
                    var pp = _layer.WorldToLocal(pb.position);
                    if (y < pp.y + pb.height + 8 && y + bh > pp.y - 8 && x < pp.x + pb.width) y = pp.y + pb.height + 10;
                }
            }
            x = Mathf.Clamp(x, safe.xMin + m, Mathf.Max(safe.xMin + m, safe.xMax - bw - m));
            y = Mathf.Clamp(y, safe.yMin + m, Mathf.Max(safe.yMin + m, safe.yMax - bh - m));
            float bob = Tween.ReduceMotion || Layout.Compact ? 0 : Mathf.Sin((Time.unscaledTime - _shownAt) * 2.2f) * 1.5f;
            _bubble.style.left = x;
            _bubble.style.top = y + bob;

            // the tail points from the bubble's edge to the target (not on Compact: the bubble is not beside it)
            float faceW = _face.resolvedStyle.width + 8;
            switch (side)
            {
                case 0: _tail.style.left = faceW - 4; _tail.style.top = Mathf.Clamp(tr.center.y - y - 5, 8, bh - 18); break;
                case 1: _tail.style.left = Mathf.Clamp(tr.center.x - x - 5, faceW + 8, bw - 18); _tail.style.top = -4; break;
                case 2: _tail.style.left = Mathf.Clamp(tr.center.x - x - 5, faceW + 8, bw - 18); _tail.style.top = bh - 6; break;
                case 3: _tail.style.left = bw - 6; _tail.style.top = Mathf.Clamp(tr.center.y - y - 5, 8, bh - 18); break;
            }
            _tail.style.display = side == 1 || side == 2 || side == 3 ? DisplayStyle.Flex : DisplayStyle.None;

            // a breathing ring around the thing Pip means; on a rail item it is drawn inside the item's hit box,
            // so it never overlaps the neighbouring items (LAYOUT §3.2)
            bool rail = _target.ClassListContains("df-rail-btn");
            float grow = rail ? -1 : 4;
            _ring.style.left = tr.x - grow; _ring.style.top = tr.y - grow;
            _ring.style.width = tr.width + 2 * grow; _ring.style.height = tr.height + 2 * grow;
            Kit.Radius(_ring, rail ? Theme.T.RadiusCtl : 12);
            float br = Tween.ReduceMotion ? 0.7f : 0.35f + 0.5f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3.2f));
            _ring.style.opacity = br;
        }

        /// <summary>
        /// The instrument area in layer coordinates (Compact anchoring). On Home its bottom is raised above the timer
        /// chips so the bubble never covers them.
        /// </summary>
        private static Rect Area()
        {
            var content = _shell.Content;
            Rect r;
            if (content != null && content.panel != null && content.worldBound.width > 1)
            {
                var wb = content.worldBound;
                var p = _layer.WorldToLocal(wb.position);
                r = new Rect(p.x, p.y, wb.width, wb.height);
            }
            else r = Layout.Safe;
            if (_shell.Current == ScreenId.Home && !_shell.ModalOpen)
            {
                var timers = _shell.Root.Q("home-timers");
                if (Usable(timers))
                {
                    var twb = timers.worldBound;
                    float top = _layer.WorldToLocal(twb.position).y;
                    if (top > r.yMin + 120 && top < r.yMax) r.yMax = top + Theme.T.Pad - 4;
                }
            }
            return r;
        }
    }
}
