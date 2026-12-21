using System.Collections.Generic;
using DeviceForge.Core;
using UnityEngine;

namespace DeviceForge.Client
{
    /// <summary>What a key on the front face is (picks its legend cell in the key atlas).</summary>
    public enum KeyLegend
    {
        D0 = 0, D1, D2, D3, D4, D5, D6, D7, D8, D9, Star, Hash, Call, End, Soft, Nav, Select, Blank
    }

    /// <summary>One key on the front face, in millimetres from the top-left corner of the body.</summary>
    public struct KeySpec
    {
        public Rect R;
        public KeyLegend Legend;
        public float Depth;      // how far it stands proud of the front face
        public bool Round;
        public int Order;        // backlight ripple order (top-left to bottom-right)
    }

    /// <summary>
    /// The front-face plan of a handset, computed from a Design in millimetres (x from the left edge,
    /// y from the top edge). Pure layout: DeviceRig turns it into meshes. Follows §5.2 and §5.5: the
    /// keypad zone sits at the bottom, the board starts 5 mm below the top, the screen is 3:4 portrait.
    /// </summary>
    public sealed class DeviceLayout
    {
        public float W, H, T;            // body, mm
        public float Radius, Bevel;      // corner radius in plan, round bevel on the faces
        public float FlatL, FlatR, FlatT, FlatB;   // the flat part of the front face
        public int Input, DisplayTier;
        public Rect Screen, Glass, Earpiece;
        public Vector2 Logo; public float LogoD;
        public float KeypadTop;
        public readonly List<KeySpec> Keys = new List<KeySpec>();
        public float AntennaX;           // centre of the stub antenna on the top edge
        public bool Slider;
        public int Cols, Rows;
        public float BoardX, BoardY;     // top-left of the board grid (cell 8 mm)

        public static DeviceLayout From(Design d)
        {
            var L = new DeviceLayout();
            L.W = Mathf.Clamp((float)d.W, 30, 90);
            L.H = Mathf.Clamp((float)d.H, 70, 180);
            L.T = Mathf.Clamp((float)d.T, 6, 32);
            L.Input = Mathf.Clamp(d.Input, 0, 2);
            L.DisplayTier = Mathf.Max(1, d.DisplayTier);
            L.Radius = Mathf.Min(L.W * 0.21f, 11f);
            L.Bevel = Mathf.Min(L.T * 0.26f, 4.6f);
            float m = L.Bevel + 1.4f;
            L.FlatL = m; L.FlatR = L.W - m; L.FlatT = L.Bevel + 0.6f; L.FlatB = L.H - L.Bevel - 0.8f;
            float flatW = L.FlatR - L.FlatL;

            // ---- keypad zone at the bottom (§5.3 Input: 40 / 28 / 20 mm)
            float zone = (float)Defs.InputZoneMm[L.Input];
            L.KeypadTop = L.H - 5f - zone;
            L.Slider = L.Input == (int)InputKind.Slider;
            BuildKeypad(L, zone, flatW);

            // ---- screen: 3:4 portrait from the diagonal, in the upper part under a glass window
            float diagMm = (float)d.Diagonal * 25.4f;
            float sw = Mathf.Min(diagMm * (float)Defs.DisplayAspectW, flatW - 1.6f);
            float sh = diagMm * (float)Defs.DisplayAspectH;
            float side = Mathf.Clamp((flatW + 2f - sw) * 0.5f, 0.8f, 2.4f);
            float gw = sw + side * 2f, gh = sh + 6.5f;
            float earY = L.FlatT + 2.2f;
            L.Earpiece = new Rect(L.W * 0.5f - 5f, earY - 0.85f, 10f, 1.7f);
            float glassTopMin = earY + 2.6f;
            float bandBottom = L.KeypadTop - 1.5f;
            float spare = bandBottom - glassTopMin - gh;
            float glassTop = glassTopMin + Mathf.Max(0f, spare - 8f) * 0.42f;
            float maxBottom = L.KeypadTop - 0.8f;
            if (glassTop + gh > maxBottom)
            {
                // A screen at the fit limit (§5.5 rule 5): thin the glass border, then slide it up under the earpiece.
                gh = Mathf.Max(sh + 1.6f, maxBottom - glassTop);
                glassTop = Mathf.Max(L.FlatT, maxBottom - gh);
                if (glassTop < earY + 1.2f) L.Earpiece = new Rect(L.Earpiece.x, Mathf.Max(1.2f, glassTop - 2.2f), L.Earpiece.width, 1.4f);
            }
            L.Glass = new Rect(L.W * 0.5f - gw * 0.5f, glassTop, gw, gh);
            L.Screen = new Rect(L.W * 0.5f - sw * 0.5f, glassTop + (gh - sh) * 0.46f, sw, sh);

            // ---- company mark: under the glass if there is room, otherwise beside the earpiece
            float gap = L.KeypadTop - L.Glass.yMax;
            if (gap >= 4.5f) { L.LogoD = Mathf.Min(3.2f, gap * 0.45f); L.Logo = new Vector2(L.W * 0.5f, L.Glass.yMax + gap * 0.5f); }
            else { L.LogoD = 2.2f; L.Logo = new Vector2(L.W * 0.5f + 9f, earY); }

            // ---- board grid (§5.2) and the antenna over the radio
            L.Cols = Bench.Cols(d); L.Rows = Bench.Rows(d);
            L.BoardX = (L.W - L.Cols * (float)Defs.CellMm) * 0.5f;
            L.BoardY = 5f;
            float ax = L.W - L.Radius - 4f;
            foreach (var p in d.Parts)
                if (p.Kind == (int)PartKind.Radio && p.Y == 0) { ax = L.BoardX + (p.X + p.W * 0.5f) * (float)Defs.CellMm; break; }
            L.AntennaX = Mathf.Clamp(ax, L.Radius + 3.6f, Mathf.Max(L.Radius + 3.6f, L.W - L.Radius - 3.6f));
            return L;
        }

        private static void BuildKeypad(DeviceLayout L, float zone, float flatW)
        {
            float top = L.KeypadTop + 0.6f, bottom = Mathf.Min(L.FlatB, L.H - 4.2f);
            float usable = bottom - top;
            bool full = L.Input == (int)InputKind.FullKeypad;
            float navRow = L.Slider ? usable : usable * (full ? 0.35f : 0.37f);
            float gapK = full ? 1.2f : 0.9f;
            float depth = full ? 1.5f : 1.1f;
            int order = 0;

            // Navigation row: soft keys over call/end on each side, the round nav pad in the middle.
            float navD = Mathf.Min(navRow - 0.4f, flatW * 0.34f);
            float cx = L.W * 0.5f, cy = top + navRow * 0.5f;
            float sideW = (flatW - navD) * 0.5f - 1.6f;
            float half = (navRow - gapK) * 0.5f;
            float softH = Mathf.Min(half, full ? 4.6f : 3.6f);
            var softL = new Rect(L.FlatL, cy - half * 0.5f - gapK * 0.5f - softH * 0.5f, sideW, softH);
            var softR = new Rect(L.FlatR - sideW, softL.y, sideW, softH);
            var callR = new Rect(L.FlatL, cy + gapK * 0.5f + half * 0.5f - softH * 0.5f, sideW, softH);
            var endR = new Rect(L.FlatR - sideW, callR.y, sideW, softH);
            Add(L, softL, KeyLegend.Soft, depth, false, order++);
            Add(L, new Rect(cx - navD * 0.5f, cy - navD * 0.5f, navD, navD), KeyLegend.Nav, depth * 0.8f, true, order++);
            Add(L, softR, KeyLegend.Soft, depth, false, order++);
            Add(L, callR, KeyLegend.Call, depth, false, order++);
            float sel = navD * 0.4f;
            Add(L, new Rect(cx - sel * 0.5f, cy - sel * 0.5f, sel, sel), KeyLegend.Select, depth * 1.35f, true, order);
            Add(L, endR, KeyLegend.End, depth, false, order++);
            if (L.Slider) return;

            // Number grid: 4 rows x 3 columns.
            float gTop = top + navRow + gapK;
            float gH = bottom - gTop;
            float pitchX = flatW / 3f, pitchY = gH / 4f;
            KeyLegend[] legends = { KeyLegend.D1, KeyLegend.D2, KeyLegend.D3, KeyLegend.D4, KeyLegend.D5, KeyLegend.D6, KeyLegend.D7, KeyLegend.D8, KeyLegend.D9, KeyLegend.Star, KeyLegend.D0, KeyLegend.Hash };
            for (int r = 0; r < 4; r++)
                for (int c = 0; c < 3; c++)
                {
                    var rect = new Rect(L.FlatL + c * pitchX + gapK * 0.5f, gTop + r * pitchY + gapK * 0.5f, pitchX - gapK, pitchY - gapK);
                    Add(L, rect, legends[r * 3 + c], depth, false, order + r + c);
                }
        }

        private static void Add(DeviceLayout L, Rect r, KeyLegend legend, float depth, bool round, int order)
        {
            if (r.width < 1f || r.height < 1f) return;
            L.Keys.Add(new KeySpec { R = r, Legend = legend, Depth = depth, Round = round, Order = order });
        }
    }
}
