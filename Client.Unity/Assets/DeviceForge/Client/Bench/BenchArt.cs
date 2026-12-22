using System;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>Colours and Painter2D pieces shared by the board, the parts shelf and the gauges.</summary>
    public static class BenchArt
    {
        /// <summary>The dark bay the battery cells sit in.</summary>
        public static readonly Color Bay = Theme.Hex(0x14243A);

        private static readonly Color[] PartColors = { ArtKeys.Silicon, ArtKeys.RadioC, ArtKeys.Assembly, ArtKeys.Extras, Theme.Hex(0xB23C6A) };

        /// <summary>A part's colour: its tile on the shelf and its plate on the board.</summary>
        public static Color PartAccent(PartKind k) { return PartColors[Mathf.Clamp((int)k, 0, PartColors.Length - 1)]; }

        /// <summary>The colour of a battery cell by chemistry: nickel green, lithium blue, slim lithium pale blue.</summary>
        public static Color CellTint(int tier) { return tier <= 1 ? Theme.Hex(0x7BD23F) : tier <= 3 ? Theme.Blue : Theme.Hex(0x8FD0FF); }

        public static Color A(Color c, float a) { return new Color(c.r, c.g, c.b, a); }

        public static void Rect(Painter2D p, Rect r, Color c)
        {
            p.fillColor = c;
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin, r.yMin)); p.LineTo(new Vector2(r.xMax, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMax)); p.LineTo(new Vector2(r.xMin, r.yMax));
            p.ClosePath();
            p.Fill();
        }

        public static void Dashed(Painter2D p, Vector2 a, Vector2 b, Color c, float w, float dash = 6, float gap = 4)
        {
            float len = Vector2.Distance(a, b);
            if (len < 0.5f) return;
            Vector2 dir = (b - a) / len;
            p.strokeColor = c; p.lineWidth = w; p.lineCap = LineCap.Butt;
            for (float t = 0; t < len; t += dash + gap)
            {
                p.BeginPath();
                p.MoveTo(a + dir * t);
                p.LineTo(a + dir * Mathf.Min(len, t + dash));
                p.Stroke();
            }
        }

        public static void DashedRect(Painter2D p, Rect r, Color c, float w, float dash = 6, float gap = 4)
        {
            Dashed(p, new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), c, w, dash, gap);
            Dashed(p, new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), c, w, dash, gap);
            Dashed(p, new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax), c, w, dash, gap);
            Dashed(p, new Vector2(r.xMin, r.yMax), new Vector2(r.xMin, r.yMin), c, w, dash, gap);
        }

        /// <summary>Diagonal hatching inside a square-ish cell (dead space, §5.5 rule 11).</summary>
        public static void Hatch(Painter2D p, Rect r, Color c, float step = 7, float w = 1.2f)
        {
            p.strokeColor = c; p.lineWidth = w; p.lineCap = LineCap.Butt;
            float sw = r.width, sh = r.height;
            for (float k = step; k < sw + sh; k += step)
            {
                float u0 = Mathf.Max(0, k - sh), u1 = Mathf.Min(sw, k);
                if (u1 <= u0) continue;
                p.BeginPath();
                p.MoveTo(new Vector2(r.xMin + u0, r.yMax - (k - u0)));
                p.LineTo(new Vector2(r.xMin + u1, r.yMax - (k - u1)));
                p.Stroke();
            }
        }

        /// <summary>A soft glow line: three strokes, wide and faint to thin and bright.</summary>
        public static void Glow(Painter2D p, Vector2 a, Vector2 b, Color c, float strength = 1)
        {
            p.lineCap = LineCap.Round;
            float[] widths = { 14, 8, 3 };
            float[] alphas = { 0.12f, 0.28f, 0.95f };
            for (int i = 0; i < 3; i++)
            {
                p.strokeColor = A(c, alphas[i] * strength);
                p.lineWidth = widths[i];
                p.BeginPath(); p.MoveTo(a); p.LineTo(b); p.Stroke();
            }
        }

        /// <summary>A battery cell coming alive over the drawn battery: 0 = still dark, flashing as it lights, 1 = as drawn.</summary>
        public static void FloodCell(Painter2D p, Rect r, float k)
        {
            if (k >= 1) return;
            if (k <= 0) { Drawn.FillRoundRect(p, r, 4, Bay); return; }
            Drawn.FillRoundRect(p, r, 4, A(Theme.Hex(0xCFE2FF), 0.85f * (1 - k)));
        }

        // ---------------------------------------------------------------- picture elements

        /// <summary>The phone's shell in a colour: the white shell multiplied by it, and the shine on top.</summary>
        public sealed class ShellPic : VisualElement
        {
            private readonly Picture _tint;

            public ShellPic(float size, Color c)
            {
                pickingMode = PickingMode.Ignore;
                style.width = size; style.height = size;
                style.flexShrink = 0;
                _tint = new Picture("parts/shell_tint", size, size) { Tint = c };
                var shine = new Picture("parts/shell_shine", size, size);
                shine.style.position = Position.Absolute;
                shine.style.left = 0; shine.style.top = 0;
                Add(_tint);
                Add(shine);
            }

            public void SetColor(Color c) { _tint.Tint = c; }
        }

        /// <summary>A still of a design as it really looks (the 3D studio's thumbnail), or its shell when there is no studio.</summary>
        public static VisualElement Phone(Design d, float size)
        {
            var shell = Theme.Shells[Mathf.Clamp(d.ShellColor, 0, Theme.Shells.Length - 1)];
            var app = GameApp.I;
            var tex = app != null && app.Preview != null ? app.Preview.Thumbnail(d, shell, 256) : null;
            if (tex == null) return new ShellPic(size, shell);
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.style.width = size; e.style.height = size;
            e.style.flexShrink = 0;
            e.style.backgroundImage = new StyleBackground(tex);
            e.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            e.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
            e.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            e.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            return e;
        }
    }

    /// <summary>
    /// A flat front view of the design, used only when the 3D studio is not running (compile checks,
    /// headless tools). In the game the turntable RenderTexture takes its place.
    /// </summary>
    public sealed class BenchShellSketch : Drawn
    {
        private readonly Func<Design> _design;

        public BenchShellSketch(Func<Design> design)
        {
            _design = design;
            pickingMode = PickingMode.Ignore;
            schedule.Execute(Redraw).Every(250);
        }

        protected override void Draw(Painter2D p, Rect r)
        {
            var d = _design();
            if (d == null) return;
            float s = Mathf.Min(r.width * 0.8f / (float)d.W, r.height * 0.84f / (float)d.H);
            float w = (float)d.W * s, h = (float)d.H * s;
            var body = new Rect(r.center.x - w / 2, r.center.y - h / 2, w, h);
            var shell = Theme.Shells[Mathf.Clamp(d.ShellColor, 0, Theme.Shells.Length - 1)];
            FillRoundRect(p, new Rect(body.x + 3, body.y + 5, w, h), w * 0.16f, new Color(0, 0, 0, 0.4f));
            FillRoundRect(p, body, w * 0.16f, shell);
            FillRoundRect(p, new Rect(body.x + 2, body.y + 2, w - 4, h * 0.4f), w * 0.15f, new Color(1, 1, 1, 0.06f));
            double diag = Math.Max(Defs.MinDiagonal, d.Diagonal);
            float sw = (float)Bench.ScreenWidthMm(diag) * s, sh = (float)Bench.ScreenHeightMm(diag) * s;
            var scr = new Rect(body.center.x - sw / 2, body.y + 7 * s, sw, sh);
            FillRoundRect(p, new Rect(scr.x - 3, scr.y - 3, sw + 6, sh + 6), 4, Theme.Well);
            FillRoundRect(p, scr, 2, d.DisplayTier >= 3 ? Theme.Hex(0x23407A) : Theme.Hex(0x6E8F4E));
            float zone = (float)Defs.InputZoneMm[Mathf.Clamp(d.Input, 0, 2)] * s;
            var kp = new Rect(body.x + 4 * s, body.yMax - 5 * s - zone, w - 8 * s, zone);
            int rows = d.Input == 0 ? 5 : 4;
            for (int y = 0; y < rows && d.Input != 2; y++)
                for (int x = 0; x < 3; x++)
                    FillRoundRect(p, new Rect(kp.x + x * kp.width / 3 + 2, kp.y + y * kp.height / rows + 1.5f, kp.width / 3 - 4, kp.height / rows - 3), 3, new Color(0, 0, 0, 0.25f));
        }
    }
}
