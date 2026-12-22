using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.UI
{
    public enum IconKind { Home, Bench, Research, Market, Products, Offers, Company, Finance, Pause, Play, Fast, Faster, Skip, Bell, Cash, Flask, Close, Check, Warn, Heat, Battery, Gear, Save, Trophy, Plus, Arrow, Menu, Wire, Back, More, Dice }

    /// <summary>
    /// Pure controls (close, back, play, ...) are thick round glyphs on a 24-unit grid, drawn with Painter2D. Kinds that are
    /// things (cash, heat, a room of the game) show their picture instead, when it exists (ArtKeys.Of).
    /// </summary>
    public sealed class Icon : Drawn
    {
        private IconKind _kind;
        private bool _picture;
        public IconKind Kind { get { return _kind; } set { _kind = value; UsePicture(); Redraw(); } }
        public Color Color = Theme.TextDim;

        public Icon(IconKind kind, float size = 24, Color? color = null)
        {
            style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
            style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            Kind = kind;
            style.width = size; style.height = size;
            style.flexShrink = 0;
            if (color.HasValue) Color = color.Value;
            pickingMode = PickingMode.Ignore;
        }

        public void SetColor(Color c) { Color = c; Redraw(); }

        private void UsePicture()
        {
            string key = ArtKeys.Of(_kind);
            _picture = Art.Has(key);
            style.backgroundImage = _picture ? new StyleBackground(Art.Tex(key)) : new StyleBackground(StyleKeyword.None);
        }

        protected override void Draw(Painter2D p, Rect r)
        {
            if (_picture) return;
            float s = Mathf.Min(r.width, r.height) / 24f;
            Vector2 o = r.min;
            Vector2 P(float x, float y) { return o + new Vector2(x * s, y * s); }
            p.strokeColor = Color; p.fillColor = Color;
            p.lineWidth = 2.6f * s; p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;
            void L(params float[] xy) { p.BeginPath(); p.MoveTo(P(xy[0], xy[1])); for (int i = 2; i < xy.Length; i += 2) p.LineTo(P(xy[i], xy[i + 1])); p.Stroke(); }
            void Poly(params float[] xy) { p.BeginPath(); p.MoveTo(P(xy[0], xy[1])); for (int i = 2; i < xy.Length; i += 2) p.LineTo(P(xy[i], xy[i + 1])); p.ClosePath(); p.Stroke(); }
            void FillPoly(params float[] xy) { p.BeginPath(); p.MoveTo(P(xy[0], xy[1])); for (int i = 2; i < xy.Length; i += 2) p.LineTo(P(xy[i], xy[i + 1])); p.ClosePath(); p.Fill(); }
            void Circ(float x, float y, float rad) { p.BeginPath(); p.Arc(P(x, y), rad * s, 0, 360); p.Stroke(); }
            void Dot(float x, float y, float rad) { p.BeginPath(); p.Arc(P(x, y), rad * s, 0, 360); p.Fill(); }
            void Box(float x, float y, float w, float h) { Poly(x, y, x + w, y, x + w, y + h, x, y + h); }

            switch (Kind)
            {
                case IconKind.Home: Poly(4, 11, 12, 4, 20, 11, 20, 20, 4, 20); L(10, 20, 10, 14, 14, 14, 14, 20); break;
                case IconKind.Bench: Box(6, 6, 12, 12); Box(9.5f, 9.5f, 5, 5); L(9, 3, 9, 6); L(15, 3, 15, 6); L(9, 18, 9, 21); L(15, 18, 15, 21); L(3, 9, 6, 9); L(3, 15, 6, 15); L(18, 9, 21, 9); L(18, 15, 21, 15); break;
                case IconKind.Research: case IconKind.Flask: L(9, 3, 15, 3); L(10, 3, 10, 9, 4.5f, 19, 6, 21, 18, 21, 19.5f, 19, 14, 9, 14, 3); L(7, 15, 17, 15); break;
                case IconKind.Market: L(4, 20, 20, 20); L(4, 16, 9, 11, 13, 14, 20, 6); L(16, 6, 20, 6, 20, 10); break;
                case IconKind.Products: Poly(12, 3, 20, 7.5f, 20, 16.5f, 12, 21, 4, 16.5f, 4, 7.5f); L(4, 7.5f, 12, 12, 20, 7.5f); L(12, 12, 12, 21); break;
                case IconKind.Offers: Box(3, 6, 18, 13); L(3, 7, 12, 13.5f, 21, 7); break;
                case IconKind.Company: Circ(9, 8, 3); L(3, 20, 3, 18, 5, 14.5f, 9, 14, 13, 14.5f, 15, 18, 15, 20); Circ(17, 9, 2.4f); L(17, 14, 20, 15, 21, 19); break;
                case IconKind.Finance: case IconKind.Cash: Circ(12, 12, 8.5f); L(14.5f, 8.5f, 11, 8.5f, 9.5f, 10, 11, 12, 13, 12, 14.5f, 14, 13, 15.5f, 9.5f, 15.5f); L(12, 6.5f, 12, 8.5f); L(12, 15.5f, 12, 17.5f); break;
                case IconKind.Pause: L(9, 6, 9, 18); L(15, 6, 15, 18); break;
                case IconKind.Play: FillPoly(8, 5, 19, 12, 8, 19); break;
                case IconKind.Fast: FillPoly(4, 6, 12, 12, 4, 18); FillPoly(12, 6, 20, 12, 12, 18); break;
                case IconKind.Faster: FillPoly(2, 7, 8, 12, 2, 17); FillPoly(9, 7, 15, 12, 9, 17); FillPoly(16, 7, 22, 12, 16, 17); break;
                case IconKind.Skip: FillPoly(5, 6, 14, 12, 5, 18); L(18, 6, 18, 18); break;
                case IconKind.Bell: L(6, 17, 6, 11, 7, 7.5f, 12, 5, 17, 7.5f, 18, 11, 18, 17, 6, 17); L(4.5f, 17, 19.5f, 17); L(10, 20, 14, 20); break;
                case IconKind.Close: L(6, 6, 18, 18); L(18, 6, 6, 18); break;
                case IconKind.Check: L(5, 12.5f, 10, 17.5f, 19, 7); break;
                case IconKind.Warn: Poly(12, 4, 21, 20, 3, 20); L(12, 10, 12, 14); Dot(12, 17, 1.2f); break;
                case IconKind.Heat: L(12, 3, 12, 14); Circ(12, 17.5f, 3.5f); L(15, 6, 17, 6); L(15, 9, 17, 9); break;
                case IconKind.Battery: Box(4, 7, 15, 10); L(21, 10, 21, 14); FillPoly(6, 9, 12, 9, 12, 15, 6, 15); break;
                case IconKind.Gear: Circ(12, 12, 3); for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4; L(12 + 6 * Mathf.Cos(a), 12 + 6 * Mathf.Sin(a), 12 + 9 * Mathf.Cos(a), 12 + 9 * Mathf.Sin(a)); } Circ(12, 12, 6); break;
                case IconKind.Save: Poly(4, 4, 17, 4, 20, 7, 20, 20, 4, 20); Box(8, 4, 7, 5); Box(7, 13, 10, 7); break;
                case IconKind.Trophy: L(8, 4, 16, 4, 16, 10, 14, 13.5f, 12, 14, 10, 13.5f, 8, 10, 8, 4); L(8, 6, 4.5f, 6, 5, 9, 8, 10); L(16, 6, 19.5f, 6, 19, 9, 16, 10); L(12, 14, 12, 18); L(8, 20, 16, 20); break;
                case IconKind.Plus: L(12, 5, 12, 19); L(5, 12, 19, 12); break;
                case IconKind.Arrow: L(5, 12, 19, 12); L(13, 6, 19, 12, 13, 18); break;
                case IconKind.Menu: L(4, 7, 20, 7); L(4, 12, 20, 12); L(4, 17, 20, 17); break;
                case IconKind.Wire: Dot(6, 18, 1.6f); L(5, 11, 7.5f, 11.3f, 10, 12.3f, 11.7f, 14, 12.7f, 16.5f, 13, 19); L(5, 5, 9.5f, 5.5f, 13.5f, 7.5f, 16.5f, 10.5f, 18.5f, 14.5f, 19, 19); break;
                case IconKind.More: Dot(5, 12, 1.9f); Dot(12, 12, 1.9f); Dot(19, 12, 1.9f); break;
                case IconKind.Dice: Box(4, 4, 16, 16); Dot(8.5f, 8.5f, 1.5f); Dot(15.5f, 8.5f, 1.5f); Dot(12, 12, 1.5f); Dot(8.5f, 15.5f, 1.5f); Dot(15.5f, 15.5f, 1.5f); break;
                case IconKind.Back: L(15, 5, 8, 12, 15, 19); break;
            }
        }
    }
}
