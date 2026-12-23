using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.UI
{
    /// <summary>
    /// Element builders for every screen, so the whole UI shares one look. Everything is styled inline
    /// from <see cref="Theme"/>; interaction states come from Main.uss classes (df-btn, df-card, ...).
    /// Sizes adapt to the size class (docs/LAYOUT.md §2): font sizes passed to the text builders and the gaps of
    /// Row/Col/Card are written for Wide and mapped through Theme.Size / Theme.Sp. Interactive builders add the
    /// class df-hit (the smoke runner measures it); touch helpers (Hit, Click, Stepper, Switch, tips) live in Kit.Adaptive.cs.
    /// </summary>
    public static partial class Kit
    {
        // ---------------------------------------------------------------- layout

        public static VisualElement Row(float gap = 0, Align align = Align.Center)
        {
            var e = new VisualElement();
            e.style.flexDirection = FlexDirection.Row;
            e.style.alignItems = align;
            if (gap > 0) e.AddToClassList("gap-" + gap);
            e.userData = gap;
            float g = Theme.Sp(gap);
            e.RegisterCallback<GeometryChangedEvent>(_ => ApplyGap(e, g, true));
            return e;
        }

        public static VisualElement Col(float gap = 0)
        {
            var e = new VisualElement();
            e.style.flexDirection = FlexDirection.Column;
            float g = Theme.Sp(gap);
            e.RegisterCallback<GeometryChangedEvent>(_ => ApplyGap(e, g, false));
            return e;
        }

        /// <summary>UI Toolkit has no flex gap: children after the first get a leading margin.</summary>
        private static void ApplyGap(VisualElement e, float gap, bool row)
        {
            if (gap <= 0) return;
            int i = 0;
            foreach (var c in e.Children())
            {
                if (c.resolvedStyle.position == Position.Absolute) continue;
                if (row) c.style.marginLeft = i == 0 ? 0 : gap; else c.style.marginTop = i == 0 ? 0 : gap;
                i++;
            }
        }

        public static VisualElement Spacer()
        {
            var e = new VisualElement();
            e.style.flexGrow = 1;
            return e;
        }

        public static VisualElement Fixed(float w = -1, float h = -1)
        {
            var e = new VisualElement();
            if (w >= 0) e.style.width = w;
            if (h >= 0) e.style.height = h;
            e.style.flexShrink = 0;
            return e;
        }

        public static VisualElement Card(float pad = 18)
        {
            var e = new VisualElement();
            e.AddToClassList("df-card");
            // the block's own 3 u border (Main.uss: the card colour, a darker bottom edge, amber when selected) is part of the padding
            float p = Mathf.Max(0, (Mathf.Approximately(pad, 18) ? Theme.T.CardPad : Theme.Sp(pad)) - 2);
            e.style.paddingLeft = e.style.paddingRight = e.style.paddingTop = e.style.paddingBottom = p;
            Radius(e, Theme.T.Radius);
            return e;
        }

        public static VisualElement Divider(bool vertical = false)
        {
            var e = new VisualElement();
            e.style.backgroundColor = Theme.Hairline;
            if (vertical) { e.style.width = 1; e.style.alignSelf = Align.Stretch; }
            else { e.style.height = 1; e.style.alignSelf = Align.Stretch; e.style.marginTop = Theme.Sp(10); e.style.marginBottom = Theme.Sp(10); }
            e.style.flexShrink = 0;
            return e;
        }

        public static ScrollView Scroll()
        {
            var s = new ScrollView(ScrollViewMode.Vertical);
            s.AddToClassList("df-scroll");
            s.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            s.style.flexGrow = 1;
            return s;
        }

        public static void Pad(VisualElement e, float all) { e.style.paddingLeft = e.style.paddingRight = e.style.paddingTop = e.style.paddingBottom = all; }
        public static void Radius(VisualElement e, float r) { e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = r; }
        public static void Border(VisualElement e, Color c, float w = 1) { e.style.borderLeftColor = e.style.borderRightColor = e.style.borderTopColor = e.style.borderBottomColor = c; e.style.borderLeftWidth = e.style.borderRightWidth = e.style.borderTopWidth = e.style.borderBottomWidth = w; }

        // ---------------------------------------------------------------- text

        /// <summary>Body text. size is a Wide size (Theme.Fs, Theme.FsSmall, ... or a number) and is mapped to the class.</summary>
        public static Label Text(string text, int size = Theme.Fs, Color? color = null)
        {
            var l = new Label(text);
            l.style.fontSize = Theme.Size(size);
            l.style.color = color ?? Theme.Text;
            l.style.marginLeft = l.style.marginRight = l.style.marginTop = l.style.marginBottom = 0;
            l.style.paddingLeft = l.style.paddingRight = l.style.paddingTop = l.style.paddingBottom = 0;
            l.style.whiteSpace = WhiteSpace.Normal;
            Fonts.ApplyBody(l);
            return l;
        }

        public static Label Dim(string text, int size = Theme.FsSmall) { return Text(text, size, Theme.TextDim); }

        public static Label Strong(string text, int size = Theme.Fs, Color? color = null)
        {
            var l = Text(text, size, color);
            Fonts.ApplyBodySemi(l);
            return l;
        }

        /// <summary>Display face (Chakra Petch): titles, numbers, buttons.</summary>
        public static Label Display(string text, int size = Theme.FsBig, Color? color = null, bool bold = false)
        {
            var l = Text(text, size, color);
            if (bold) Fonts.ApplyDisplayBold(l); else Fonts.ApplyDisplay(l);
            return l;
        }

        /// <summary>Small caps section label with tracking ("RESEARCH BAYS").</summary>
        public static Label Caps(string text, Color? color = null)
        {
            var l = Text(text.ToUpperInvariant(), Theme.FsTiny, color ?? Theme.TextDim);
            Fonts.ApplyDisplay(l);
            l.style.letterSpacing = Theme.T.Class == SizeClass.Wide ? 1.5f : 0.8f;
            return l;
        }

        public static Label Title(string text) { return Display(text, Theme.FsTitle, Theme.Text, true); }

        // ---------------------------------------------------------------- buttons and chips

        public enum BtnKind { Normal, Primary, Ghost, Danger }

        /// <summary>A button: 44 u tall on Compact and Regular (Main.uss sizes it per class), class df-hit.</summary>
        public static Button Button(string text, Action onClick, BtnKind kind = BtnKind.Normal, bool small = false)
        {
            Button b = null;
            b = new Button { text = text };
            b.clickable = new TapClickable(() => { Finger.Fire(b); Sfx.Click(); onClick?.Invoke(); });
            b.AddToClassList("df-btn");
            b.AddToClassList("df-hit");
            if (kind == BtnKind.Primary) b.AddToClassList("df-btn--primary");
            if (kind == BtnKind.Ghost) b.AddToClassList("df-btn--ghost");
            if (kind == BtnKind.Danger) b.AddToClassList("df-btn--danger");
            if (small) b.AddToClassList("df-btn--small");
            Fonts.ApplyDisplay(b);
            return b;
        }

        public static VisualElement Chip(string text, Color color, bool filled = false)
        {
            var e = new VisualElement();
            e.style.flexDirection = FlexDirection.Row;
            e.style.alignItems = Align.Center;
            e.style.paddingLeft = e.style.paddingRight = Theme.T.Class == SizeClass.Compact ? 8 : 10;
            e.style.height = Theme.T.Chip;
            Radius(e, Theme.T.Chip / 2);
            if (filled) e.style.backgroundColor = color;
            else { e.style.backgroundColor = Theme.Well; Border(e, new Color(color.r, color.g, color.b, 0.45f)); }   // coloured words only on a well
            var l = Display(text, Theme.FsTiny, filled ? Theme.Ink : color);
            e.Add(l);
            e.style.flexShrink = 0;
            return e;
        }

        public static VisualElement Dot(Color c, float size = 10)
        {
            var e = new VisualElement();
            e.style.width = e.style.height = size;
            Radius(e, size / 2);
            e.style.backgroundColor = c;
            e.style.flexShrink = 0;
            return e;
        }

        // ---------------------------------------------------------------- bars and meters

        /// <summary>A horizontal bar with a fill (0..1), optional marker line (0..1) and label.</summary>
        public sealed class Bar : VisualElement
        {
            public readonly VisualElement Fill;
            private readonly VisualElement _marker;
            private float _value;

            public Bar(Color color, float height = 8, Color? track = null)
            {
                style.height = height;
                style.backgroundColor = track ?? Theme.Well;
                Radius(this, height / 2);
                style.overflow = Overflow.Hidden;
                style.flexShrink = 0;
                Fill = new VisualElement();
                Fill.style.position = Position.Absolute;
                Fill.style.left = 0; Fill.style.top = 0; Fill.style.bottom = 0;
                Fill.style.backgroundColor = color;
                Radius(Fill, height / 2);
                Add(Fill);
                _marker = new VisualElement();
                _marker.style.position = Position.Absolute;
                _marker.style.top = 0; _marker.style.bottom = 0; _marker.style.width = 2;
                _marker.style.backgroundColor = Theme.Text;
                _marker.style.display = DisplayStyle.None;
                Add(_marker);
                SetValue(0);
            }

            public void SetValue(float v)
            {
                _value = Mathf.Clamp01(v);
                Fill.style.width = Length.Percent(_value * 100);
            }

            public void SetColor(Color c) { Fill.style.backgroundColor = c; }

            public void SetMarker(float v)
            {
                _marker.style.display = DisplayStyle.Flex;
                _marker.style.left = Length.Percent(Mathf.Clamp01(v) * 100);
            }
        }

        public static Slider Slider(float lo, float hi, float value, Action<float> onChange)
        {
            var s = new Slider(lo, hi) { value = value };
            s.AddToClassList("df-slider");
            s.style.flexGrow = 1;
            s.RegisterValueChangedCallback(e => onChange?.Invoke(e.newValue));
            // a swipe up or down that starts on the slider scrolls the page: the value goes back to what it was
            s.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.pointerType == UnityEngine.UIElements.PointerType.mouse) return;
                int id = e.pointerId;
                float was = s.value;
                IVisualElementScheduledItem watch = null;
                watch = s.schedule.Execute(() =>
                {
                    var d = Finger.Offset(id);
                    bool swipe = Finger.Moved(id) && Mathf.Abs(d.y) > Mathf.Abs(d.x) * 1.5f;
                    if (swipe || Finger.Cancelled(id)) s.value = was;
                    if (swipe || !Finger.Down(id) || Mathf.Abs(d.x) > Finger.Slop) watch.Pause();
                }).Every(16);
            }, TrickleDown.TrickleDown);
            return s;
        }

        /// <summary>Segmented tabs; returns the container. onSelect gets the index.</summary>
        public static VisualElement Tabs(string[] names, int selected, Action<int> onSelect)
        {
            var row = new VisualElement();
            row.AddToClassList("df-seg");
            row.AddToClassList("df-tabs");
            row.style.flexDirection = FlexDirection.Row;
            row.style.backgroundColor = Theme.Well;
            Radius(row, Theme.T.RadiusCtl);
            Pad(row, Theme.T.Class == SizeClass.Wide ? 4 : 2);
            row.style.alignSelf = Align.FlexStart;
            var labels = new List<Label>();
            for (int i = 0; i < names.Length; i++)
            {
                int idx = i;
                var l = Display(names[i], Theme.FsSmall, Theme.TextDim);
                l.AddToClassList("df-tab");
                l.AddToClassList("df-hit");
                // let .df-tab / .df-tab--active (Main.uss) own padding, margin and colour: inline styles would win
                l.style.paddingLeft = l.style.paddingRight = l.style.paddingTop = l.style.paddingBottom = StyleKeyword.Null;
                l.style.marginRight = StyleKeyword.Null;
                l.style.color = StyleKeyword.Null;
                l.style.whiteSpace = WhiteSpace.NoWrap;
                if (i == selected) l.AddToClassList("df-tab--active");
                l.RegisterCallback<ClickEvent>(e =>
                {
                    if (!Finger.Tap(e)) return;
                    Finger.Fire(l);
                    Sfx.Click();
                    foreach (var x in labels) x.RemoveFromClassList("df-tab--active");
                    l.AddToClassList("df-tab--active");
                    onSelect?.Invoke(idx);
                });
                labels.Add(l);
                row.Add(l);
            }
            return row;
        }

        /// <summary>A labelled stat: small caps label over a big display number.</summary>
        public static VisualElement Stat(string label, string value, Color? valueColor = null, int size = Theme.FsBig)
        {
            var c = Col(2);
            c.Add(Caps(label));
            var v = Display(value, size, valueColor ?? Theme.Text, true);
            v.name = "value";
            c.Add(v);
            return c;
        }

        public static string Signed(double v, string fmt = "0.00") { return (v >= 0 ? "+" : "−") + Math.Abs(v).ToString(fmt); }
    }
}
