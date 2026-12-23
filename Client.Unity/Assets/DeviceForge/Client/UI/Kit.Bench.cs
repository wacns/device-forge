using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace DeviceForge.Client.UI
{
    /// <summary>
    /// Bench widgets that other screens may reuse: a critically damped gauge spring (§14.5: stiffness
    /// 220, damping 22), a picture tab bar that can be driven from code (with a state picture per tab), picture tools,
    /// colour swatches, drawn control glyphs, and a tooltip that measures itself so it never covers its target.
    /// Every interactive widget here is a df-hit and is 44 u on Compact, Regular and any touch run (docs/LAYOUT.md §1.5).
    /// </summary>
    public static partial class Kit
    {
        /// <summary>True when targets must be 44 u (Compact, Regular, or a touch run on Wide).</summary>
        public static bool BenchBig { get { return Theme.T.MinTarget >= 44; } }

        /// <summary>True while a finger, a pen or the mouse button is really down (asked from the device, not from events, which can get lost).</summary>
        public static bool BenchPressing()
        {
            var m = Mouse.current;
            if (m != null && m.leftButton.isPressed) return true;
            var t = Touchscreen.current;
            if (t != null) foreach (var f in t.touches) if (f.press.isPressed) return true;
            var p = Pen.current;
            return p != null && p.tip.isPressed;
        }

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

        // ---------------------------------------------------------------- tabs driven from code

        /// <summary>
        /// The bench's tab bar: a picture and one word per tab. Unlike Kit.PicTabs it can be driven from code and a tab can
        /// carry a small state picture in its corner (something to fix, something new). names: the element name of each tab.
        /// </summary>
        public sealed class BenchTabs : VisualElement
        {
            private readonly List<VisualElement> _items = new List<VisualElement>();
            private readonly List<Picture> _badges = new List<Picture>();
            private readonly Action<int> _onSelect;
            public int Selected { get; private set; }

            public BenchTabs(IList<PicTab> tabs, IList<string> names, int selected, Action<int> onSelect)
            {
                _onSelect = onSelect;
                Selected = selected;
                bool stacked = Layout.Compact;
                AddToClassList("df-seg");
                AddToClassList("df-tabs");
                style.flexDirection = FlexDirection.Row;
                style.flexShrink = 0;
                style.backgroundColor = Theme.Well;
                Radius(this, Theme.T.RadiusCtl);
                Pad(this, 2);
                for (int i = 0; i < tabs.Count; i++)
                {
                    int idx = i;
                    var b = new VisualElement { name = names[i] };
                    b.AddToClassList("df-pictab");
                    b.style.flexGrow = 1; b.style.flexBasis = 0;
                    b.style.minWidth = 44;
                    b.style.height = stacked ? 46 : 44;
                    b.style.flexDirection = stacked ? FlexDirection.Column : FlexDirection.Row;
                    b.style.alignItems = Align.Center;
                    b.style.justifyContent = Justify.Center;
                    Radius(b, Theme.T.RadiusCtl - 2);
                    var art = new VisualElement { pickingMode = PickingMode.Ignore };
                    art.style.flexShrink = 0;
                    art.Add(Pic(tabs[i].Key, 26));
                    var badge = Pic(null, 16);
                    badge.style.position = Position.Absolute;
                    badge.style.right = -8; badge.style.top = -2;
                    badge.style.display = DisplayStyle.None;
                    art.Add(badge);
                    b.Add(art);
                    var l = Display(tabs[i].Label, stacked ? Theme.FsTiny : Theme.FsSmall);
                    l.style.color = StyleKeyword.Null;   // .df-pictab owns it
                    l.style.whiteSpace = WhiteSpace.NoWrap;
                    if (!stacked) l.style.marginLeft = 6;
                    l.pickingMode = PickingMode.Ignore;
                    b.Add(l);
                    Click(b, () => { if (idx != Selected) Select(idx, true); });
                    _items.Add(b);
                    _badges.Add(badge);
                    Add(b);
                }
                Paint();
            }

            public VisualElement Item(int i) { return _items[i]; }

            public void Select(int i, bool notify)
            {
                Selected = Mathf.Clamp(i, 0, _items.Count - 1);
                Paint();
                if (notify) _onSelect?.Invoke(Selected);
            }

            /// <summary>A small picture in the tab's corner ("icons/state_bad"), or null for none.</summary>
            public void SetBadge(int i, string key)
            {
                if (i < 0 || i >= _badges.Count) return;
                _badges[i].Key = key;
                _badges[i].style.display = key == null ? DisplayStyle.None : DisplayStyle.Flex;
            }

            private void Paint()
            {
                for (int i = 0; i < _items.Count; i++) _items[i].EnableInClassList("df-pictab--active", i == Selected);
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
                RegisterCallback<PointerEnterEvent>(e => { if (e.pointerType == UnityEngine.UIElements.PointerType.mouse) _dot.style.scale = new Scale(new Vector3(1.12f, 1.12f, 1)); });
                RegisterCallback<PointerLeaveEvent>(_ => _dot.style.scale = new Scale(Vector3.one));
                Click(this, onClick);   // Kit.Click knows a tap from a swipe and from a touch the system took away
            }

            public void SetSelected(bool on) { Border(_ring, on ? Theme.Amber : new Color(0, 0, 0, 0), 2); }
        }

        // ---------------------------------------------------------------- tool glyphs and buttons

        public enum BenchGlyph { Rotate, Remove, Info, Minus, Plus, Caret, More, Front, Done, Undo, Before, Up }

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
                    case BenchGlyph.Up:
                        // "a better one is here": a full arrow, readable at 16 u
                        p.fillColor = Color;
                        p.BeginPath(); p.MoveTo(P(12, 3)); p.LineTo(P(21, 13)); p.LineTo(P(15.5f, 13)); p.LineTo(P(15.5f, 21)); p.LineTo(P(8.5f, 21)); p.LineTo(P(8.5f, 13)); p.LineTo(P(3, 13)); p.ClosePath(); p.Fill();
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
            if (host == e) g.style.left = g.style.right = g.style.top = g.style.bottom = e.style.overflow == Overflow.Hidden ? 0 : -2;   // a tile that clips keeps it inside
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
            Border(g, Theme.Amber, 3);
            Radius(g, Theme.T.RadiusCtl + 2);
            host.Add(g);
            if (Tween.ReduceMotion) { g.schedule.Execute(() => g.RemoveFromHierarchy()).StartingIn(1600); return; }
            g.style.opacity = 0;
            Tween.To(1.6f, k => g.style.opacity = Mathf.Sin(k * Mathf.PI), Tween.Linear, () => g.RemoveFromHierarchy(), 0, g);
        }

        // ---------------------------------------------------------------- picture tools

        /// <summary>
        /// A square tool on a raised tile: one picture, at least a full target. The words are in its tip. onClick may be null
        /// (a hold button wires its own pointer events).
        /// </summary>
        public static VisualElement BenchTool(string key, Action onClick, Func<string> tip, float size = 28)
        {
            return ToolTile(Pic(key, size), onClick, tip);
        }

        /// <summary>The same with a drawn control glyph (done, more, front).</summary>
        public static VisualElement BenchTool(BenchGlyph glyph, Action onClick, Func<string> tip, Color? color = null)
        {
            return ToolTile(new BenchGlyphIcon(glyph, 22, color ?? Theme.Text), onClick, tip);
        }

        private static VisualElement ToolTile(VisualElement art, Action onClick, Func<string> tip)
        {
            float s = Mathf.Max(44, Theme.T.CtlH);
            var b = new VisualElement();
            b.AddToClassList("df-picbtn");
            b.style.width = s; b.style.height = s;
            b.style.flexShrink = 0;
            b.style.alignItems = Align.Center;
            b.style.justifyContent = Justify.Center;
            b.style.backgroundColor = Theme.Raised2;
            Radius(b, Theme.T.RadiusCtl);
            b.Add(art);
            if (onClick != null) Click(b, onClick); else Hit(b);
            if (tip != null) BenchTip(b, tip);
            return b;
        }

        /// <summary>Turns a tool on or off: a tool that is off is dim and takes no taps.</summary>
        public static void BenchEnable(VisualElement e, bool on)
        {
            if (e == null) return;
            e.SetEnabled(on);
            e.style.opacity = on ? 1f : 0.35f;
        }

        /// <summary>A small state picture in the corner of a tile, or none (key null).</summary>
        public static void BenchCorner(VisualElement host, string name, string key, float size, bool left)
        {
            var p = host.Q<Picture>(name);
            if (key == null) { p?.RemoveFromHierarchy(); return; }
            if (p == null)
            {
                p = Pic(key, size);
                p.name = name;
                p.style.position = Position.Absolute;
                p.style.top = 3;
                if (left) p.style.left = 3; else p.style.right = 3;
                host.Add(p);
            }
            p.Key = key;
        }

        // ---------------------------------------------------------------- explanations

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
