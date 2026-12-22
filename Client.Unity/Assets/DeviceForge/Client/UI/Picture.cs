using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.UI
{
    public enum PictureFit { Contain, Cover }

    /// <summary>
    /// One picture from <see cref="Art"/>. It never takes taps; put it inside a control. A missing file shows a tile in its
    /// category's colour with a "?" so that nothing collapses while the art is still being drawn.
    /// </summary>
    public sealed class Picture : VisualElement
    {
        private string _key;
        private Color? _tint;
        private PictureFit _fit;
        private VisualElement _fallback;

        public Picture(string key, float w = -1, float h = -1, PictureFit fit = PictureFit.Contain)
        {
            AddToClassList("df-pic");
            pickingMode = PickingMode.Ignore;
            style.flexShrink = 0;
            style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
            Anchor(BackgroundPositionKeyword.Center, BackgroundPositionKeyword.Center);
            if (w >= 0) style.width = w;
            if (h >= 0) style.height = h;
            _fit = fit;
            ApplyFit();
            Key = key;
            RegisterCallback<AttachToPanelEvent>(_ => { Art.Releasing -= OnReleasing; Art.Releasing += OnReleasing; Paint(); });
            // off screen it holds no texture: a released scene must not be drawn by a screen that comes back later
            RegisterCallback<DetachFromPanelEvent>(_ => Art.Releasing -= OnReleasing);
        }

        /// <summary>The picture's key ("icons/cash"); null shows nothing.</summary>
        public string Key
        {
            get { return _key; }
            set { if (value == _key) return; _key = value; Paint(); }
        }

        /// <summary>Multiplies the picture with a colour (cell_tile, shell_tint). Null: as drawn.</summary>
        public Color? Tint
        {
            get { return _tint; }
            set
            {
                _tint = value;
                style.unityBackgroundImageTintColor = value ?? Color.white;
                if (_fallback != null) _fallback.style.backgroundColor = FallbackColor();
            }
        }

        public PictureFit Fit { get { return _fit; } set { _fit = value; ApplyFit(); } }

        /// <summary>Changes the square size.</summary>
        public void SetSize(float s) { style.width = s; style.height = s; }

        /// <summary>Which side stays visible when the picture is cropped (Cover), or where it sits when it is smaller (Contain).</summary>
        public void Anchor(BackgroundPositionKeyword x, BackgroundPositionKeyword y)
        {
            style.backgroundPositionX = new BackgroundPosition(x);
            style.backgroundPositionY = new BackgroundPosition(y);
        }

        /// <summary>Mirrors the picture left to right (Pip pointing right, the second curtain half).</summary>
        public void Mirror(bool on = true) { style.scale = new Scale(new Vector3(on ? -1 : 1, 1, 1)); }

        private void ApplyFit() { style.backgroundSize = new BackgroundSize(_fit == PictureFit.Cover ? BackgroundSizeType.Cover : BackgroundSizeType.Contain); }

        private void OnReleasing(string key) { if (key == _key) style.backgroundImage = new StyleBackground(StyleKeyword.None); }

        private Color FallbackColor()
        {
            var c = _tint ?? ArtKeys.ColorOf(_key);
            return new Color(c.r, c.g, c.b, 0.6f);
        }

        private void Paint()
        {
            var t = string.IsNullOrEmpty(_key) ? null : Art.Tex(_key);
            style.backgroundImage = t != null ? new StyleBackground(t) : new StyleBackground(StyleKeyword.None);
            if (t != null || string.IsNullOrEmpty(_key))
            {
                _fallback?.RemoveFromHierarchy();
                _fallback = null;
                return;
            }
            if (_fallback == null)
            {
                _fallback = new VisualElement { name = "missing-art", pickingMode = PickingMode.Ignore };
                _fallback.style.position = Position.Absolute;
                _fallback.style.left = _fallback.style.right = _fallback.style.top = _fallback.style.bottom = Length.Percent(8);
                _fallback.style.alignItems = Align.Center;
                _fallback.style.justifyContent = Justify.Center;
                Kit.Radius(_fallback, 6);
                _fallback.Add(new Mark());
                Add(_fallback);
            }
            _fallback.style.backgroundColor = FallbackColor();
        }

        /// <summary>A drawn "?" (not text: it must not count as a word or as a small font).</summary>
        private sealed class Mark : Drawn
        {
            public Mark()
            {
                pickingMode = PickingMode.Ignore;
                style.width = Length.Percent(60);
                style.height = Length.Percent(60);
            }

            protected override void Draw(Painter2D p, Rect r)
            {
                float s = Mathf.Min(r.width, r.height) / 24f;
                var o = r.center - new Vector2(12, 12) * s;
                p.strokeColor = p.fillColor = Theme.Text;
                p.lineWidth = 3 * s; p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;
                p.BeginPath();
                p.Arc(o + new Vector2(12, 8) * s, 5 * s, 180, 405);
                p.LineTo(o + new Vector2(12, 15) * s);
                p.Stroke();
                p.BeginPath();
                p.Arc(o + new Vector2(12, 21) * s, 2 * s, 0, 360);
                p.Fill();
            }
        }
    }
}
