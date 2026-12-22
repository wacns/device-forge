using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.UI
{
    /// <summary>One tab of Kit.PicTabs: a picture and one word.</summary>
    public struct PicTab
    {
        public string Key, Label;
        public PicTab(string key, string label) { Key = key; Label = label; }
    }

    /// <summary>
    /// Picture-first pieces (docs/VISUAL.md §1.3): pictures, tiles, cards, buttons, pills, tabs, headers and empty states.
    /// Picture sizes are raw u from Theme.T (Hero, CardPic, TilePic, StatPic, ChipPic).
    /// </summary>
    public static partial class Kit
    {
        // ---------------------------------------------------------------- pictures

        public static Picture Pic(string key, float size) { return new Picture(key, size, size); }
        public static Picture Pic(string key, float w, float h, PictureFit fit = PictureFit.Contain) { return new Picture(key, w, h, fit); }

        public static Texture2D Gradient(Color top, Color bottom) { return Art.Gradient(top, bottom); }

        /// <summary>Paints a top-to-bottom gradient behind an element (it follows the element's rounded corners).</summary>
        public static void PaintGradient(VisualElement e, Color top, Color bottom)
        {
            e.style.backgroundImage = new StyleBackground(Art.Gradient(top, bottom));
            e.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            e.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
        }

        /// <summary>A picture on a gradient tile of its category's colour (radius 22%, a lighter top edge).</summary>
        public static VisualElement PicTile(string key, float size, Color? color = null)
        {
            var c = color ?? ArtKeys.ColorOf(key);
            var tile = new VisualElement();
            tile.AddToClassList("df-pictile");
            tile.pickingMode = PickingMode.Ignore;
            tile.style.width = size; tile.style.height = size;
            tile.style.flexShrink = 0;
            tile.style.alignItems = Align.Center;
            tile.style.justifyContent = Justify.Center;
            tile.style.overflow = Overflow.Hidden;
            Radius(tile, Mathf.Round(size * 0.22f));
            PaintGradient(tile, c, new Color(c.r * 0.7f, c.g * 0.7f, c.b * 0.7f, c.a));
            tile.style.borderTopWidth = 2;
            tile.style.borderTopColor = Color.Lerp(c, Color.white, 0.35f);
            tile.Add(Pic(key, Mathf.Round(size * 0.86f)));
            return tile;
        }

        /// <summary>A round portrait on the person colour, cropped at the bottom, with an optional ring and a small badge picture.</summary>
        public static VisualElement Portrait(string key, float size, Color? ring = null, string badge = null, Color? back = null)
        {
            var host = new VisualElement();
            host.AddToClassList("df-portrait");
            host.pickingMode = PickingMode.Ignore;
            host.style.width = size; host.style.height = size;
            host.style.flexShrink = 0;
            var disc = new VisualElement();
            disc.name = "disc";
            disc.pickingMode = PickingMode.Ignore;
            disc.style.width = size; disc.style.height = size;
            disc.style.overflow = Overflow.Hidden;
            disc.style.alignItems = Align.Center;
            disc.style.justifyContent = Justify.FlexEnd;
            Radius(disc, size / 2);
            var c = back ?? ArtKeys.ColorOf(key);
            PaintGradient(disc, Color.Lerp(c, Color.white, 0.12f), new Color(c.r * 0.7f, c.g * 0.7f, c.b * 0.7f));
            float w = ring.HasValue ? Mathf.Max(2, size * 0.05f) : 0;
            if (ring.HasValue) Border(disc, ring.Value, w);
            var p = Pic(key, size - 2 * w);
            p.Anchor(BackgroundPositionKeyword.Center, BackgroundPositionKeyword.Bottom);
            disc.Add(p);
            host.Add(disc);
            if (badge != null)
            {
                float b = Mathf.Max(18, size * 0.36f);
                var bp = Pic(badge, b);
                bp.name = "badge";
                bp.style.position = Position.Absolute;
                bp.style.right = -b * 0.15f; bp.style.bottom = -b * 0.1f;
                host.Add(bp);
            }
            return host;
        }

        /// <summary>A row of the same picture: n bright ones, the rest of max dimmed (hearts, stars, boxes, coins). Half steps show at 60%.</summary>
        public static VisualElement PicRow(string key, float n, int max, float size, float gap = 2)
        {
            var row = new VisualElement();
            row.AddToClassList("df-picrow");
            row.pickingMode = PickingMode.Ignore;
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.flexShrink = 0;
            for (int i = 0; i < max; i++)
            {
                var p = Pic(key, size);
                if (i > 0) p.style.marginLeft = gap;
                float left = n - i;
                p.style.opacity = left >= 0.75f ? 1f : left >= 0.25f ? 0.6f : 0.22f;
                row.Add(p);
            }
            return row;
        }

        // ---------------------------------------------------------------- wells, chips, pills

        /// <summary>The dark inset for coloured figures, bars and charts (§1.2). A column; pad in raw u.</summary>
        public static VisualElement Well(float pad = -1)
        {
            var e = new VisualElement();
            e.AddToClassList("df-well");
            e.style.backgroundColor = Theme.Well;
            Radius(e, 8);
            Pad(e, pad >= 0 ? pad : Theme.T.GapS + 2);
            return e;
        }

        /// <summary>A small chip: picture and a few characters.</summary>
        public static VisualElement Chip(string key, string text, Color? color = null)
        {
            var e = new VisualElement();
            e.AddToClassList("df-picchip");
            e.style.flexDirection = FlexDirection.Row;
            e.style.alignItems = Align.Center;
            e.style.flexShrink = 0;
            e.style.height = Theme.T.ChipPic + 6;
            e.style.paddingLeft = 4; e.style.paddingRight = 8;
            e.style.backgroundColor = Theme.Well;
            Radius(e, (Theme.T.ChipPic + 6) / 2);
            e.Add(Pic(key, Theme.T.ChipPic));
            var l = Display(text, Theme.FsTiny, color ?? Theme.Text);
            l.name = "text";
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.marginLeft = 4;
            l.pickingMode = PickingMode.Ignore;
            e.Add(l);
            return e;
        }

        /// <summary>A picture and a number (docs/VISUAL.md "StatChip"). With a tip: why the number is what it is.</summary>
        public sealed class StatPill : VisualElement
        {
            public readonly Picture Picture;
            public readonly Label Value;

            public StatPill(string key, string value, Func<string> tip = null, bool well = false, float size = -1, int fontSize = Theme.Fs)
            {
                float s = size > 0 ? size : Theme.T.StatPic;
                AddToClassList("df-statpill");
                style.flexDirection = FlexDirection.Row;
                style.alignItems = Align.Center;
                style.flexShrink = 0;
                style.minHeight = s + 4;
                Picture = Pic(key, s);
                Add(Picture);
                Value = Display(value, fontSize, Theme.Text, true);
                Value.style.whiteSpace = WhiteSpace.NoWrap;
                Value.style.marginLeft = 6;
                Value.pickingMode = PickingMode.Ignore;
                Add(Value);
                if (well)
                {
                    style.backgroundColor = Theme.Well;
                    Radius(this, 8);
                    style.paddingLeft = 6; style.paddingRight = 10; style.paddingTop = style.paddingBottom = 2;
                }
                if (tip != null) Tip(this, tip);
            }

            public void Set(string value) { if (Value.text != value) Value.text = value; }
            public void Set(string key, string value) { Picture.Key = key; Set(value); }
            /// <summary>Coloured figures belong on a well (well: true).</summary>
            public void SetColor(Color c) { Value.style.color = c; }
            /// <summary>A short jump, when something was added.</summary>
            public void Bump() { Tween.Pulse(Picture, 0.35f, 0.3f); }
        }

        /// <summary>A picture, a thick bar on a dark track and a short text after it.</summary>
        public sealed class PicProgress : VisualElement
        {
            public readonly Picture Picture;
            public readonly Label Text;
            private readonly Bar _bar;
            private float _shown = -1;

            public PicProgress(string key, Color color, string text = null, float height = -1, float size = -1)
            {
                AddToClassList("df-picprogress");
                style.flexDirection = FlexDirection.Row;
                style.alignItems = Align.Center;
                Picture = Pic(key, size > 0 ? size : Theme.T.StatPic);
                Add(Picture);
                float h = height > 0 ? height : Layout.Compact ? 12 : 14;
                _bar = new Bar(color, h);
                _bar.style.flexGrow = 1;
                _bar.style.minWidth = 32;
                _bar.style.marginLeft = 6;
                Add(_bar);
                Text = Display(text ?? "", Theme.FsSmall, Theme.Text, true);
                Text.style.whiteSpace = WhiteSpace.NoWrap;
                Text.style.marginLeft = 8;
                Text.style.display = string.IsNullOrEmpty(text) ? DisplayStyle.None : DisplayStyle.Flex;
                Add(Text);
            }

            /// <summary>Fills to v (0..1), gliding from the value before.</summary>
            public void Set(float v, string text = null)
            {
                v = Mathf.Clamp01(v);
                if (text != null) { Text.text = text; Text.style.display = text.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex; }
                if (_shown < 0 || panel == null || Mathf.Abs(v - _shown) < 0.001f) { _shown = v; Tween.Cancel(_bar); _bar.SetValue(v); return; }
                float from = _shown;
                _shown = v;
                Tween.To(0.35f, k => _bar.SetValue(Mathf.Lerp(from, v, k)), Tween.OutCubic, null, 0, _bar);
            }

            public void SetColor(Color c) { _bar.SetColor(c); }
            public void SetMarker(float v) { _bar.SetMarker(v); }
        }

        // ---------------------------------------------------------------- buttons

        /// <summary>
        /// A picture above a short label (toolbars, round actions, menu tiles): at least a 44 u target. label null shows only the
        /// picture; give a tip then. tile: a gradient tile behind the picture.
        /// </summary>
        public static VisualElement PicButton(string key, string label, Action onClick, string tip = null, float size = -1, Color? tile = null)
        {
            var t = Theme.T;
            float s = size > 0 ? size : label == null ? 28 : t.StatPic + 4;
            var b = new VisualElement();
            b.AddToClassList("df-picbtn");
            b.style.alignItems = Align.Center;
            b.style.justifyContent = Justify.Center;
            b.style.flexShrink = 0;
            b.style.minWidth = t.MinTarget; b.style.minHeight = t.MinTarget;
            b.style.paddingLeft = b.style.paddingRight = label == null ? 4 : 6;
            b.style.paddingTop = b.style.paddingBottom = 2;
            Radius(b, t.RadiusCtl);
            b.Add(tile.HasValue ? PicTile(key, s, tile) : Pic(key, s));
            if (label != null)
            {
                var l = Display(label, Theme.FsTiny, Theme.Text);
                l.name = "label";
                l.style.whiteSpace = WhiteSpace.NoWrap;
                l.style.unityTextAlign = TextAnchor.MiddleCenter;
                l.pickingMode = PickingMode.Ignore;
                b.Add(l);
            }
            Click(b, onClick);
            if (tip != null) Tip(b, () => tip);
            return b;
        }

        /// <summary>A wide button with a picture, one or two words and an optional price (coin and amount). Relabel with SetAction.</summary>
        public static Button ActionButton(string text, string key, Action onClick, BtnKind kind = BtnKind.Normal, string price = null, string priceKey = "icons/cash")
        {
            var b = Button("", onClick, kind);
            b.AddToClassList("df-btn--action");
            if (key != null)
            {
                var p = Pic(key, Layout.Compact ? 26 : 28);
                p.name = "pic";
                p.style.marginLeft = -4;
                p.style.marginRight = 6;
                b.Add(p);
            }
            b.Add(BtnLabel("label", text));
            var coin = Pic(priceKey, 20);
            coin.name = "price-pic";
            coin.style.marginLeft = 8;
            b.Add(coin);
            var pl = BtnLabel("price", price);
            pl.style.marginLeft = 3;
            b.Add(pl);
            SetAction(b, text, price ?? "");
            return b;
        }

        /// <summary>Text that takes its colour and size from the button around it (so disabled, primary and danger look right).</summary>
        private static Label BtnLabel(string name, string text)
        {
            var l = Display(text ?? "", Theme.Fs);
            l.name = name;
            l.style.color = StyleKeyword.Null;
            l.style.fontSize = StyleKeyword.Null;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.flexShrink = 1;
            l.pickingMode = PickingMode.Ignore;
            return l;
        }

        /// <summary>Changes the words (null keeps them) and the price (null keeps it, "" hides it) of an ActionButton.</summary>
        public static void SetAction(Button b, string text = null, string price = null, string key = null)
        {
            var l = b.Q<Label>("label");
            if (l != null && text != null) { l.text = text; l.style.display = text.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex; }
            if (key != null) { var p = b.Q<Picture>("pic"); if (p != null) p.Key = key; }
            if (price == null) return;
            var show = price.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            var pl = b.Q<Label>("price");
            if (pl != null) { pl.text = price; pl.style.display = show; }
            var pp = b.Q<Picture>("price-pic");
            if (pp != null) pp.style.display = show;
        }

        /// <summary>The round "?" on a card: opens the longer explanation. 28 u to look at, a full target to hit.</summary>
        public static VisualElement Why(Action onClick) { return WhyGlyph(e => Click(e, onClick)); }

        /// <summary>The round "?" with its explanation in a tip.</summary>
        public static VisualElement Why(string tip) { return Why(() => tip); }
        public static VisualElement Why(Func<string> tip)
        {
            // no df-hit: the tap belongs to the tip
            return WhyGlyph(e => Tip(e, tip));
        }

        private static VisualElement WhyGlyph(Action<VisualElement> wire)
        {
            var hit = new VisualElement();
            hit.AddToClassList("df-why");
            float s = Mathf.Max(28, Theme.T.MinTarget);
            hit.style.width = s; hit.style.height = s;
            hit.style.flexShrink = 0;
            hit.style.alignItems = Align.Center;
            hit.style.justifyContent = Justify.Center;
            var disc = new VisualElement();
            disc.pickingMode = PickingMode.Ignore;
            disc.style.width = 28; disc.style.height = 28;
            disc.style.alignItems = Align.Center;
            disc.style.justifyContent = Justify.Center;
            disc.style.backgroundColor = Theme.Well;
            Radius(disc, 14);
            var q = Display("?", Theme.Fs, Theme.Text, true);
            q.style.fontSize = 17;
            q.pickingMode = PickingMode.Ignore;
            disc.Add(q);
            hit.Add(disc);
            wire(hit);
            return hit;
        }

        /// <summary>Tabs with a picture and one word each; returns the container. The tabs are named "tab-0", "tab-1", ...</summary>
        public static VisualElement PicTabs(IList<PicTab> tabs, int selected, Action<int> onSelect)
        {
            var row = new VisualElement();
            row.AddToClassList("df-seg");
            row.AddToClassList("df-tabs");
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignSelf = Align.FlexStart;
            row.style.flexShrink = 0;
            row.style.backgroundColor = Theme.Well;
            Radius(row, Theme.T.RadiusCtl);
            Pad(row, 2);
            var all = new List<VisualElement>();
            bool stacked = Layout.Compact;   // phones: the word under the picture, so that five tabs fit half a screen
            for (int i = 0; i < tabs.Count; i++)
            {
                int idx = i;
                var b = new VisualElement();
                b.name = "tab-" + i;
                b.AddToClassList("df-pictab");
                b.style.flexDirection = stacked ? FlexDirection.Column : FlexDirection.Row;
                b.style.alignItems = Align.Center;
                b.style.justifyContent = Justify.Center;
                b.style.minWidth = 56;
                b.style.height = stacked ? 48 : Mathf.Max(44, Theme.T.CtlH);
                b.style.paddingLeft = b.style.paddingRight = stacked ? 6 : 12;
                Radius(b, Theme.T.RadiusCtl - 2);
                b.Add(Pic(tabs[i].Key, stacked ? 26 : 26));
                var l = Display(tabs[i].Label, stacked ? Theme.FsTiny : Theme.FsSmall);
                l.style.color = StyleKeyword.Null;   // .df-pictab / --active own it
                l.style.whiteSpace = WhiteSpace.NoWrap;
                if (!stacked) l.style.marginLeft = 6;
                l.pickingMode = PickingMode.Ignore;
                b.Add(l);
                b.EnableInClassList("df-pictab--active", i == selected);
                Click(b, () =>
                {
                    for (int k = 0; k < all.Count; k++) all[k].EnableInClassList("df-pictab--active", k == idx);
                    onSelect?.Invoke(idx);
                });
                all.Add(b);
                row.Add(b);
            }
            return row;
        }

        /// <summary>Moves the highlight of a PicTabs row without calling onSelect.</summary>
        public static void SelectTab(VisualElement tabs, int selected)
        {
            for (int i = 0; i < tabs.childCount; i++) tabs[i].EnableInClassList("df-pictab--active", i == selected);
        }

        // ---------------------------------------------------------------- cards and pages

        /// <summary>
        /// A card with a big picture, a title of up to three words and one short line; Body takes anything else.
        /// Column: the picture above the words. Row: the picture on the left.
        /// </summary>
        public sealed class PicCard : VisualElement
        {
            public readonly Picture Pic;
            public readonly Label Title, Line;
            /// <summary>Below the line (column) or below the words (row).</summary>
            public readonly VisualElement Body;
            private readonly VisualElement _art;
            private VisualElement _lock, _tick;
            private bool _selected;

            public PicCard(string key, string title, string line = null, Action onClick = null, bool row = false, float size = -1, Color? tile = null)
            {
                var t = Theme.T;
                float s = size > 0 ? size : t.CardPic;
                AddToClassList("df-card");
                AddToClassList("df-piccard");
                Kit.Pad(this, Mathf.Max(4, t.CardPad - 5));
                Kit.Radius(this, t.Radius);
                style.flexDirection = row ? FlexDirection.Row : FlexDirection.Column;
                style.alignItems = Align.Center;

                _art = new VisualElement();
                _art.pickingMode = PickingMode.Ignore;
                _art.style.flexShrink = 0;
                if (tile.HasValue) { var tl = PicTile(key, s, tile); Pic = tl.Q<Picture>(); _art.Add(tl); }
                else { Pic = Kit.Pic(key, s); _art.Add(Pic); }
                Add(_art);

                var words = new VisualElement();
                words.pickingMode = PickingMode.Ignore;
                words.style.flexShrink = 1;
                words.style.minWidth = 0;
                if (row) { words.style.marginLeft = t.Gap; words.style.flexGrow = 1; }
                else { words.style.alignSelf = Align.Stretch; words.style.marginTop = 2; }
                var al = row ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
                Title = Display(title ?? "", Theme.Fs, Theme.Text, true);
                Title.style.unityTextAlign = al;
                Title.style.display = string.IsNullOrEmpty(title) ? DisplayStyle.None : DisplayStyle.Flex;
                words.Add(Title);
                Line = Text(line ?? "", Theme.FsSmall, Theme.TextDim);
                Line.style.unityTextAlign = al;
                Line.style.display = string.IsNullOrEmpty(line) ? DisplayStyle.None : DisplayStyle.Flex;
                words.Add(Line);
                Body = new VisualElement();
                Body.style.alignItems = row ? Align.FlexStart : Align.Center;
                Body.pickingMode = PickingMode.Ignore;
                words.Add(Body);
                Add(words);
                if (onClick != null) { AddToClassList("df-card--hover"); Click(this, onClick); }
            }

            public void SetLine(string s) { Line.text = s ?? ""; Line.style.display = string.IsNullOrEmpty(s) ? DisplayStyle.None : DisplayStyle.Flex; }

            /// <summary>The amber outline.</summary>
            public bool Selected
            {
                get { return _selected; }
                set { _selected = value; EnableInClassList("df-card--selected", value); }
            }

            /// <summary>
            /// Dims the picture, puts a padlock on it and shows the condition as a picture and a number. SetLock(null) opens it.
            /// The card still takes taps, so it can say why.
            /// </summary>
            public void SetLock(string conditionKey, string text = null)
            {
                _lock?.RemoveFromHierarchy();
                _lock = null;
                Body.Q("lock-chip")?.RemoveFromHierarchy();
                bool on = conditionKey != null;
                _art[0].style.opacity = on ? 0.45f : 1f;
                if (!on) return;
                _lock = Corner("icons/state_lock");
                if (text == null) return;
                var chip = Chip(conditionKey, text);
                chip.name = "lock-chip";
                chip.style.marginTop = 4;
                Body.Insert(0, chip);
            }

            /// <summary>The "you have it" tick in the picture's corner.</summary>
            public void SetTick(bool on)
            {
                _tick?.RemoveFromHierarchy();
                _tick = on ? Corner("icons/state_ok") : null;
            }

            private VisualElement Corner(string key)
            {
                var p = Kit.Pic(key, 24);
                p.style.position = Position.Absolute;
                p.style.right = -4; p.style.bottom = -2;
                _art.Add(p);
                return p;
            }
        }

        /// <summary>Dims every picture inside an element and puts a padlock in its top right corner (or takes both away).</summary>
        public static void Locked(VisualElement e, bool locked)
        {
            e.Q("lock-corner")?.RemoveFromHierarchy();
            e.Query<Picture>().ForEach(p => p.style.opacity = locked ? 0.45f : 1f);
            if (!locked) return;
            var l = Pic("icons/state_lock", 22);
            l.name = "lock-corner";
            l.style.position = Position.Absolute;
            l.style.right = 4; l.style.top = 4;
            e.Add(l);
        }

        /// <summary>
        /// A wide scene with rounded corners and the title on a dark strip along its bottom edge. Add chips or a line to
        /// .Q("strip"). title null: no strip.
        /// </summary>
        public static VisualElement SceneHeader(string sceneKey, string title, float height)
        {
            var h = new VisualElement();
            h.AddToClassList("df-scene");
            h.style.height = height;
            h.style.flexShrink = 0;
            h.style.overflow = Overflow.Hidden;
            h.style.justifyContent = Justify.FlexEnd;
            Radius(h, Theme.T.Radius);
            var p = new Picture(sceneKey, -1, -1, PictureFit.Cover);
            p.style.position = Position.Absolute;
            p.style.left = p.style.right = p.style.top = p.style.bottom = 0;
            h.Add(p);
            if (title == null) return h;
            var strip = new VisualElement();
            strip.name = "strip";
            strip.style.backgroundColor = new Color(Theme.Well.r, Theme.Well.g, Theme.Well.b, 0.78f);
            strip.style.paddingLeft = strip.style.paddingRight = Theme.T.Pad;
            strip.style.paddingTop = strip.style.paddingBottom = 6;
            strip.Add(Display(title, Theme.FsBig, Theme.Text, true));
            h.Add(strip);
            return h;
        }

        /// <summary>A whole empty state: picture, up to six words, one amber button.</summary>
        public static VisualElement Empty(string key, string words, string button = null, Action onClick = null, string buttonKey = null)
        {
            var c = new VisualElement();
            c.AddToClassList("df-empty");
            c.style.flexGrow = 1;
            c.style.alignItems = Align.Center;
            c.style.justifyContent = Justify.Center;
            float h = Theme.T.Hero;
            var p = Pic(key, h * 1.5f, h);
            p.style.flexShrink = 1;   // a low screen gives the picture less, never the button
            c.Add(p);
            var l = Display(words, Theme.FsBig, Theme.Text, true);
            l.style.marginTop = Theme.T.GapS;
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
            c.Add(l);
            if (button != null)
            {
                var b = ActionButton(button, buttonKey, onClick, BtnKind.Primary);
                b.name = "empty-action";
                b.style.marginTop = Theme.T.Gap;
                c.Add(b);
            }
            Tween.PopIn(p, 0.18f);
            return c;
        }

        /// <summary>The hero's slow bob: 3 u up and down every 3 s. Off with Reduce motion.</summary>
        public static void Bob(VisualElement e, float amount = 3)
        {
            float t0 = Time.unscaledTime;
            e.schedule.Execute(() =>
            {
                float y = Tween.ReduceMotion ? 0 : amount * Mathf.Sin((Time.unscaledTime - t0) * Mathf.PI * 2 / 3f);
                e.style.translate = new Translate(0, y);
            }).Every(33);
        }

        // ---------------------------------------------------------------- backdrops

        /// <summary>
        /// Paints a world behind an element that fills its parent: the gradient, and the world's scene (or sceneKey) over it.
        /// strength: how much of the scene shows. The shell does this for screens and full sheets.
        /// </summary>
        public static VisualElement Backdrop(World w, string sceneKey = null, float strength = 0.45f)
        {
            var b = new VisualElement();
            b.name = "backdrop";
            b.pickingMode = PickingMode.Ignore;
            b.style.position = Position.Absolute;
            b.style.left = b.style.right = b.style.top = b.style.bottom = 0;
            PaintGradient(b, w.Top, w.Bottom);
            string key = sceneKey ?? w.Backdrop;
            // a backdrop that is not drawn yet is only listed as missing: a "?" over the whole screen would hide the game
            if (key != null && Art.Tex(key) != null)
            {
                var p = new Picture(key, -1, -1, PictureFit.Cover);
                p.Anchor(BackgroundPositionKeyword.Right, BackgroundPositionKeyword.Bottom);
                p.style.position = Position.Absolute;
                p.style.left = p.style.right = p.style.top = p.style.bottom = 0;
                p.style.opacity = strength;
                b.Add(p);
            }
            return b;
        }
    }
}
