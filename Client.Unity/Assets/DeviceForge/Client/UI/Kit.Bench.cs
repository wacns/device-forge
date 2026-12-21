using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.UI
{
    /// <summary>
    /// Bench widgets that other screens may reuse: a critically damped gauge spring (§14.5: stiffness
    /// 220, damping 22), a segmented picker with per-option enable, a tier stepper, colour swatches,
    /// a "Why?" chip and a tooltip that measures itself so it never covers its target.
    /// </summary>
    public static partial class Kit
    {
        // ---------------------------------------------------------------- spring

        /// <summary>A unit-mass spring toward Target. Step it once a frame; read Value.</summary>
        public sealed class BenchSpring
        {
            public float Value, Velocity, Target;
            public float Stiffness = 220, Damping = 22;

            public BenchSpring(float v = 0) { Value = Target = v; }

            public void Snap(float v) { Value = Target = v; Velocity = 0; }

            public bool Settled
            {
                get
                {
                    float eps = 0.0004f * Mathf.Max(1f, Mathf.Abs(Target));
                    return Mathf.Abs(Value - Target) < eps && Mathf.Abs(Velocity) < eps * 10;
                }
            }

            /// <summary>Advances the spring; returns true while it is still moving.</summary>
            public bool Step(float dt)
            {
                if (Settled) { Value = Target; Velocity = 0; return false; }
                if (Tween.ReduceMotion) { Snap(Target); return true; }
                dt = Mathf.Min(dt, 0.05f);
                const float h = 1f / 240f;
                while (dt > 0)
                {
                    float s = Mathf.Min(h, dt);
                    float a = -Stiffness * (Value - Target) - Damping * Velocity;
                    Velocity += a * s;
                    Value += Velocity * s;
                    dt -= s;
                }
                return true;
            }
        }

        // ---------------------------------------------------------------- segmented picker

        /// <summary>Segmented options; unlike Tabs it can be set from code and options can be locked.</summary>
        public sealed class BenchSeg : VisualElement
        {
            private readonly List<Label> _items = new List<Label>();
            private readonly bool[] _enabled;
            public int Selected { get; private set; }
            public Action<int> OnSelect;

            public BenchSeg(string[] names, Action<int> onSelect)
            {
                OnSelect = onSelect;
                _enabled = new bool[names.Length];
                style.flexDirection = FlexDirection.Row;
                style.backgroundColor = Theme.Ink;
                Radius(this, 9);
                Pad(this, 3);
                style.flexShrink = 0;
                for (int i = 0; i < names.Length; i++)
                {
                    int idx = i;
                    _enabled[i] = true;
                    var l = Display(names[i], Theme.FsTiny, Theme.TextDim);
                    l.style.paddingLeft = l.style.paddingRight = 10;
                    l.style.height = 28;
                    l.style.unityTextAlign = TextAnchor.MiddleCenter;
                    l.style.flexGrow = 1;
                    Radius(l, 7);
                    l.RegisterCallback<PointerEnterEvent>(_ => { if (_enabled[idx] && idx != Selected) l.style.backgroundColor = Theme.Raised; });
                    l.RegisterCallback<PointerLeaveEvent>(_ => Paint());
                    l.RegisterCallback<ClickEvent>(_ =>
                    {
                        if (!_enabled[idx] || !enabledInHierarchy || idx == Selected) return;
                        Sfx.Click();
                        Set(idx);
                        OnSelect?.Invoke(idx);
                    });
                    _items.Add(l);
                    Add(l);
                }
                Paint();
            }

            public void Set(int i) { Selected = i; Paint(); }

            public void SetOptionEnabled(int i, bool on) { _enabled[i] = on; Paint(); }

            public Label Item(int i) { return _items[i]; }

            private void Paint()
            {
                for (int i = 0; i < _items.Count; i++)
                {
                    bool sel = i == Selected;
                    _items[i].style.backgroundColor = sel ? Theme.Raised2 : new Color(0, 0, 0, 0);
                    _items[i].style.color = sel ? Theme.Amber : _enabled[i] ? Theme.TextDim : Theme.TextFaint;
                    _items[i].style.opacity = _enabled[i] ? 1 : 0.55f;
                }
            }
        }

        // ---------------------------------------------------------------- stepper

        /// <summary>A compact ‹ value › stepper (tier pickers).</summary>
        public sealed class BenchStepper : VisualElement
        {
            public readonly Label Value;
            public readonly Label Sub;
            private readonly Label _dec, _inc;
            private bool _canDec, _canInc;

            public BenchStepper(Action dec, Action inc)
            {
                style.flexDirection = FlexDirection.Row;
                style.alignItems = Align.Center;
                style.backgroundColor = Theme.Ink;
                Radius(this, 9);
                style.height = 40;
                _dec = Arrow("‹", () => { if (_canDec) dec(); });
                Add(_dec);
                var mid = new VisualElement();
                mid.style.flexGrow = 1;
                mid.style.alignItems = Align.Center;
                mid.style.justifyContent = Justify.Center;
                Value = Display("", Theme.FsTiny + 1, Theme.Text);
                Value.style.unityTextAlign = TextAnchor.MiddleCenter;
                Value.style.whiteSpace = WhiteSpace.NoWrap;
                Sub = Display("", 11, Theme.TextFaint);
                Sub.style.unityTextAlign = TextAnchor.MiddleCenter;
                mid.Add(Value);
                mid.Add(Sub);
                Add(mid);
                _inc = Arrow("›", () => { if (_canInc) inc(); });
                Add(_inc);
            }

            private Label Arrow(string glyph, Action a)
            {
                var l = Display(glyph, 22, Theme.TextDim, true);
                l.style.width = 30;
                l.style.height = 40;
                l.style.unityTextAlign = TextAnchor.MiddleCenter;
                Radius(l, 8);
                l.RegisterCallback<PointerEnterEvent>(_ => { if (l.style.opacity.value > 0.5f) l.style.backgroundColor = Theme.Raised; });
                l.RegisterCallback<PointerLeaveEvent>(_ => l.style.backgroundColor = new Color(0, 0, 0, 0));
                l.RegisterCallback<ClickEvent>(_ => { if (!enabledInHierarchy) return; Sfx.Click(); a(); });
                return l;
            }

            public void Set(string value, string sub, bool canDec, bool canInc)
            {
                Value.text = value;
                Sub.text = sub;
                _canDec = canDec; _canInc = canInc;
                _dec.style.opacity = canDec ? 1 : 0.25f;
                _inc.style.opacity = canInc ? 1 : 0.25f;
                _dec.style.color = canDec ? Theme.Text : Theme.TextFaint;
                _inc.style.color = canInc ? Theme.Amber : Theme.TextFaint;
            }
        }

        // ---------------------------------------------------------------- swatch

        /// <summary>A round colour swatch with a selection ring.</summary>
        public sealed class BenchSwatch : VisualElement
        {
            private readonly VisualElement _dot;

            public BenchSwatch(Color c, float size, Action onClick)
            {
                style.width = style.height = size + 8;
                style.alignItems = Align.Center;
                style.justifyContent = Justify.Center;
                style.flexShrink = 0;
                Radius(this, (size + 8) / 2);
                Border(this, new Color(0, 0, 0, 0), 2);
                _dot = new VisualElement();
                _dot.style.width = _dot.style.height = size;
                Radius(_dot, size / 2);
                _dot.style.backgroundColor = c;
                Border(_dot, new Color(1, 1, 1, 0.14f), 1);
                Add(_dot);
                RegisterCallback<PointerEnterEvent>(_ => _dot.style.scale = new Scale(new Vector3(1.12f, 1.12f, 1)));
                RegisterCallback<PointerLeaveEvent>(_ => _dot.style.scale = new Scale(Vector3.one));
                RegisterCallback<ClickEvent>(_ => { if (!enabledInHierarchy) return; Sfx.Click(); onClick?.Invoke(); });
            }

            public void SetSelected(bool on) { Border(this, on ? Theme.Amber : new Color(0, 0, 0, 0), 2); }
        }

        // ---------------------------------------------------------------- explanations

        /// <summary>A small "Why?" chip that explains the figure next to it on hover.</summary>
        public static VisualElement BenchWhy(Func<string> text)
        {
            var e = new Label("Why?");
            e.style.fontSize = 12;
            e.style.color = Theme.TextDim;
            e.style.paddingLeft = e.style.paddingRight = 8;
            e.style.height = 20;
            e.style.unityTextAlign = TextAnchor.MiddleCenter;
            e.style.marginLeft = e.style.marginRight = e.style.marginTop = e.style.marginBottom = 0;
            Radius(e, 10);
            Border(e, Theme.Hairline, 1);
            Fonts.ApplyDisplay(e);
            e.style.flexShrink = 0;
            e.RegisterCallback<PointerEnterEvent>(_ => { e.style.color = Theme.Amber; Border(e, Theme.AmberDeep, 1); });
            e.RegisterCallback<PointerLeaveEvent>(_ => { e.style.color = Theme.TextDim; Border(e, Theme.Hairline, 1); });
            BenchTip(e, text);
            return e;
        }

        /// <summary>
        /// Like <see cref="Tip"/>, but measures the tip first and puts it below the target, or above it
        /// when there is no room, so a long explanation near the bottom never covers what it explains.
        /// </summary>
        public static void BenchTip(VisualElement target, Func<string> text, float maxWidth = 460)
        {
            Label tip = null;
            target.RegisterCallback<PointerEnterEvent>(e =>
            {
                var root = target.panel?.visualTree;
                if (root == null) return;
                string t = text();
                if (string.IsNullOrEmpty(t)) return;
                tip?.RemoveFromHierarchy();
                var l = Text(t, Theme.FsSmall);
                l.AddToClassList("df-tip");
                l.pickingMode = PickingMode.Ignore;
                l.style.maxWidth = maxWidth;
                l.style.visibility = Visibility.Hidden;
                root.Add(l);
                tip = l;
                l.RegisterCallback<GeometryChangedEvent>(_ => PlaceTip(l, target, root));
            });
            target.RegisterCallback<PointerLeaveEvent>(e => { tip?.RemoveFromHierarchy(); tip = null; });
            target.RegisterCallback<DetachFromPanelEvent>(e => { tip?.RemoveFromHierarchy(); tip = null; });
        }

        private static void PlaceTip(Label l, VisualElement target, VisualElement root)
        {
            var wb = target.worldBound;
            var rb = root.worldBound;
            float w = l.resolvedStyle.width, h = l.resolvedStyle.height;
            if (float.IsNaN(w) || float.IsNaN(h)) return;
            float x = Mathf.Clamp(wb.xMin, 8, Mathf.Max(8, rb.width - w - 8));
            float y = wb.yMax + 6;
            if (y + h > rb.height - 8) y = Mathf.Max(8, wb.yMin - 6 - h);
            l.style.left = x;
            l.style.top = y;
            l.style.visibility = Visibility.Visible;
        }

        /// <summary>Money with cents under $1,000 ("$65.30"), otherwise the game's short form.</summary>
        public static string BenchMoney(double v)
        {
            double a = Math.Abs(v);
            if (a < 1000) return (v < 0 ? "−$" : "$") + a.ToString("0.00");
            return DeviceForge.Core.Game.Money(v);
        }
    }
}
