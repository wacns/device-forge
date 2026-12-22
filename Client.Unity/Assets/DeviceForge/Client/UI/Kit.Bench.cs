using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.UI
{
    /// <summary>
    /// Bench widgets that other screens may reuse: a critically damped gauge spring (§14.5: stiffness
    /// 220, damping 22), a segmented picker with per-option enable, a tier stepper, colour swatches,
    /// a "Why?" chip, a tab bar that can be driven from code (with a badge), drawn tool glyphs, and a
    /// tooltip that measures itself so it never covers its target.
    /// Every interactive widget here is a df-hit and is 44 u on Compact, Regular and any touch run (docs/LAYOUT.md §1.5).
    /// </summary>
    public static partial class Kit
    {
        /// <summary>True when targets must be 44 u (Compact, Regular, or a touch run on Wide).</summary>
        public static bool BenchBig { get { return Theme.T.MinTarget >= 44; } }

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
                bool big = BenchBig;
                AddToClassList("df-seg");
                style.flexDirection = FlexDirection.Row;
                style.backgroundColor = Theme.Ink;
                Radius(this, big ? Theme.T.RadiusCtl : 9);
                Pad(this, big ? 0 : 3);
                style.flexShrink = 0;
                for (int i = 0; i < names.Length; i++)
                {
                    int idx = i;
                    _enabled[i] = true;
                    var l = Display(names[i], big ? Theme.FsSmall : Theme.FsTiny, Theme.TextDim);
                    l.style.paddingLeft = l.style.paddingRight = big ? 6 : 10;
                    l.style.height = big ? Theme.T.CtlH : 28;
                    l.style.minWidth = big ? Theme.T.MinTarget : 0;
                    l.style.unityTextAlign = TextAnchor.MiddleCenter;
                    l.style.whiteSpace = WhiteSpace.NoWrap;
                    l.style.flexGrow = 1;
                    l.style.flexBasis = 0;
                    Radius(l, big ? Theme.T.RadiusCtl : 7);
                    Hit(l);
                    l.RegisterCallback<PointerEnterEvent>(e => { if (e.pointerType == UnityEngine.UIElements.PointerType.mouse && _enabled[idx] && idx != Selected) l.style.backgroundColor = Theme.Raised; });
                    l.RegisterCallback<PointerLeaveEvent>(_ => Paint());
                    l.RegisterCallback<ClickEvent>(_ =>
                    {
                        if (ConsumeSwallow(l)) return;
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

        // ---------------------------------------------------------------- tabs driven from code

        /// <summary>
        /// A tab bar (df-seg / df-tab / df-hit, 44 u on touch classes) that can be selected from code and carries a
        /// count badge per tab. Kit.Tabs cannot do either; the Bench needs both (chip → Specs, red issue → Issues).
        /// </summary>
        public sealed class BenchTabs : VisualElement
        {
            private readonly List<Label> _items = new List<Label>();
            private readonly string[] _names;
            private readonly Action<int> _onSelect;
            public int Selected { get; private set; }

            public BenchTabs(string[] names, int selected, Action<int> onSelect, bool fill = true)
            {
                _names = names;
                _onSelect = onSelect;
                Selected = selected;
                AddToClassList("df-seg");
                AddToClassList("df-tabs");
                style.flexDirection = FlexDirection.Row;
                style.backgroundColor = Theme.Panel;
                style.flexShrink = 0;
                Radius(this, Theme.T.RadiusCtl);
                Pad(this, Theme.T.Class == SizeClass.Wide ? 4 : 0);
                if (!fill) style.alignSelf = Align.FlexStart;
                for (int i = 0; i < names.Length; i++)
                {
                    int idx = i;
                    var l = Display(names[i], Theme.FsSmall, Theme.TextDim);
                    l.AddToClassList("df-tab");
                    Hit(l);
                    l.style.paddingTop = l.style.paddingBottom = StyleKeyword.Null;
                    l.style.paddingLeft = l.style.paddingRight = BenchBig ? 8 : 14;
                    l.style.marginRight = 0;
                    l.style.color = StyleKeyword.Null;
                    l.style.whiteSpace = WhiteSpace.NoWrap;
                    l.style.minWidth = Theme.T.MinTarget;
                    if (BenchBig) l.style.height = Theme.T.CtlH;
                    l.style.unityTextAlign = TextAnchor.MiddleCenter;
                    if (fill) { l.style.flexGrow = 1; l.style.flexShrink = 1; }
                    l.RegisterCallback<ClickEvent>(_ =>
                    {
                        if (ConsumeSwallow(l)) return;
                        if (idx == Selected) return;
                        Sfx.Click();
                        Select(idx, true);
                    });
                    _items.Add(l);
                    Add(l);
                }
                Paint();
            }

            public Label Item(int i) { return _items[i]; }

            public void Select(int i, bool notify)
            {
                Selected = Mathf.Clamp(i, 0, _items.Count - 1);
                Paint();
                if (notify) _onSelect?.Invoke(Selected);
            }

            /// <summary>Puts a count after the tab name ("Issues 2"); null or empty clears it.</summary>
            public void SetBadge(int i, string badge, Color? color = null)
            {
                _items[i].text = string.IsNullOrEmpty(badge) ? _names[i] : _names[i] + " " + badge;
                _items[i].userData = color;
                Paint();
            }

            private void Paint()
            {
                for (int i = 0; i < _items.Count; i++)
                {
                    _items[i].EnableInClassList("df-tab--active", i == Selected);
                    if (i != Selected && _items[i].userData is Color c) _items[i].style.color = c;
                    else _items[i].style.color = StyleKeyword.Null;
                }
            }
        }

        // ---------------------------------------------------------------- stepper

        /// <summary>A compact ‹ value › stepper (tier pickers): arrows are 44 u targets on touch classes.</summary>
        public sealed class BenchStepper : VisualElement
        {
            public readonly Label Value;
            public readonly Label Sub;
            private readonly Label _dec, _inc;
            private bool _canDec, _canInc;

            public BenchStepper(Action dec, Action inc)
            {
                bool big = BenchBig;
                AddToClassList("df-seg");
                style.flexDirection = FlexDirection.Row;
                style.alignItems = Align.Center;
                style.backgroundColor = Theme.Ink;
                Radius(this, 9);
                style.height = big ? 48 : 40;
                _dec = Arrow("‹", () => { if (_canDec) dec(); });
                Add(_dec);
                var mid = new VisualElement();
                mid.style.flexGrow = 1;
                mid.style.flexShrink = 1;
                mid.style.minWidth = 0;
                mid.style.alignItems = Align.Center;
                mid.style.justifyContent = Justify.Center;
                Value = Display("", 14, Theme.Text);
                Value.style.unityTextAlign = TextAnchor.MiddleCenter;
                Value.style.whiteSpace = WhiteSpace.NoWrap;
                Value.style.overflow = Overflow.Hidden;
                Value.style.textOverflow = TextOverflow.Ellipsis;
                Value.AddToClassList("df-ellipsis");
                Sub = Display("", Theme.FsTiny, Theme.TextDim);
                Sub.style.unityTextAlign = TextAnchor.MiddleCenter;
                Sub.style.whiteSpace = WhiteSpace.NoWrap;
                mid.Add(Value);
                mid.Add(Sub);
                Add(mid);
                _inc = Arrow("›", () => { if (_canInc) inc(); });
                Add(_inc);
            }

            private Label Arrow(string glyph, Action a)
            {
                bool big = BenchBig;
                var l = Display(glyph, 22, Theme.TextDim, true);
                l.style.width = big ? 44 : 30;
                l.style.height = big ? 44 : 40;
                l.style.flexShrink = 0;
                l.style.unityTextAlign = TextAnchor.MiddleCenter;
                Radius(l, 8);
                Hit(l);
                l.RegisterCallback<PointerEnterEvent>(e => { if (e.pointerType == UnityEngine.UIElements.PointerType.mouse && l.style.opacity.value > 0.5f) l.style.backgroundColor = Theme.Raised; });
                l.RegisterCallback<PointerLeaveEvent>(_ => l.style.backgroundColor = new Color(0, 0, 0, 0));
                l.RegisterCallback<ClickEvent>(_ => { if (ConsumeSwallow(l)) return; if (!enabledInHierarchy) return; Sfx.Click(); a(); });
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

        /// <summary>A round colour swatch with a selection ring; its hit box is 44 u on touch classes.</summary>
        public sealed class BenchSwatch : VisualElement
        {
            private readonly VisualElement _ring, _dot;

            public BenchSwatch(Color c, float size, Action onClick)
            {
                float ring = size + 8;
                float hit = BenchBig ? Mathf.Max(ring, Theme.T.MinTarget) : ring;
                style.width = style.height = hit;
                style.alignItems = Align.Center;
                style.justifyContent = Justify.Center;
                style.flexShrink = 0;
                _ring = new VisualElement();
                _ring.pickingMode = PickingMode.Ignore;
                _ring.style.width = _ring.style.height = ring;
                _ring.style.alignItems = Align.Center;
                _ring.style.justifyContent = Justify.Center;
                Radius(_ring, ring / 2);
                Border(_ring, new Color(0, 0, 0, 0), 2);
                _dot = new VisualElement();
                _dot.pickingMode = PickingMode.Ignore;
                _dot.style.width = _dot.style.height = size;
                Radius(_dot, size / 2);
                _dot.style.backgroundColor = c;
                Border(_dot, new Color(1, 1, 1, 0.14f), 1);
                _ring.Add(_dot);
                Add(_ring);
                Hit(this);
                RegisterCallback<PointerEnterEvent>(e => { if (e.pointerType == UnityEngine.UIElements.PointerType.mouse) _dot.style.scale = new Scale(new Vector3(1.12f, 1.12f, 1)); });
                RegisterCallback<PointerLeaveEvent>(_ => _dot.style.scale = new Scale(Vector3.one));
                RegisterCallback<ClickEvent>(_ => { if (ConsumeSwallow(this)) return; if (!enabledInHierarchy) return; Sfx.Click(); onClick?.Invoke(); });
            }

            public void SetSelected(bool on) { Border(_ring, on ? Theme.Amber : new Color(0, 0, 0, 0), 2); }
        }

        // ---------------------------------------------------------------- tool glyphs and buttons

        public enum BenchGlyph { Rotate, Remove, Info, Minus, Plus, Caret, More, Front, Done, Undo, Before }

        /// <summary>A small drawn glyph (rotate arrow, cross, info, minus, plus, caret, three dots, front, tick).</summary>
        public sealed class BenchGlyphIcon : Drawn
        {
            public BenchGlyph Kind;
            public Color Color;

            public BenchGlyphIcon(BenchGlyph kind, float size, Color color)
            {
                Kind = kind; Color = color;
                style.width = size; style.height = size; style.flexShrink = 0;
                pickingMode = PickingMode.Ignore;
            }

            protected override void Draw(Painter2D p, Rect r)
            {
                float s = Mathf.Min(r.width, r.height) / 24f;
                var o = new Vector2(r.center.x - 12 * s, r.center.y - 12 * s);
                Vector2 P(float x, float y) { return o + new Vector2(x * s, y * s); }
                p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;
                p.strokeColor = Color; p.lineWidth = 2 * s;
                switch (Kind)
                {
                    case BenchGlyph.Rotate:
                        p.BeginPath(); p.Arc(P(12, 12), 7 * s, -200, 60); p.Stroke();
                        p.fillColor = Color;
                        p.BeginPath(); p.MoveTo(P(15.5f, 18.1f)); p.LineTo(P(19.6f, 14.2f)); p.LineTo(P(20.4f, 20.2f)); p.ClosePath(); p.Fill();
                        break;
                    case BenchGlyph.Remove:
                        Line(p, P(6, 6), P(18, 18), Color, 2 * s); Line(p, P(18, 6), P(6, 18), Color, 2 * s);
                        break;
                    case BenchGlyph.Info:
                        p.BeginPath(); p.Arc(P(12, 12), 8.5f * s, 0, 360); p.Stroke();
                        Line(p, P(12, 11), P(12, 16.5f), Color, 2 * s);
                        Circle(p, P(12, 7.6f), 1.3f * s, Color);
                        break;
                    case BenchGlyph.Minus:
                        Line(p, P(6, 12), P(18, 12), Color, 2.2f * s);
                        break;
                    case BenchGlyph.Plus:
                        Line(p, P(6, 12), P(18, 12), Color, 2.2f * s); Line(p, P(12, 6), P(12, 18), Color, 2.2f * s);
                        break;
                    case BenchGlyph.Caret:
                        p.BeginPath(); p.MoveTo(P(7, 10)); p.LineTo(P(12, 15)); p.LineTo(P(17, 10)); p.Stroke();
                        break;
                    case BenchGlyph.More:
                        Circle(p, P(6, 12), 1.8f * s, Color); Circle(p, P(12, 12), 1.8f * s, Color); Circle(p, P(18, 12), 1.8f * s, Color);
                        break;
                    case BenchGlyph.Front:
                        StrokeRoundRect(p, new Rect(P(8, 4), new Vector2(8 * s, 16 * s)), 2 * s, Color, 2 * s);
                        Line(p, P(10, 7), P(14, 7), Color, 1.6f * s);
                        break;
                    case BenchGlyph.Undo:
                        // a hook back to the left
                        p.BeginPath(); p.MoveTo(P(6, 9)); p.LineTo(P(14, 9)); p.Arc(P(14, 13.5f), 4.5f * s, -90, 90); p.LineTo(P(9, 18)); p.Stroke();
                        p.BeginPath(); p.MoveTo(P(9.5f, 5.5f)); p.LineTo(P(6, 9)); p.LineTo(P(9.5f, 12.5f)); p.Stroke();
                        break;
                    case BenchGlyph.Before:
                        // one phone, half filled: the earlier half and today's
                        StrokeRoundRect(p, new Rect(P(6, 4), new Vector2(12 * s, 16 * s)), 2.5f * s, Color, 2 * s);
                        FillRoundRect(p, new Rect(P(6, 4), new Vector2(6 * s, 16 * s)), 2 * s, Color);
                        break;
                    case BenchGlyph.Done:
                        p.BeginPath(); p.MoveTo(P(6, 12.5f)); p.LineTo(P(10.5f, 17)); p.LineTo(P(18, 7.5f)); p.Stroke();
                        break;
                }
            }
        }

        /// <summary>A Kit button with a drawn glyph before its text (text may be empty: a square icon button).</summary>
        public static Button BenchToolButton(BenchGlyph glyph, string text, Action onClick, BtnKind kind = BtnKind.Normal, bool small = true, Color? glyphColor = null)
        {
            // the button's own text would be drawn across its whole box, under the glyph: put the words in a child
            // label (it inherits the button's font, size and colour) so glyph and words sit side by side
            var b = Button("", onClick, kind, small);
            b.style.flexDirection = FlexDirection.Row;
            b.style.alignItems = Align.Center;
            b.style.justifyContent = Justify.Center;
            b.style.flexShrink = 0;
            var g = new BenchGlyphIcon(glyph, BenchBig ? 18 : 16, glyphColor ?? (kind == BtnKind.Primary ? Theme.Ink : Theme.Text));
            if (!string.IsNullOrEmpty(text)) g.style.marginRight = 6;
            b.Add(g);
            if (!string.IsNullOrEmpty(text))
            {
                var l = new Label(text);
                l.name = "tool-text";
                l.pickingMode = PickingMode.Ignore;
                l.style.marginLeft = l.style.marginRight = l.style.marginTop = l.style.marginBottom = 0;
                l.style.paddingLeft = l.style.paddingRight = l.style.paddingTop = l.style.paddingBottom = 0;
                b.Add(l);
            }
            if (string.IsNullOrEmpty(text))
            {
                b.style.minWidth = BenchBig ? Theme.T.MinTarget : 32;
                b.style.paddingLeft = b.style.paddingRight = 0;
                b.style.justifyContent = Justify.Center;
            }
            return b;
        }

        // ---------------------------------------------------------------- one glow

        /// <summary>
        /// Lights a control up once (a suggestion changed it): an amber outline that swells and fades in 1.6 s. Reduce
        /// motion: a still outline for the same time. It never takes a tap.
        /// </summary>
        public static void BenchGlow(VisualElement e)
        {
            if (e == null) return;
            // a button measures its own text only while it has no children: its outline goes beside it instead
            var host = e is TextElement ? e.parent : e;
            if (host == null) return;
            VisualElement old = null;
            foreach (var c in host.Children()) if (c.name == "bench-glow" && c.userData == e) old = c;
            old?.RemoveFromHierarchy();
            var g = new VisualElement { name = "bench-glow", pickingMode = PickingMode.Ignore, userData = e };
            g.style.position = Position.Absolute;
            if (host == e) g.style.left = g.style.right = g.style.top = g.style.bottom = -2;
            else
            {
                void Fit()
                {
                    var r = e.layout;
                    g.style.left = r.x - host.resolvedStyle.borderLeftWidth - 2; g.style.top = r.y - host.resolvedStyle.borderTopWidth - 2;
                    g.style.width = r.width + 4; g.style.height = r.height + 4;
                }
                Fit();
                EventCallback<GeometryChangedEvent> moved = _ => Fit();
                e.RegisterCallback(moved);
                g.RegisterCallback<DetachFromPanelEvent>(_ => e.UnregisterCallback(moved));
            }
            g.style.backgroundColor = new Color(Theme.Amber.r, Theme.Amber.g, Theme.Amber.b, 0.2f);
            Border(g, Theme.Amber, 2);
            Radius(g, Theme.T.RadiusCtl + 2);
            host.Add(g);
            if (Tween.ReduceMotion) { g.schedule.Execute(() => g.RemoveFromHierarchy()).StartingIn(1600); return; }
            g.style.opacity = 0;
            Tween.To(1.6f, k => g.style.opacity = Mathf.Sin(k * Mathf.PI), Tween.Linear, () => g.RemoveFromHierarchy(), 0, g);
        }

        // ---------------------------------------------------------------- explanations

        /// <summary>
        /// A small "Why?" chip that explains the figure next to it. Mouse on Wide: hover. Touch classes: a 44 u hit box
        /// around the chip; a tap (or long-press) opens the tip popover.
        /// </summary>
        public static VisualElement BenchWhy(Func<string> text)
        {
            var e = new Label("Why?");
            e.style.fontSize = BenchBig ? Theme.T.FsTiny : 12;
            e.style.color = Theme.TextDim;
            e.style.paddingLeft = e.style.paddingRight = 8;
            e.style.height = BenchBig ? 26 : 20;
            e.style.unityTextAlign = TextAnchor.MiddleCenter;
            e.style.marginLeft = e.style.marginRight = e.style.marginTop = e.style.marginBottom = 0;
            Radius(e, BenchBig ? 13 : 10);
            Border(e, Theme.Hairline, 1);
            Fonts.ApplyDisplay(e);
            e.style.flexShrink = 0;
            if (!BenchBig)
            {
                e.RegisterCallback<PointerEnterEvent>(_ => { e.style.color = Theme.Amber; Border(e, Theme.AmberDeep, 1); });
                e.RegisterCallback<PointerLeaveEvent>(_ => { e.style.color = Theme.TextDim; Border(e, Theme.Hairline, 1); });
                BenchTip(e, text);
                return e;
            }
            e.pickingMode = PickingMode.Ignore;
            var hit = new VisualElement();
            hit.style.minWidth = Theme.T.MinTarget; hit.style.minHeight = Theme.T.MinTarget;
            hit.style.alignItems = Align.Center; hit.style.justifyContent = Justify.Center;
            hit.style.flexShrink = 0;
            hit.style.marginTop = hit.style.marginBottom = -9;   // the 44 u box overhangs the 26 u chip; the row keeps its height
            hit.Add(e);
            Tip(hit, text);
            Click(hit, () => OpenTip(hit));
            return hit;
        }

        /// <summary>
        /// A tip on something with no action of its own (a label, figure, card or row). Touch classes: the element
        /// becomes a 44 u df-hit and a tap opens the popover (LAYOUT §5.2). Mouse on Wide: hover, as BenchTip.
        /// </summary>
        public static void BenchTapTip(VisualElement e, Func<string> text)
        {
            if (!BenchBig) { BenchTip(e, text); return; }
            Tip(e, text);
            Click(e, () => OpenTip(e));
            e.style.minHeight = Theme.T.MinTarget;
            e.style.minWidth = Theme.T.MinTarget;
        }

        /// <summary>
        /// Explains a target. Touch runs and touch classes go through <see cref="Tip"/> (tap or long-press, popover).
        /// Mouse on Wide: measures the tip first and puts it below the target, or above it when there is no room, so a
        /// long explanation near the bottom never covers what it explains.
        /// </summary>
        public static void BenchTip(VisualElement target, Func<string> text, float maxWidth = 460)
        {
            if (Layout.Touch || !Layout.Wide) { Tip(target, text); return; }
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
