using System;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.UI
{
    /// <summary>What a haptic tap means: a stepper detent, a part snapping in, a refusal, power-on, a rubber stamp.</summary>
    public enum HapticKind { Detent, Snap, Refuse, Power, Stamp }

    /// <summary>
    /// Touch-first helpers (docs/LAYOUT.md §1.5, §5): hit targets, tap and long-press tips, steppers, switches,
    /// icon buttons and haptics. Everything here sizes itself from <see cref="Theme.T"/>.
    /// </summary>
    public static partial class Kit
    {
        // ---------------------------------------------------------------- hit targets

        /// <summary>
        /// Marks a hand-made interactive element (one with a ClickEvent or PointerDown handler) with df-hit so the smoke
        /// runner measures it (R1: at least Layout.MinTarget, 44 u on Compact / Regular / touch). Returns the element.
        /// </summary>
        public static T Hit<T>(T e) where T : VisualElement
        {
            e.AddToClassList("df-hit");
            e.pickingMode = PickingMode.Position;
            return e;
        }

        /// <summary>Makes an element a minimum-size hit target for the current class (min-width / min-height).</summary>
        public static T MinHit<T>(T e) where T : VisualElement
        {
            Hit(e);
            e.style.minWidth = Theme.T.MinTarget;
            e.style.minHeight = Theme.T.MinTarget;
            return e;
        }

        /// <summary>Registers a click (tap) with the click sound, marks the element df-hit, and respects long-press tips.</summary>
        public static T Click<T>(T e, Action onClick) where T : VisualElement
        {
            Hit(e);
            e.RegisterCallback<ClickEvent>(_ => { if (ConsumeSwallow(e)) return; Sfx.Click(); onClick?.Invoke(); });
            return e;
        }

        /// <summary>A square icon button, T.CtlH on a side (44 u on touch classes), with an optional tip.</summary>
        public static VisualElement IconButton(IconKind icon, Action onClick, Func<string> tip = null, Color? color = null, float size = -1)
        {
            float s = size > 0 ? size : Theme.T.CtlH;
            var b = new VisualElement();
            b.AddToClassList("df-iconbtn");
            b.style.width = s; b.style.height = s;
            b.style.flexShrink = 0;
            b.style.alignItems = Align.Center; b.style.justifyContent = Justify.Center;
            Radius(b, Theme.T.RadiusCtl);
            b.Add(new Icon(icon, Theme.T.Icon, color ?? Theme.TextDim));
            Click(b, onClick);
            if (tip != null) Tip(b, tip);
            return b;
        }

        /// <summary>A text-only button with a minimum hit size but no fill (links such as "Open ›").</summary>
        public static VisualElement LinkButton(string text, Action onClick, Color? color = null)
        {
            var b = new VisualElement();
            b.AddToClassList("df-link");
            b.style.flexDirection = FlexDirection.Row;
            b.style.alignItems = Align.Center; b.style.justifyContent = Justify.Center;
            b.style.minHeight = Theme.T.MinTarget; b.style.minWidth = Theme.T.MinTarget;
            b.style.paddingLeft = b.style.paddingRight = Theme.T.GapS + 2;
            b.Add(Display(text, Theme.FsTiny, color ?? Theme.TextDim));
            Click(b, onClick);
            return b;
        }

        // ---------------------------------------------------------------- tips: hover with a mouse, tap / long-press on touch

        private static readonly ConditionalWeakTable<VisualElement, Func<string>> TipTexts = new ConditionalWeakTable<VisualElement, Func<string>>();
        private static VisualElement _tip, _tipCatcher, _tipTarget;
        private static VisualElement _press, _swallow;
        private static Vector2 _pressPos;
        private static bool _pressMoved, _pressLong;
        private static IVisualElementScheduledItem _pressTimer;

        public const long LongPressMs = 450;

        /// <summary>
        /// Explains a target (pillar 2). Mouse: the tip shows on hover. Touch (docs/LAYOUT.md §5.2): a target with no tap
        /// action of its own (a figure, stat, chip) opens the tip on tap; a target that has one (button, row, rail item,
        /// anything with df-hit) opens it on a 450 ms long-press, which then swallows the click. The tip stays until a tap
        /// outside, Back, or another tip. On touch, put tips on whole cards, stat blocks or rows (at least 44 u), not tiny figures.
        /// </summary>
        public static void Tip(VisualElement target, Func<string> text)
        {
            target.AddToClassList("df-has-tip");
            TipTexts.Remove(target);
            TipTexts.Add(target, text);
            target.RegisterCallback<PointerEnterEvent>(e =>
            {
                if (Layout.Touch || e.pointerType != UnityEngine.UIElements.PointerType.mouse) return;
                ShowTip(target, false);
            });
            target.RegisterCallback<PointerLeaveEvent>(e =>
            {
                if (_tipTarget == target && _tipCatcher == null) CloseTip();
                if (_press == target) _pressMoved = true;
            });
            target.RegisterCallback<DetachFromPanelEvent>(e => { if (_tipTarget == target) CloseTip(); if (_press == target) _press = null; });
            target.RegisterCallback<PointerDownEvent>(e =>
            {
                if (!Layout.Touch && e.pointerType == UnityEngine.UIElements.PointerType.mouse) return;
                if (e.button != 0) return;
                _swallow = null;
                _press = target;
                _pressPos = e.position;
                _pressMoved = false;
                _pressLong = false;
                _pressTimer?.Pause();
                _pressTimer = target.schedule.Execute(() =>
                {
                    if (_press != target || _pressMoved || Tutorial.Lesson.Locked) return;   // in the lesson a long press stays a tap
                    _pressLong = true;
                    _swallow = target;
                    Haptic();
                    ShowTip(target, true);
                }).StartingIn(LongPressMs);
            }, TrickleDown.TrickleDown);
            target.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (_press == target && ((Vector2)e.position - _pressPos).sqrMagnitude > 100f) _pressMoved = true;
            }, TrickleDown.TrickleDown);
            target.RegisterCallback<PointerUpEvent>(e =>
            {
                if (_press != target) return;
                _pressTimer?.Pause();
                bool tap = !_pressMoved && !_pressLong;
                _press = null;
                if (tap && !HasOwnAction(target))
                {
                    if (_tipTarget == target) CloseTip(); else ShowTip(target, true);
                }
            }, TrickleDown.TrickleDown);
            target.RegisterCallback<PointerCancelEvent>(e => { if (_press == target) { _pressTimer?.Pause(); _press = null; } });
            target.RegisterCallback<ClickEvent>(e =>
            {
                if (_swallow != target) return;
                _swallow = null;
                e.StopImmediatePropagation();
            }, TrickleDown.TrickleDown);
        }

        /// <summary>A Kit click handler calls this first: true when the click ends a long-press that opened a tip (skip the action).</summary>
        public static bool ConsumeSwallow(VisualElement e)
        {
            if (e == null || _swallow != e) return false;
            _swallow = null;
            return true;
        }

        private static bool HasOwnAction(VisualElement e)
        {
            return e is Button || e.ClassListContains("df-hit") || e.ClassListContains("df-btn") || e.ClassListContains("df-row")
                || e.ClassListContains("df-tab") || e.ClassListContains("df-rail-btn") || e.ClassListContains("df-card--hover");
        }

        /// <summary>True while a tip popover is open.</summary>
        public static bool TipOpen { get { return _tip != null && _tip.panel != null; } }

        /// <summary>Closes the open tip. Returns true if one was open (Back uses this).</summary>
        public static bool CloseTip()
        {
            bool was = _tip != null;
            _tip?.RemoveFromHierarchy();
            _tipCatcher?.RemoveFromHierarchy();
            _tip = null; _tipCatcher = null; _tipTarget = null;
            return was;
        }

        /// <summary>Opens the tip of a target as a touch popover (the smoke runner uses this). False if it has none.</summary>
        public static bool OpenTip(VisualElement target)
        {
            Func<string> f;
            if (target == null || !TipTexts.TryGetValue(target, out f)) return false;
            ShowTip(target, true);
            return TipOpen;
        }

        private static void ShowTip(VisualElement target, bool popover)
        {
            Func<string> f;
            if (Tutorial.Lesson.Locked || !TipTexts.TryGetValue(target, out f)) return;
            var root = target.panel?.visualTree;
            if (root == null) return;
            string t = null;
            try { t = f(); } catch (Exception ex) { Debug.LogException(ex); }
            CloseTip();
            if (string.IsNullOrEmpty(t)) return;

            if (popover)
            {
                // a tap anywhere outside closes it (and does nothing else)
                _tipCatcher = new VisualElement();
                _tipCatcher.name = "tip-catcher";
                _tipCatcher.style.position = Position.Absolute;
                _tipCatcher.style.left = 0; _tipCatcher.style.top = 0; _tipCatcher.style.right = 0; _tipCatcher.style.bottom = 0;
                _tipCatcher.pickingMode = PickingMode.Position;
                _tipCatcher.RegisterCallback<PointerDownEvent>(e => { e.StopPropagation(); CloseTip(); });
                root.Add(_tipCatcher);
            }
            var safe = Layout.Safe;
            float maxW = Mathf.Min(popover ? 360 : 420, safe.width - 2 * Theme.T.Pad);
            var tip = Text(t, popover ? Theme.Fs : Theme.FsSmall);
            if (popover) tip.style.fontSize = Theme.T.Class == SizeClass.Wide ? 15 : Mathf.Max(14, Theme.T.Fs);
            tip.AddToClassList("df-tip");
            tip.name = "tip";
            // the tip lives on the panel's visual tree, outside the document root and so outside Main.uss: style it inline
            tip.style.backgroundColor = Theme.Frame;
            Border(tip, Theme.W.Accent, 2);
            Radius(tip, 14);
            tip.style.paddingLeft = tip.style.paddingRight = popover ? 12 : 12;
            tip.style.paddingTop = tip.style.paddingBottom = popover ? 12 : 10;
            tip.style.color = Theme.Text;
            tip.style.whiteSpace = WhiteSpace.Normal;
            tip.style.maxWidth = maxW;
            tip.style.position = Position.Absolute;
            tip.pickingMode = popover ? PickingMode.Position : PickingMode.Ignore;
            tip.style.left = -10000;   // measured first, placed on the next geometry pass
            if (popover) tip.RegisterCallback<PointerDownEvent>(e => { e.StopPropagation(); CloseTip(); });
            root.Add(tip);
            _tip = tip;
            _tipTarget = target;
            tip.RegisterCallback<GeometryChangedEvent>(_ => PlaceTip(tip, target));
        }

        /// <summary>Under the target, or above it when there is no room; clamped inside the safe area; never over its target.</summary>
        private static void PlaceTip(VisualElement tip, VisualElement target)
        {
            if (tip.panel == null || target.panel == null) return;
            var safe = Layout.Safe;
            var wb = target.worldBound;
            float w = tip.resolvedStyle.width, h = tip.resolvedStyle.height;
            if (float.IsNaN(w) || float.IsNaN(h)) return;
            const float gap = 6;
            float y = wb.yMax + gap;
            if (y + h > safe.yMax) y = wb.yMin - gap - h;
            if (y < safe.yMin)
            {
                // no room above or below: beside the target, whichever side is wider
                y = Mathf.Clamp(wb.center.y - h / 2, safe.yMin, Mathf.Max(safe.yMin, safe.yMax - h));
                float right = safe.xMax - wb.xMax, left = wb.xMin - safe.xMin;
                float x2 = right >= left ? wb.xMax + gap : wb.xMin - gap - w;
                tip.style.left = Mathf.Clamp(x2, safe.xMin, Mathf.Max(safe.xMin, safe.xMax - w));
                tip.style.top = y;
                return;
            }
            float x = Mathf.Clamp(wb.xMin, safe.xMin, Mathf.Max(safe.xMin, safe.xMax - w));
            tip.style.left = x;
            tip.style.top = y;
        }

        // ---------------------------------------------------------------- haptics

        /// <summary>Haptics setting (Settings, touch only). Persisted.</summary>
        public static bool HapticsOn
        {
            get { return PlayerPrefs.GetInt("df_haptics", 1) != 0; }
            set { PlayerPrefs.SetInt("df_haptics", value ? 1 : 0); PlayerPrefs.Save(); }
        }

        /// <summary>
        /// A short tap in the hand, in the phone maker's own feel (View.performHapticFeedback: no permission, and it follows
        /// the system's touch-feedback setting). Android only: iPhones, tablets without a motor and desktops stay silent.
        /// </summary>
        public static void Haptic(HapticKind kind = HapticKind.Snap)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!HapticsOn) return;
            try
            {
                if (_sdk == 0) using (var v = new AndroidJavaClass("android.os.Build$VERSION")) _sdk = v.GetStatic<int>("SDK_INT");
                int constant = HapticConstant(kind, _sdk);
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                {
                    var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                    if (activity == null) return;
                    // views belong to the UI thread; the activity object is released there, after the call
                    activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                    {
                        try
                        {
                            using (activity)
                            using (var window = activity.Call<AndroidJavaObject>("getWindow"))
                            using (var decor = window.Call<AndroidJavaObject>("getDecorView"))
                                decor.Call<bool>("performHapticFeedback", constant);
                        }
                        catch (Exception) { }
                    }));
                }
            }
            catch (Exception) { }
#endif
        }

        /// <summary>android.view.HapticFeedbackConstants for a kind; CONFIRM and REJECT need Android 11 (API 30).</summary>
        public static int HapticConstant(HapticKind kind, int sdk)
        {
            const int longPress = 0, virtualKey = 1, clockTick = 4, confirm = 16, reject = 17;
            switch (kind)
            {
                case HapticKind.Detent: return clockTick;
                case HapticKind.Refuse: return sdk >= 30 ? reject : longPress;
                case HapticKind.Power: return longPress;
                case HapticKind.Stamp: return sdk >= 30 ? confirm : virtualKey;
                default: return virtualKey;
            }
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static int _sdk;
#endif

        // ---------------------------------------------------------------- stepper (§5.5)

        /// <summary>
        /// [−] value [+] for precise values (price, batch, ask, chassis, ...): buttons T.Stepper square (44 u on Compact,
        /// 48 on Regular, 32 on Wide with a mouse). A tap steps by one; holding repeats after 400 ms at 8 a second and at
        /// 20 a second after 1.5 s. Tapping the value opens a numeric field. Optional big-step buttons (bigStep > 0).
        /// </summary>
        public sealed class Stepper : VisualElement
        {
            public float Min, Max, Step, BigStep;
            /// <summary>False when the value is not a number to type (e.g. a list of steps): a tap on it does nothing.</summary>
            public bool Typeable = true;
            private float _value;
            private readonly Func<float, string> _format;
            private readonly Action<float> _onChange;
            private readonly Label _label;
            private readonly VisualElement _valueBox;
            private TextField _field;
            private IVisualElementScheduledItem _repeat;
            private float _holdStart;
            private int _holdDir;
            private float _lastRepeat;

            public float Value { get { return _value; } set { SetValueWithoutNotify(value); } }

            public Stepper(float value, float min, float max, float step, Func<float, string> format, Action<float> onChange, float bigStep = 0, float valueWidth = -1)
            {
                Min = min; Max = max; Step = step; BigStep = bigStep;
                _format = format ?? (v => v.ToString("0.##"));
                _onChange = onChange;
                AddToClassList("df-seg");
                AddToClassList("df-stepper");
                style.flexDirection = FlexDirection.Row;
                style.alignItems = Align.Center;
                style.flexShrink = 0;
                style.backgroundColor = Theme.Well;
                Radius(this, Theme.T.RadiusCtl);
                if (bigStep > 0) Add(Btn("−" + Short(bigStep), -bigStep));
                Add(Btn("−", -step));
                _valueBox = new VisualElement();
                _valueBox.style.minWidth = valueWidth > 0 ? valueWidth : Theme.T.Class == SizeClass.Compact ? 64 : 80;
                _valueBox.style.height = Theme.T.Stepper;
                _valueBox.style.alignItems = Align.Center; _valueBox.style.justifyContent = Justify.Center;
                _valueBox.style.paddingLeft = _valueBox.style.paddingRight = 6;
                _label = Display("", Theme.Fs, Theme.Text, true);
                _label.style.fontSize = Theme.T.FsFigure;
                _label.style.unityTextAlign = TextAnchor.MiddleCenter;
                _valueBox.Add(_label);
                Click(_valueBox, OpenField);
                Add(_valueBox);
                Add(Btn("+", step));
                if (bigStep > 0) Add(Btn("+" + Short(bigStep), bigStep));
                SetValueWithoutNotify(value);
            }

            private static string Short(float v) { return v >= 1000 ? (v / 1000f).ToString("0.#") + "k" : v.ToString("0.##"); }

            public void SetValueWithoutNotify(float v)
            {
                _value = Mathf.Clamp(v, Min, Max);
                _label.text = _format(_value);
            }

            private void Set(float v)
            {
                float old = _value;
                SetValueWithoutNotify(v);
                if (!Mathf.Approximately(old, _value)) { Haptic(HapticKind.Detent); _onChange?.Invoke(_value); }
            }

            private VisualElement Btn(string text, float delta)
            {
                var b = new VisualElement();
                b.AddToClassList("df-hit");
                b.AddToClassList("df-stepper-btn");
                b.style.width = Theme.T.Stepper; b.style.height = Theme.T.Stepper;
                b.style.alignItems = Align.Center; b.style.justifyContent = Justify.Center;
                b.style.flexShrink = 0;
                var l = Display(text, Theme.Fs, Theme.Text, true);
                l.style.fontSize = text.Length > 1 ? Theme.T.FsSmall : Theme.T.FsBig;
                l.pickingMode = PickingMode.Ignore;
                b.Add(l);
                b.RegisterCallback<PointerDownEvent>(e =>
                {
                    if (e.button != 0) return;
                    Sfx.Click();
                    Set(_value + delta);
                    _holdStart = Time.unscaledTime;
                    _lastRepeat = _holdStart + 0.4f;
                    _holdDir = delta > 0 ? 1 : -1;
                    b.CapturePointer(e.pointerId);
                    _repeat?.Pause();
                    _repeat = b.schedule.Execute(() =>
                    {
                        float now = Time.unscaledTime;
                        if (now - _holdStart < 0.4f) return;
                        float rate = now - _holdStart > 1.5f ? 20f : 8f;
                        while (now - _lastRepeat >= 1f / rate) { _lastRepeat += 1f / rate; Set(_value + delta); }
                    }).Every(16);
                });
                b.RegisterCallback<PointerUpEvent>(e => { _repeat?.Pause(); if (b.HasPointerCapture(e.pointerId)) b.ReleasePointer(e.pointerId); });
                b.RegisterCallback<PointerCaptureOutEvent>(e => _repeat?.Pause());
                b.RegisterCallback<DetachFromPanelEvent>(e => _repeat?.Pause());
                return b;
            }

            private void OpenField()
            {
                if (_field != null || !Typeable) return;
                _field = new TextField { value = _value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) };
                _field.AddToClassList("df-field");
                _field.keyboardType = TouchScreenKeyboardType.DecimalPad;
                _field.style.minWidth = _valueBox.resolvedStyle.width;
                _label.style.display = DisplayStyle.None;
                _valueBox.Add(_field);
                _field.schedule.Execute(() => _field?.Focus()).StartingIn(10);
                _field.RegisterCallback<FocusOutEvent>(_ => CommitField());
                _field.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) CommitField(); });
            }

            private void CommitField()
            {
                if (_field == null) return;
                float v;
                string s = _field.value.Replace("$", "").Replace(",", "").Trim();
                float mul = 1;
                if (s.EndsWith("k") || s.EndsWith("K")) { mul = 1000; s = s.Substring(0, s.Length - 1); }
                if (float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v))
                {
                    v *= mul;
                    if (Step > 0) v = Min + Mathf.Round((v - Min) / Step) * Step;
                    Set(v);
                }
                var f = _field;
                _field = null;
                f.RemoveFromHierarchy();
                _label.style.display = DisplayStyle.Flex;
            }
        }

        // ---------------------------------------------------------------- switch and toggle row

        /// <summary>An on/off switch: 52 x 32 visual inside a 44 u hit on touch classes (44 x 24 with a mouse on Wide).</summary>
        public sealed class Switch : VisualElement
        {
            private bool _on;
            private readonly VisualElement _track, _knob;
            private readonly Action<bool> _onChange;
            public bool Value { get { return _on; } set { _on = value; Paint(); } }

            public Switch(bool on, Action<bool> onChange)
            {
                _on = on;
                _onChange = onChange;
                bool big = Theme.T.MinTarget >= 44;
                float tw = big ? 52 : 44, th = big ? 32 : 24;
                AddToClassList("df-hit");
                AddToClassList("df-switch");
                style.width = tw; style.height = big ? 44 : th;
                style.justifyContent = Justify.Center;
                style.flexShrink = 0;
                _track = new VisualElement();
                _track.pickingMode = PickingMode.Ignore;
                _track.style.width = tw; _track.style.height = th;
                Radius(_track, th / 2);
                _knob = new VisualElement();
                _knob.pickingMode = PickingMode.Ignore;
                _knob.style.position = Position.Absolute;
                _knob.style.width = th - 6; _knob.style.height = th - 6; _knob.style.top = 3;
                Radius(_knob, (th - 6) / 2);
                _track.Add(_knob);
                Add(_track);
                Paint();
                RegisterCallback<ClickEvent>(e =>
                {
                    if (ConsumeSwallow(this)) return;
                    e.StopPropagation();
                    Toggle();
                });
            }

            public void Toggle()
            {
                _on = !_on;
                Sfx.Click();
                Haptic();
                Paint();
                _onChange?.Invoke(_on);
            }

            private void Paint()
            {
                float tw = _track.style.width.value.value, th = _track.style.height.value.value;
                _track.style.backgroundColor = _on ? Theme.Lime : Theme.Well;
                _knob.style.backgroundColor = _on ? Theme.Ink : Theme.TextDim;
                _knob.style.left = _on ? tw - th + 3 : 3;
            }
        }

        /// <summary>A settings row: an optional picture and the label on the left, a switch on the right; the whole row (T.RowH tall) toggles it.</summary>
        public static VisualElement ToggleRow(string label, bool value, Action<bool> set, string pic = null)
        {
            var row = new VisualElement();
            row.AddToClassList("df-row");
            row.AddToClassList("df-hit");
            row.style.minHeight = Theme.T.RowH;
            if (pic != null) { var p = Pic(pic, 32); p.style.marginRight = 12; row.Add(p); }
            var l = Text(label);
            l.style.flexShrink = 1;
            row.Add(l);
            row.Add(Spacer());
            var sw = new Switch(value, set);
            row.Add(sw);
            row.RegisterCallback<ClickEvent>(e => { if (ConsumeSwallow(row)) return; sw.Toggle(); });
            return row;
        }
    }
}
