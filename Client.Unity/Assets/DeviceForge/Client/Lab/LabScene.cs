using System.Collections.Generic;
using UnityEngine;

namespace DeviceForge.Client.Lab
{
    /// <summary>
    /// The lab illustration (GAME_DESIGN §11.2, §14.1, §14.4): flat three-quarter vector art on a
    /// 1200 x 900 canvas, key light from the desk lamp upper left, cool rim from the window on the
    /// right. Drawn in layers: Room (walls, window, wall props), Props (benches and what is on them),
    /// Light (the lamp's glow, flickered by opacity), Fx (motes, smoke, LEDs) and a vignette.
    /// Tier 1 is the Garage, tier 2 and up the Workshop.
    /// </summary>
    public static partial class LabScene
    {
        public const float W = 1200, H = 900;
        // the room: back wall from x 190 to the right edge, ceiling line y 70, floor line y 650
        public const float WallX = 190, CeilY = 70, FloorY = 650;
        private static readonly Vector2 Vp = new Vector2(700, 420);

        private static Color Hex(int rgb, float a = 1f) { return Sk.Hex((uint)rgb, a); }
        private static Color A(Color c, float a) { return Sk.A(c, a); }
        private static readonly Color Black = new Color(0, 0, 0, 1);
        private static readonly Color White = new Color(1, 1, 1, 1);

        /// <summary>A point on the left wall: u across (0 at the canvas edge, 1 at the corner), v down (0 ceiling, 1 floor).</summary>
        public static Vector2 LW(float u, float v)
        {
            var top = Vector2.Lerp(new Vector2(0, -60), new Vector2(WallX, CeilY), u);
            var bot = Vector2.Lerp(new Vector2(0, 736), new Vector2(WallX, FloorY), u);
            return Vector2.Lerp(top, bot, v);
        }

        // ---------------------------------------------------------------- layout per tier

        public static LampGeo Lamp(LabModel m)
        {
            var g = new LampGeo();
            if (m.Workshop) { g.Pivot = new Vector2(372, 338); g.Aim = new Vector2(440, 570); g.PoolRx = 190; g.PoolRy = 30; }
            else { g.Pivot = new Vector2(552, 326); g.Aim = new Vector2(628, 572); g.PoolRx = 230; g.PoolRy = 34; }
            var d = (g.Aim - g.Pivot).normalized;
            var n = new Vector2(-d.y, d.x);
            g.Mouth = g.Pivot + d * 46;
            g.M1 = g.Mouth + n * 30;
            g.M2 = g.Mouth - n * 30;
            if (g.M1.x > g.M2.x) { var t = g.M1; g.M1 = g.M2; g.M2 = t; }
            return g;
        }

        public static Rect WindowRect(LabModel m) { return m.Workshop ? new Rect(890, 108, 270, 250) : new Rect(930, 150, 210, 220); }

        public static List<LabHot> Hotspots(LabModel m)
        {
            var list = new List<LabHot>();
            if (m.Workshop)
            {
                list.Add(new LabHot { Spot = LabSpot.Bench, Area = new Rect(222, 500, 420, 300), Layer = 1 });
                list.Add(new LabHot { Spot = LabSpot.Research, Area = new Rect(582, 110, 286, 222), Layer = 0 });
                list.Add(new LabHot { Spot = LabSpot.Products, Area = new Rect(592, 344, 280, 136), Layer = 0 });
                list.Add(new LabHot { Spot = LabSpot.Offers, Area = new Rect(1030, 540, 150, 210), Layer = 1 });
            }
            else
            {
                list.Add(new LabHot { Spot = LabSpot.Bench, Area = new Rect(368, 500, 522, 310), Layer = 1 });
                list.Add(new LabHot { Spot = LabSpot.Research, Area = new Rect(198, 160, 156, 512), Layer = 0 });
                list.Add(new LabHot { Spot = LabSpot.Products, Area = new Rect(646, 242, 262, 106), Layer = 0 });
                list.Add(new LabHot { Spot = LabSpot.Offers, Area = new Rect(896, 540, 148, 200), Layer = 1 });
            }
            return list;
        }

        public static List<LabText> Texts(LabModel m)
        {
            var list = new List<LabText>();
            var ink = Hex(0x2A2622);
            int mi = Mathf.Clamp(m.Month, 0, 11);
            var cal = CalendarPos(m);
            list.Add(new LabText { X = cal.x + 6, Y = cal.y + 12, Text = LabModel.MonthNames[mi] + " " + m.Year, Size = 9.5f, Color = ink, Layer = 0, Bold = true });
            if (m.Workshop)
            {
                var marker = Hex(0x22336A);
                for (int i = 0; i < 6; i++)
                    list.Add(new LabText { X = 600, Y = 133 + i * 28, Text = m.TrackShort[i], Size = 12f, Color = marker, Layer = 0, Bold = true, Rotate = -1.5f });
            }
            if (m.Shelf.Count == 0)
            {
                var sh = ShelfRange(m);
                list.Add(new LabText { X = sh.x + 18, Y = sh.y - 28, Text = "first device goes here", Size = 11f, Color = Hex(0xCFC6B4, 0.55f), Layer = 0, Rotate = -2f });
            }
            if (m.ShelfMore > 0)
            {
                var sh = ShelfRange(m);
                list.Add(new LabText { X = sh.z - 34, Y = sh.y + 10, Text = "+" + m.ShelfMore, Size = 11f, Color = Hex(0xCFC6B4, 0.8f), Layer = 0, Bold = true });
            }
            return list;
        }

        /// <summary>How many devices fit on the shelf (the newest are shown).</summary>
        public static int ShelfCapacity(LabModel m) { return m.Workshop ? 8 : 5; }

        private static Vector2 CalendarPos(LabModel m) { return m.Workshop ? new Vector2(486, 162) : new Vector2(630, 118); }

        /// <summary>The device shelf: x0, plank y, x1.</summary>
        private static Vector3 ShelfRange(LabModel m) { return m.Workshop ? new Vector3(600, 468, 862) : new Vector3(656, 334, 900); }

        // ---------------------------------------------------------------- room layer

        public static void Room(ILabPen pen, LabModel m)
        {
            var k = new Sk(pen);
            var g = LabGrade.For(m.Era);

            // ceiling, back wall, floor
            k.RectGrad(0, 0, W, CeilY + 2, g.T(Hex(0x090B0F)), g.T(Hex(0x101217)), 6);
            if (m.Workshop) BrickWall(k, g); else BlockWall(k, g);
            Floor(k, g, m);
            LeftWall(k, g, m);

            // ambient occlusion: wall-ceiling, wall-floor, the corner
            k.RectGrad(WallX, CeilY, W - WallX, 46, A(Black, 0.45f), A(Black, 0f), 10);
            k.RectGrad(WallX, FloorY - 70, W - WallX, 70, A(Black, 0f), A(Black, 0.32f), 10);
            k.RectGrad(WallX, CeilY, 44, FloorY - CeilY, A(Black, 0.40f), A(Black, 0f), 10, true);
            // baseboard
            k.Rect(WallX, FloorY - 9, W - WallX, 9, g.T(Hex(0x1E1C1A)));
            k.Line(WallX, FloorY - 9, W, FloorY - 9, A(White, 0.05f), 1);
            k.Line(WallX, FloorY, W, FloorY, A(Black, 0.6f), 1.5f);

            var win = WindowRect(m);
            Window(k, g, win, m.Workshop ? 3 : 2, m.Workshop ? 3 : 2, m.Workshop);
            // the window's cool light on the wall under it
            k.Glow(win.center.x + 10, win.yMax + 90, win.width * 0.75f, 120, A(g.Rim, 0.07f), 12);

            if (m.Workshop)
            {
                Pegboard(k, g, new Rect(212, 146, 350, 292), true, m);
                Whiteboard(k, g, m);
                DeviceShelf(k, g, m, true);
            }
            else
            {
                Shelving(k, g);
                Pegboard(k, g, new Rect(352, 186, 262, 214), false, m);
                DeviceShelf(k, g, m, false);
                // wall socket behind the bench
                k.RRect(368, 606, 18, 24, 3, g.T(Hex(0x3A3B3C)));
                k.Circle(377, 613, 1.6f, A(Black, 0.8f)); k.Circle(377, 623, 1.6f, A(Black, 0.8f));
            }
        }

        /// <summary>
        /// The parts of the room that follow the game week by week: the calendar, the whiteboard's
        /// research marks, the devices and trophies on the shelf, the Expo flyer and the red note.
        /// A separate thin layer, so the heavy walls are not repainted every week.
        /// </summary>
        public static void RoomLive(ILabPen pen, LabModel m)
        {
            var k = new Sk(pen);
            var g = LabGrade.For(m.Era);
            Calendar(k, g, m);
            if (m.Workshop) WhiteboardMarks(k, m);
            ShelfItems(k, g, m);
            if (m.ExpoInvite) ExpoFlyer(k, m.Workshop ? new Vector2(444, 368) : new Vector2(562, 214));
            if (m.DilemmaOpen) Sticky(k, m.Workshop ? new Vector2(212 + 350 - 52, 146 + 292 - 58) : new Vector2(352 + 14, 186 + 214 - 56));
        }

        private static void BlockWall(Sk k, LabGrade g)
        {
            // painted cinder block, warmer and a touch lighter toward the bench
            k.RectGrad(WallX, CeilY, W - WallX, FloorY - CeilY, g.T(Hex(0x1A1C21)), g.T(Hex(0x24221F)), 24);
            k.RectGrad(WallX, CeilY, W - WallX, FloorY - CeilY, A(Hex(0x2C2620), 0.0f), A(Hex(0x2C2620), 0.35f), 12, true);
            float bh = 32, bw = 84;
            int row = 0;
            for (float y = CeilY + 8; y < FloorY - 9; y += bh, row++)
            {
                k.Line(WallX, y, W, y, A(Black, 0.22f), 1.3f);
                k.Line(WallX, y + 1.4f, W, y + 1.4f, A(White, 0.025f), 1f);
                float off = (row % 2 == 0) ? 0 : bw / 2;
                for (float x = WallX + off; x < W; x += bw)
                {
                    k.Line(x, y, x, Mathf.Min(y + bh, FloorY - 9), A(Black, 0.18f), 1.3f, false);
                    // an occasional chipped or stained block
                    float h = Sk.Hash((int)(x * 7 + y * 131));
                    if (h > 0.86f) k.Rect(x + 2, y + 2, bw - 4, bh - 3, A(Black, 0.06f + 0.06f * (h - 0.86f) * 7));
                    else if (h < 0.06f) k.Rect(x + 2, y + 2, bw - 4, bh - 3, A(White, 0.02f));
                }
            }
        }

        private static void BrickWall(Sk k, LabGrade g)
        {
            k.RectGrad(WallX, CeilY, W - WallX, FloorY - CeilY, g.T(Hex(0x2A1E1B)), g.T(Hex(0x35261F)), 24);
            float bh = 18, bw = 46;
            int row = 0;
            for (float y = CeilY + 4; y < FloorY - 9; y += bh, row++)
            {
                float off = (row % 2 == 0) ? 0 : bw / 2;
                for (float x = WallX + off - bw; x < W; x += bw)
                {
                    float h = Sk.Hash((int)(x * 13 + y * 97));
                    float x0 = Mathf.Max(WallX, x + 1.5f), x1 = Mathf.Min(W, x + bw - 1.5f);
                    if (x1 - x0 < 2) continue;
                    if (h > 0.62f) k.Rect(x0, y + 1.5f, x1 - x0, bh - 3, A(Black, 0.05f + 0.12f * (h - 0.62f)));
                    else if (h < 0.18f) k.Rect(x0, y + 1.5f, x1 - x0, bh - 3, A(Hex(0x8A4A34), 0.08f));
                    if (x > WallX) k.Line(x, y, x, Mathf.Min(y + bh, FloorY - 9), A(Hex(0x0E0A08), 0.45f), 1.4f, false);
                }
                k.Line(WallX, y, W, y, A(Hex(0x0E0A08), 0.5f), 1.6f);
                k.Line(WallX, y + 1.6f, W, y + 1.6f, A(Hex(0x8C6A55), 0.06f), 1f);
            }
        }

        private static void Floor(Sk k, LabGrade g, LabModel m)
        {
            k.RectGrad(0, FloorY, W, H - FloorY, g.T(Hex(m.Workshop ? 0x2A2B2C : 0x27251F)), g.T(Hex(0x101113)), 14, false, 0.8f);
            // slab joints converging on the vanishing point
            for (float bx = -700; bx <= 2100; bx += 330)
            {
                float t = (FloorY - Vp.y) / (H - Vp.y);
                float sx = Vp.x + (bx - Vp.x) * t;
                k.Line(sx, FloorY, bx, H, A(Black, 0.28f), 1.4f);
                k.Line(sx + 1.2f, FloorY, bx + 2, H, A(White, 0.018f), 1f);
            }
            foreach (float y in new[] { 676f, 724f, 806f })
            {
                k.Line(0, y, W, y, A(Black, 0.24f), 1.3f);
                k.Line(0, y + 1.3f, W, y + 1.3f, A(White, 0.015f), 1f);
            }
            // stains
            k.Glow(760, 842, 120, 22, A(Black, 0.22f), 8);
            k.Glow(300, 700, 70, 12, A(Black, 0.18f), 8);
            if (m.Workshop)
            {
                // a worn rubber mat in front of the main bench
                k.Poly(A(Hex(0x14161A), 0.9f), 230, 690, 640, 690, 680, 790, 200, 790);
                for (float x = 240; x < 650; x += 14) k.Line(x, 692, x - 22 + (x - 240) * 0.11f, 788, A(White, 0.025f), 1f);
            }
        }

        private static void LeftWall(Sk k, LabGrade g, LabModel m)
        {
            var a = LW(0, 0); var b = LW(1, 0); var c = LW(1, 1); var d = LW(0, 1);
            Color far = g.T(Hex(m.Workshop ? 0x1E1716 : 0x121418)), near = g.T(Hex(m.Workshop ? 0x2A1F1B : 0x1B1C20));
            k.QuadGrad(a.x, a.y, b.x, b.y, c.x, c.y, d.x, d.y, far, near, 12, true);
            // the corner edge
            k.Line(WallX, CeilY, WallX, FloorY, A(White, 0.035f), 1.5f);
            k.Line(d.x, d.y, c.x, c.y, A(Black, 0.6f), 2f);

            if (m.Workshop)
            {
                SteelDoor(k, g);
            }
            else
            {
                RollerDoor(k, g);
            }
        }

        private static void Q(Sk k, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color col) { k.Poly(col, a.x, a.y, b.x, b.y, c.x, c.y, d.x, d.y); }

        private static void RollerDoor(Sk k, LabGrade g)
        {
            float u0 = 0.10f, u1 = 0.86f, v0 = 0.20f, v1 = 0.985f;
            // header box and guide rails
            Q(k, LW(u0 - 0.04f, v0 - 0.07f), LW(u1 + 0.04f, v0 - 0.07f), LW(u1 + 0.04f, v0), LW(u0 - 0.04f, v0), g.T(Hex(0x1A1D22)));
            Q(k, LW(u0 - 0.04f, v0 - 0.07f), LW(u1 + 0.04f, v0 - 0.07f), LW(u1 + 0.04f, v0 - 0.06f), LW(u0 - 0.04f, v0 - 0.06f), A(White, 0.05f));
            int n = 17;
            for (int i = 0; i < n; i++)
            {
                float a0 = Mathf.Lerp(v0, v1, (float)i / n), a1 = Mathf.Lerp(v0, v1, (float)(i + 1) / n);
                float am = Mathf.Lerp(a0, a1, 0.55f);
                var top = g.T(Hex(0x3C434F)); var bot = g.T(Hex(0x242932));
                var p0 = LW(u0, a0); var p1 = LW(u1, a0); var p2 = LW(u1, am); var p3 = LW(u0, am);
                k.QuadGrad(p0.x, p0.y, p1.x, p1.y, p2.x, p2.y, p3.x, p3.y, top, Color.Lerp(top, bot, 0.5f), 3);
                var q2 = LW(u1, a1); var q3 = LW(u0, a1);
                k.QuadGrad(p3.x, p3.y, p2.x, p2.y, q2.x, q2.y, q3.x, q3.y, Color.Lerp(top, bot, 0.5f), bot, 3);
                var s0 = LW(u0, a1); var s1 = LW(u1, a1);
                k.Line(s0.x, s0.y, s1.x, s1.y, A(Black, 0.55f), 1.2f);
            }
            // light toward the corner (the lamp is far right): a soft horizontal sheen
            var h0 = LW(u0, v0); var h1 = LW(u1, v0); var h2 = LW(u1, v1); var h3 = LW(u0, v1);
            k.QuadGrad(h0.x, h0.y, h1.x, h1.y, h2.x, h2.y, h3.x, h3.y, A(Black, 0.22f), A(Hex(0x8C6A40), 0.10f), 10, true);
            // guide rails
            k.Line(LW(u0, v0).x, LW(u0, v0).y, LW(u0, 1).x, LW(u0, 1).y, g.T(Hex(0x101216)), 5);
            k.Line(LW(u1, v0).x, LW(u1, v0).y, LW(u1, 1).x, LW(u1, 1).y, g.T(Hex(0x101216)), 6);
            k.Line(LW(u1, v0).x + 2, LW(u1, v0).y, LW(u1, 1).x + 2, LW(u1, 1).y, A(White, 0.06f), 1.2f);
            // handle
            var hc = LW(0.5f, 0.93f);
            k.RRect(hc.x - 9, hc.y - 3, 18, 6, 2, g.T(Hex(0x0F1114)));
            k.Line(hc.x - 8, hc.y - 3, hc.x + 8, hc.y - 3, A(White, 0.10f), 1);
            // the street light leaking under the door
            var l0 = LW(u0, v1); var l1 = LW(u1, v1); var l2 = LW(u1, 1); var l3 = LW(u0, 1);
            Q(k, l0, l1, l2, l3, A(Sk.Lift(g.Rim, 0.35f), 0.65f));
            var lc = Vector2.Lerp(l3, l2, 0.5f);
            k.Glow(lc.x + 70, lc.y + 34, 170, 46, A(g.Rim, 0.16f), 12);
            k.Glow(lc.x + 30, lc.y + 12, 90, 14, A(g.Rim, 0.18f), 8);
        }

        private static void SteelDoor(Sk k, LabGrade g)
        {
            float u0 = 0.30f, u1 = 0.74f, v0 = 0.34f;
            Q(k, LW(u0 - 0.03f, v0 - 0.025f), LW(u1 + 0.03f, v0 - 0.025f), LW(u1 + 0.03f, 1), LW(u0 - 0.03f, 1), g.T(Hex(0x0F1114)));
            var a = LW(u0, v0); var b = LW(u1, v0); var c = LW(u1, 1); var d = LW(u0, 1);
            k.QuadGrad(a.x, a.y, b.x, b.y, c.x, c.y, d.x, d.y, g.T(Hex(0x2A3038)), g.T(Hex(0x3A414B)), 10, true);
            // wired-glass window
            Q(k, LW(u0 + 0.12f, v0 + 0.08f), LW(u1 - 0.12f, v0 + 0.08f), LW(u1 - 0.12f, v0 + 0.30f), LW(u0 + 0.12f, v0 + 0.30f), A(g.Rim, 0.30f));
            for (int i = 1; i < 4; i++)
            {
                float uu = Mathf.Lerp(u0 + 0.12f, u1 - 0.12f, i / 4f);
                var p = LW(uu, v0 + 0.08f); var q = LW(uu, v0 + 0.30f);
                k.Line(p.x, p.y, q.x, q.y, A(Black, 0.4f), 0.8f);
            }
            // push bar
            var b0 = LW(u0 + 0.04f, 0.70f); var b1 = LW(u1 - 0.04f, 0.70f);
            k.Line(b0.x, b0.y, b1.x, b1.y, g.T(Hex(0x8F969F)), 4);
            k.Line(b0.x, b0.y - 2, b1.x, b1.y - 2, A(White, 0.25f), 1);
            // the exit sign above it, glowing green
            var s = LW((u0 + u1) / 2, v0 - 0.08f);
            k.Glow(s.x, s.y, 50, 30, A(Hex(0x3DDC97), 0.22f), 10);
            k.RRect(s.x - 18, s.y - 7, 36, 14, 2, Hex(0x1E7A50));
            k.RRect(s.x - 15, s.y - 4.5f, 30, 9, 1.5f, Hex(0x5BF0AE));
            // fire extinguisher by the corner
            var e = LW(0.88f, 0.74f);
            k.Ellipse(e.x + 2, LW(0.88f, 1).y - 4, 14, 4, A(Black, 0.4f));
            k.RRect(e.x - 9, e.y, 18, 52, 8, Hex(0x9E2B22));
            k.RRect(e.x - 7, e.y + 4, 5, 42, 3, A(White, 0.18f));
            k.RRect(e.x - 5, e.y - 9, 10, 10, 2, Hex(0x2A2A2A));
            k.Curve(e.x + 4, e.y - 6, e.x + 18, e.y - 2, e.x + 16, e.y + 22, e.x + 9, e.y + 30, Hex(0x1A1A1A), 2.5f);
            k.Rect(e.x - 9, e.y + 18, 18, 10, Hex(0xE8E1D0, 0.85f));
        }

        // ---------------------------------------------------------------- window

        private static void Window(Sk k, LabGrade g, Rect r, int cols, int rows, bool steel)
        {
            float x = r.x, y = r.y, w = r.width, h = r.height;
            // recess shadow
            k.RRect(x - 12, y - 12, w + 24, h + 28, 3, A(Black, 0.35f));
            // sky
            k.RectGrad(x, y, w, h, Hex(0x070E1C), Hex(0x1A2944), 16, false, 1.4f);
            k.RectGrad(x, y + h * 0.62f, w, h * 0.38f, A(Hex(0x4A3428), 0f), A(Hex(0x4A3428), 0.35f), 8);
            // stars
            for (int i = 0; i < 18; i++)
            {
                float sx = x + 8 + Sk.Hash(i * 31 + 7) * (w - 16), sy = y + 8 + Sk.Hash(i * 17 + 3) * h * 0.45f;
                k.Circle(sx, sy, 0.6f + Sk.Hash(i + 99) * 0.9f, A(Hex(0xDCE6FF), 0.35f + 0.5f * Sk.Hash(i * 3 + 1)));
            }
            // moon
            float mx = x + w * 0.74f, my = y + h * 0.20f;
            k.Glow(mx, my, 30, 30, A(Hex(0xBFD0FF), 0.25f), 8);
            k.Circle(mx, my, 10, Hex(0xE8E6D8));
            k.Circle(mx + 5, my - 3, 9.4f, Hex(0x0B1324));
            // far rooftops
            var far = new List<float> { x, y + h };
            float fx = x;
            int bi = 0;
            while (fx < x + w)
            {
                float bw = 18 + Sk.Hash(bi * 5 + 1) * 26;
                float top = y + h * (0.50f + Sk.Hash(bi * 7 + 2) * 0.16f);
                far.Add(fx); far.Add(top); far.Add(Mathf.Min(x + w, fx + bw)); far.Add(top);
                fx += bw; bi++;
            }
            far.Add(x + w); far.Add(y + h);
            k.Poly(Hex(0x0F1726), far.ToArray());
            // near buildings with lit windows
            var near = new List<float> { x, y + h };
            fx = x;
            bi = 0;
            var lit = new List<Rect>();
            while (fx < x + w)
            {
                float bw = 30 + Sk.Hash(bi * 11 + 5) * 40;
                float top = y + h * (0.64f + Sk.Hash(bi * 13 + 9) * 0.14f);
                float x1 = Mathf.Min(x + w, fx + bw);
                near.Add(fx); near.Add(top); near.Add(x1); near.Add(top);
                for (float wy = top + 8; wy < y + h - 8; wy += 12)
                    for (float wx = fx + 5; wx < x1 - 8; wx += 11)
                        if (Sk.Hash((int)(wx * 3 + wy * 7)) > 0.80f) lit.Add(new Rect(wx, wy, 5, 6));
                fx += bw; bi++;
            }
            near.Add(x + w); near.Add(y + h);
            k.Poly(Hex(0x070A11), near.ToArray());
            foreach (var lr in lit) k.Rect(lr.x, lr.y, lr.width, lr.height, A(Hex(0xF2B862), 0.75f));
            // street lamp
            float lx = x + w * 0.16f;
            k.Glow(lx + 12, y + h * 0.56f, 40, 34, A(Hex(0xFFB463), 0.40f), 10);
            k.Line(lx, y + h, lx, y + h * 0.56f, Hex(0x05070B), 3);
            k.Line(lx, y + h * 0.56f, lx + 12, y + h * 0.56f, Hex(0x05070B), 2.5f);
            k.Ellipse(lx + 13, y + h * 0.57f, 5, 2.4f, Hex(0xFFD9A0));
            // reflection streaks on the glass
            k.Poly(A(White, 0.035f), x + w * 0.10f, y, x + w * 0.32f, y, x + w * 0.02f, y + h, x, y + h, x, y + h * 0.75f);
            k.Poly(A(White, 0.025f), x + w * 0.42f, y, x + w * 0.48f, y, x + w * 0.24f, y + h, x + w * 0.18f, y + h);

            // frame and mullions
            var frame = steel ? g.T(Hex(0x2E333A)) : g.T(Hex(0x2B2621));
            float ft = steel ? 8 : 11, mt = steel ? 5 : 7;
            k.Rect(x - ft, y - ft, w + 2 * ft, ft, frame);
            k.Rect(x - ft, y + h, w + 2 * ft, ft, frame);
            k.Rect(x - ft, y, ft, h, frame);
            k.Rect(x + w, y, ft, h, frame);
            for (int i = 1; i < cols; i++) { float mx2 = x + w * i / cols - mt / 2; k.Rect(mx2, y, mt, h, frame); k.Line(mx2, y, mx2, y + h, A(White, 0.06f), 1); }
            for (int i = 1; i < rows; i++) { float my2 = y + h * i / rows - mt / 2; k.Rect(x, my2, w, mt, frame); k.Line(x, my2, x + w, my2, A(White, 0.06f), 1); }
            // lit edges: warm key on the left and top, cool rim on the right
            k.Line(x - ft, y - ft, x + w + ft, y - ft, A(g.Key, 0.10f), 1.2f);
            k.Line(x - ft, y - ft, x - ft, y + h + ft, A(g.Key, 0.10f), 1.2f);
            k.Line(x + w + ft, y - ft, x + w + ft, y + h + ft, A(g.Rim, 0.25f), 1.2f);
            // sill
            k.Rect(x - ft - 8, y + h + ft, w + 2 * ft + 16, 5, g.T(Hex(0x3A352F)));
            k.Rect(x - ft - 8, y + h + ft + 5, w + 2 * ft + 16, 6, g.T(Hex(0x221F1B)));
            k.RectGrad(x - ft - 8, y + h + ft + 11, w + 2 * ft + 16, 14, A(Black, 0.35f), A(Black, 0f), 4);
            if (!steel)
            {
                // a small cactus on the sill
                float cx = x + w - 34, cy = y + h + ft;
                k.RRect(cx - 8, cy - 12, 16, 12, 2, Hex(0x8A4E34));
                k.RRect(cx - 4, cy - 30, 8, 20, 4, Hex(0x3F6A44));
                k.RRect(cx + 2, cy - 24, 8, 4, 2, Hex(0x3F6A44));
                k.RRect(cx + 6, cy - 30, 4, 9, 2, Hex(0x3F6A44));
                k.Line(cx - 3, cy - 28, cx - 3, cy - 13, A(White, 0.12f), 1);
            }
        }

        // ---------------------------------------------------------------- wall props

        private static void Shelving(Sk k, LabGrade g)
        {
            float x0 = 206, x1 = 334, top = 168, foot = 668;
            var steel = g.T(Hex(0x3A3F48)); var steelDark = g.T(Hex(0x22262C));
            // back uprights
            k.Rect(x0 + 12, top - 10, 5, foot - top - 6, steelDark);
            k.Rect(x1 + 8, top - 10, 5, foot - top - 6, steelDark);
            // shadow on the wall
            k.Poly(A(Black, 0.30f), x1 + 13, top, x1 + 34, top + 20, x1 + 34, FloorY, x1 + 13, FloorY);
            float[] ys = { 252, 362, 472, 582, 660 };
            foreach (var y in ys)
            {
                // top face and lip
                k.Poly(g.T(Hex(0x4A505A)), x0, y, x1, y, x1 + 12, y - 10, x0 + 12, y - 10);
                k.Rect(x0, y, x1 - x0, 5, steelDark);
                k.Line(x0, y, x1, y, A(White, 0.10f), 1);
                k.RectGrad(x0, y + 5, x1 - x0, 16, A(Black, 0.35f), A(Black, 0f), 5);
            }
            // front uprights
            foreach (var ux in new[] { x0 - 2, x1 - 4 })
            {
                k.Rect(ux, top, 6, foot - top, steel);
                k.Line(ux + 0.5f, top, ux + 0.5f, foot, A(White, 0.12f), 1);
                for (float hy = top + 8; hy < foot - 6; hy += 12) k.Rect(ux + 2, hy, 2, 4, A(Black, 0.45f));
            }
            // shelf contents
            // 1: a parts-drawer cabinet and a solder spool
            k.Rect(x0 + 10, 204, 84, 46, g.T(Hex(0x36506A)));
            k.Rect(x0 + 10, 204, 84, 3, A(White, 0.12f));
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 4; c++)
                {
                    float dx = x0 + 13 + c * 20.5f, dy = 209 + r * 13.5f;
                    k.Rect(dx, dy, 18, 11, g.T(Hex(0x8FA6B8, 0.85f)));
                    k.Rect(dx + 5, dy + 4, 8, 3, g.T(Hex(0x26323E)));
                }
            k.Ellipse(x0 + 110, 236, 10, 14, g.T(Hex(0x2C2C30)));
            k.Ellipse(x0 + 110, 236, 6, 10, g.T(Hex(0xA7AEB6)));
            k.Ellipse(x0 + 110, 236, 2.5f, 4, g.T(Hex(0x1A1A1C)));
            // 2: cardboard boxes and a jar of screws
            Box(k, g, x0 + 8, 360, 56, 40, Hex(0x8C6B44));
            Box(k, g, x0 + 30, 320, 40, 30, Hex(0x9A7850));
            k.RRect(x0 + 80, 318, 26, 40, 5, A(Hex(0xAFC4C8), 0.22f));
            for (int i = 0; i < 12; i++) k.Circle(x0 + 85 + Sk.Hash(i * 3) * 16, 340 + Sk.Hash(i * 5 + 1) * 16, 1.6f, A(Hex(0xA7AEB6), 0.8f));
            k.RRect(x0 + 79, 314, 28, 6, 2, g.T(Hex(0x5A5F66)));
            k.Line(x0 + 84, 322, x0 + 84, 354, A(White, 0.25f), 1.4f);
            // 3: manuals and an old radio
            int[] spines = { 0x7A2E2A, 0x2F4E6F, 0xB89A4A, 0x3F5A3A, 0x6A6A70 };
            float by = 470;
            for (int i = 0; i < spines.Length; i++)
            {
                float bh = 7 + (i % 2) * 2;
                by -= bh;
                k.Rect(x0 + 8 + (i % 3) * 2, by, 58 - (i % 2) * 6, bh, g.T(Hex(spines[i])));
                k.Line(x0 + 8 + (i % 3) * 2, by, x0 + 66 - (i % 2) * 6, by, A(White, 0.08f), 1);
            }
            k.RRect(x0 + 74, 430, 46, 40, 4, g.T(Hex(0x5B4636)));
            k.Circle(x0 + 90, 452, 11, g.T(Hex(0x2B231C)));
            for (int i = 0; i < 4; i++) k.Line(x0 + 81, 446 + i * 4, x0 + 99, 446 + i * 4, A(Black, 0.4f), 1);
            k.Rect(x0 + 104, 440, 10, 6, g.T(Hex(0xC9B68A)));
            k.Line(x0 + 112, 430, x0 + 122, 404, g.T(Hex(0x9AA0A8)), 1.4f);
            // 4: a toolbox and a coil of cable
            k.RRect(x0 + 8, 548, 74, 34, 4, g.T(Hex(0x8E3A30)));
            k.Rect(x0 + 8, 560, 74, 2, A(Black, 0.35f));
            k.Rect(x0 + 8, 548, 74, 3, A(White, 0.12f));
            k.Curve(x0 + 30, 548, x0 + 32, 536, x0 + 58, 536, x0 + 60, 548, g.T(Hex(0x1A1A1A)), 3);
            for (int i = 0; i < 3; i++) k.EllipseStroke(x0 + 104, 566 + i * 2, 16 - i, 12 - i, g.T(Hex(0x1F2A33)), 3f);
            // floor level: a crate
            Box(k, g, x0 + 14, 660, 70, 46, Hex(0x6E5338));
        }

        /// <summary>A three-quarter carton: front face, top face, and a side in shadow.</summary>
        public static void Box(Sk k, LabGrade g, float x, float baseY, float w, float h, Color c)
        {
            float d = Mathf.Min(12, w * 0.22f);
            float top = baseY - h;
            k.Ellipse(x + w / 2 + 6, baseY + 1, w * 0.62f, 5, A(Black, 0.35f));
            k.Poly(g.T(Sk.Shade(c, 0.62f)), x + w, top, x + w + d, top - d * 0.8f, x + w + d, baseY - d * 0.8f, x + w, baseY);
            k.Poly(g.T(Sk.Lift(c, 0.12f)), x, top, x + w, top, x + w + d, top - d * 0.8f, x + d, top - d * 0.8f);
            k.RectGrad(x, top, w, h, g.T(c), g.T(Sk.Shade(c, 0.82f)), 4);
            k.Line(x, top, x + w, top, A(White, 0.12f), 1);
            // tape
            k.Poly(A(Hex(0xB8925E), 0.9f), x + w * 0.42f, top, x + w * 0.58f, top, x + w * 0.58f + d, top - d * 0.8f, x + w * 0.42f + d, top - d * 0.8f);
            k.Rect(x + w * 0.42f, top, w * 0.16f, h * 0.35f, A(Hex(0xB8925E), 0.9f));
        }

        private static void Pegboard(Sk k, LabGrade g, Rect r, bool dense, LabModel m)
        {
            float x = r.x, y = r.y, w = r.width, h = r.height;
            k.Poly(A(Black, 0.35f), x + 6, y + 8, x + w + 8, y + 8, x + w + 8, y + h + 10, x + 6, y + h + 10);
            k.RectGrad(x, y, w, h, g.T(Hex(0x5E4936)), g.T(Hex(0x4A3A2C)), 10);
            k.RectGrad(x, y, w, h, A(Black, 0.25f), A(Black, 0f), 8, true);
            for (float hy = y + 9; hy < y + h - 4; hy += 14)
                for (float hx = x + 9; hx < x + w - 4; hx += 14)
                    k.Circle(hx, hy, 1.5f, A(Hex(0x1E1610), 0.85f));
            k.RRectStroke(x, y, w, h, 2, g.T(Hex(0x6E5640)), 3);
            k.Line(x, y, x + w, y, A(g.Key, 0.15f), 1);

            // tools: each drawn twice, once as a soft shadow down and right of the key light
            for (int pass = 0; pass < 2; pass++)
            {
                bool sh = pass == 0;
                float ox = sh ? 3.5f : 0, oy = sh ? 4.5f : 0;
                Color S(Color c) { return sh ? A(Black, 0.38f) : g.T(c, 0.1f); }
                Screwdriver(k, x + 30 + ox, y + 22 + oy, 46, S(Hex(0xD9A23A)), S(Hex(0x9AA3AD)), sh);
                Screwdriver(k, x + 46 + ox, y + 22 + oy, 38, S(Hex(0x3C6FB8)), S(Hex(0x9AA3AD)), sh);
                Screwdriver(k, x + 62 + ox, y + 22 + oy, 30, S(Hex(0xB8463A)), S(Hex(0x9AA3AD)), sh);
                Pliers(k, x + 100 + ox, y + 34 + oy, S(Hex(0x9AA3AD)), S(Hex(0xB8463A)));
                Pliers(k, x + 124 + ox, y + 34 + oy, S(Hex(0x9AA3AD)), S(Hex(0x2F6FA8)));
                Coil(k, x + 176 + ox, y + 52 + oy, 22, S(Hex(0xC8894A)));
                Ruler(k, x + 24 + ox, y + 120 + oy, 110, S(Hex(0xC9A54A)), sh);
                Wrench(k, x + 160 + ox, y + 112 + oy, 64, S(Hex(0xA9B0B8)));
                Wrench(k, x + 182 + ox, y + 112 + oy, 52, S(Hex(0xA9B0B8)));
                if (!dense)
                {
                    Coil(k, x + 228 + ox, y + 140 + oy, 15, S(Hex(0x2F3A44)));
                    Scissors(k, x + 226 + ox, y + 40 + oy, S(Hex(0x9AA3AD)), S(Hex(0x2B2B2B)));
                }
                else
                {
                    Screwdriver(k, x + 220 + ox, y + 22 + oy, 40, S(Hex(0x3F7A4A)), S(Hex(0x9AA3AD)), sh);
                    Screwdriver(k, x + 236 + ox, y + 22 + oy, 34, S(Hex(0xD9A23A)), S(Hex(0x9AA3AD)), sh);
                    Coil(k, x + 70 + ox, y + 200 + oy, 24, S(Hex(0xB23A34)));
                    Coil(k, x + 124 + ox, y + 204 + oy, 20, S(Hex(0x2F6FA8)));
                    Ruler(k, x + 170 + ox, y + 182 + oy, 150, S(Hex(0xA9B0B8)), sh);
                    Wrench(k, x + 220 + ox, y + 112 + oy, 70, S(Hex(0xA9B0B8)));
                    Pliers(k, x + 262 + ox, y + 114 + oy, S(Hex(0x9AA3AD)), S(Hex(0xD9A23A)));
                    Pliers(k, x + 288 + ox, y + 114 + oy, S(Hex(0x9AA3AD)), S(Hex(0x3F7A4A)));
                    Scissors(k, x + 236 + ox, y + 214 + oy, S(Hex(0x9AA3AD)), S(Hex(0x2B2B2B)));
                }
            }
            if (!dense)
            {
                // a sketch of the first device pinned to the board
                k.Poly(A(Black, 0.3f), x + 196, y + 160, x + 248, y + 156, x + 252, y + 208, x + 200, y + 212);
                k.Poly(g.T(Hex(0xE6E0D2)), x + 194, y + 156, x + 246, y + 152, x + 250, y + 204, x + 198, y + 208);
                k.RRectStroke(x + 210, y + 162, 22, 38, 5, A(Hex(0x2B3A67), 0.8f), 1.3f);
                k.Rect(x + 214, y + 167, 14, 11, A(Hex(0x2B3A67), 0.25f));
                for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) k.Circle(x + 215 + j * 6, y + 184 + i * 5, 1.1f, A(Hex(0x2B3A67), 0.8f));
                k.Line(x + 236, y + 166, x + 244, y + 166, A(Hex(0x2B3A67), 0.6f), 1);
                k.Line(x + 236, y + 172, x + 242, y + 172, A(Hex(0x2B3A67), 0.6f), 1);
                k.Circle(x + 221, y + 157, 2.5f, Hex(0xC23A30));
            }
        }

        /// <summary>A red sticky note: something needs a decision.</summary>
        private static void Sticky(Sk k, Vector2 at)
        {
            float sx = at.x, sy = at.y;
            k.Poly(A(Black, 0.3f), sx + 3, sy + 4, sx + 41, sy + 2, sx + 43, sy + 40, sx + 5, sy + 42);
            k.Poly(Hex(0xE0574A), sx, sy, sx + 38, sy - 2, sx + 40, sy + 36, sx + 2, sy + 38);
            k.Line(sx + 7, sy + 12, sx + 30, sy + 11, A(Hex(0x3A0F0C), 0.7f), 1.4f);
            k.Line(sx + 7, sy + 19, sx + 26, sy + 18, A(Hex(0x3A0F0C), 0.7f), 1.4f);
            k.Line(sx + 7, sy + 26, sx + 22, sy + 25, A(Hex(0x3A0F0C), 0.7f), 1.4f);
        }

        private static void Screwdriver(Sk k, float x, float y, float len, Color handle, Color shaft, bool shadow)
        {
            k.Line(x, y + 22, x, y + 22 + len, shaft, 2.4f);
            k.Poly(shaft, x - 2, y + 22 + len, x + 2, y + 22 + len, x, y + 27 + len);
            k.RRect(x - 4.5f, y, 9, 23, 4, handle);
            if (!shadow) { k.RRect(x - 3.5f, y + 2, 2.5f, 18, 1.2f, A(White, 0.30f)); k.Rect(x - 4.5f, y + 18, 9, 1.5f, A(Black, 0.35f)); }
        }

        private static void Pliers(Sk k, float x, float y, Color steel, Color grip)
        {
            k.Line(x - 1.5f, y, x - 2, y - 16, steel, 3.2f);
            k.Line(x + 1.5f, y, x + 2, y - 16, steel, 3.2f);
            k.Line(x, y, x - 8, y + 48, steel, 3.5f);
            k.Line(x, y, x + 8, y + 48, steel, 3.5f);
            k.Line(x - 3.5f, y + 20, x - 8.5f, y + 50, grip, 5.5f);
            k.Line(x + 3.5f, y + 20, x + 8.5f, y + 50, grip, 5.5f);
            k.Circle(x, y, 3, steel);
        }

        private static void Coil(Sk k, float x, float y, float r, Color c)
        {
            for (int i = 0; i < 4; i++) k.EllipseStroke(x + i * 1.2f, y + i * 0.8f, r - i * 0.6f, r * 0.9f - i * 0.6f, c, 2.4f);
            k.Curve(x + r, y + 4, x + r + 8, y + 20, x + r - 4, y + 30, x + r + 2, y + 40, c, 2f);
        }

        private static void Ruler(Sk k, float x, float y, float w, Color c, bool shadow)
        {
            k.RRect(x, y, w, 12, 1.5f, c);
            if (shadow) return;
            for (float t = x + 5; t < x + w - 2; t += 5) k.Line(t, y, t, y + (((int)((t - x) / 5)) % 2 == 0 ? 6 : 3.5f), A(Black, 0.55f), 0.9f);
            k.Line(x, y, x + w, y, A(White, 0.25f), 1);
        }

        private static void Wrench(Sk k, float x, float y, float len, Color c)
        {
            k.Line(x, y, x, y + len, c, 5f);
            k.EllipseStroke(x, y - 4, 6, 6, c, 3.4f);
            k.EllipseStroke(x, y + len + 4, 5, 5, c, 3f);
        }

        private static void Scissors(Sk k, float x, float y, Color blade, Color grip)
        {
            k.Line(x - 2, y, x + 6, y + 40, blade, 2.8f);
            k.Line(x + 6, y, x - 2, y + 40, blade, 2.8f);
            k.EllipseStroke(x - 5, y - 6, 6, 7, grip, 3f);
            k.EllipseStroke(x + 9, y - 6, 6, 7, grip, 3f);
        }

        private static void Calendar(Sk k, LabGrade g, LabModel m)
        {
            var p = CalendarPos(m);
            float x = p.x, y = p.y, w = 62, h = 80;
            k.Poly(A(Black, 0.35f), x + 4, y + 5, x + w + 5, y + 5, x + w + 5, y + h + 6, x + 4, y + h + 6);
            k.RectGrad(x, y, w, h, g.T(Hex(0xE9E2D2)), g.T(Hex(0xCFC6B4)), 6);
            k.Rect(x, y, w, 9, Hex(0xB23A34));
            k.Circle(x + w / 2, y + 4, 2.2f, Hex(0x2A2A2A));
            // a small photo strip under the month: a sunset over hills
            k.Rect(x + 5, y + 25, w - 10, 14, Hex(0x34506E));
            k.Poly(Hex(0x26384A), x + 5, y + 39, x + 20, y + 30, x + 34, y + 36, x + 46, y + 29, x + w - 5, y + 34, x + w - 5, y + 39);
            k.Circle(x + 40, y + 31, 3, Hex(0xF2B862));
            // the day grid; the current week is ringed
            int wk = Mathf.Clamp(m.WeekOfMonth, 0, 4);
            for (int r = 0; r < 5; r++)
                for (int c = 0; c < 7; c++)
                {
                    float cx = x + 6 + c * 7.4f, cy = y + 45 + r * 6.6f;
                    k.Rect(cx, cy, 5, 4, A(Hex(0x2A2622), r < wk ? 0.18f : 0.45f));
                    if (r < wk) k.Line(cx - 0.5f, cy + 4, cx + 5.5f, cy, A(Hex(0xB23A34), 0.65f), 0.9f);
                }
            k.EllipseStroke(x + 6 + 3 * 7.4f + 2.5f, y + 45 + wk * 6.6f + 2, 6, 4.2f, A(Hex(0xB23A34), 0.9f), 1.2f);
        }

        private static void ExpoFlyer(Sk k, Vector2 p)
        {
            float x = p.x, y = p.y;
            k.Poly(A(Black, 0.35f), x + 4, y + 5, x + 46, y + 2, x + 50, y + 62, x + 8, y + 65);
            k.Poly(Hex(0xF3EEE4), x, y, x + 42, y - 3, x + 46, y + 57, x + 4, y + 60);
            k.Poly(Hex(0xFFB02E), x + 4, y + 4, x + 38, y + 2, x + 39, y + 16, x + 5, y + 18);
            // a little star and the lines of the invitation
            float sx = x + 22, sy = y + 30;
            var pts = new List<float>();
            for (int i = 0; i < 10; i++)
            {
                float a = -Mathf.PI / 2 + i * Mathf.PI / 5;
                float rr = i % 2 == 0 ? 7 : 3;
                pts.Add(sx + Mathf.Cos(a) * rr); pts.Add(sy + Mathf.Sin(a) * rr);
            }
            k.Poly(Hex(0xC9861A), pts.ToArray());
            k.Line(x + 9, y + 43, x + 37, y + 41, A(Hex(0x1C1B19), 0.6f), 1.2f);
            k.Line(x + 10, y + 49, x + 32, y + 47, A(Hex(0x1C1B19), 0.6f), 1.2f);
            k.Circle(x + 21, y + 1, 2.6f, Hex(0x3C6FB8));
        }

        private static void Whiteboard(Sk k, LabGrade g, LabModel m)
        {
            float x = 586, y = 116, w = 278, h = 210;
            k.Poly(A(Black, 0.4f), x + 6, y + 8, x + w + 8, y + 8, x + w + 8, y + h + 10, x + 6, y + h + 10);
            k.RectGrad(x, y, w, h, g.T(Hex(0xD8D5CD), 0.12f), g.T(Hex(0xBFBBB2), 0.12f), 10);
            k.RectGrad(x, y, w, h, A(Black, 0.12f), A(Black, 0f), 6, true);
            // ghost of old erased writing
            k.Curve(x + 160, y + 30, x + 190, y + 20, x + 230, y + 50, x + 260, y + 34, A(Hex(0x6A7A9A), 0.10f), 6);
            k.RRectStroke(x, y, w, h, 3, g.T(Hex(0x9AA0A8)), 5);
            k.Line(x - 2, y - 2, x + w + 2, y - 2, A(White, 0.25f), 1);
            var ink = Hex(0x22336A); var red = Hex(0xB23A34);
            // a doodle of the next device in the corner
            k.RRectStroke(x + w - 40, y + 140, 22, 40, 5, A(ink, 0.55f), 1.4f);
            k.Rect(x + w - 36, y + 145, 14, 12, A(ink, 0.15f));
            k.Curve(x + w - 46, y + 186, x + w - 30, y + 196, x + w - 14, y + 190, x + w - 10, y + 180, A(red, 0.5f), 1.4f);
            // marker tray
            k.Rect(x + 20, y + h, w - 40, 6, g.T(Hex(0x8E949C)));
            k.RRect(x + 40, y + h - 4, 22, 5, 2, Hex(0xB23A34));
            k.RRect(x + 70, y + h - 4, 22, 5, 2, Hex(0x2B3A67));
            k.RRect(x + 100, y + h - 4, 22, 5, 2, Hex(0x1C1B19));
            k.RRect(x + w - 70, y + h - 7, 30, 8, 2, Hex(0x3A3F46));
        }

        private static void WhiteboardMarks(Sk k, LabModel m)
        {
            float x = 586, y = 116;
            var ink = Hex(0x22336A); var red = Hex(0xB23A34);
            for (int i = 0; i < 6; i++)
            {
                float ry = y + 24 + i * 28;
                int shown = Mathf.Min(m.MaxTiers[i], 8);
                int have = Mathf.Clamp(m.Tiers[i], 0, 16);
                for (int t = 1; t <= shown; t++)
                {
                    float cx = x + 62 + (t - 1) * 19, cy = ry + 1 + ((t * 7 + i) % 3 - 1) * 0.6f;
                    if (t <= have) k.Circle(cx, cy, 5f, A(ink, 0.92f));
                    else k.EllipseStroke(cx, cy, 5f, 5f, A(ink, 0.40f), 1.4f);
                    if (t < shown) k.Line(cx + 5.5f, cy, cx + 13.5f, cy, A(ink, t < have ? 0.6f : 0.18f), 1.2f);
                }
                if (m.Progress[i] >= 0 && have < shown)
                {
                    float cx = x + 62 + have * 19;
                    float p = Mathf.Clamp01(m.Progress[i]);
                    k.EllipseStroke(cx, ry + 1, 9.5f, 9.5f, A(red, 0.85f), 2f);
                    // progress drawn as a marker arc around the next tier
                    int segs = Mathf.Max(1, (int)(p * 24));
                    var pts = new List<float>();
                    for (int s2 = 0; s2 <= segs; s2++)
                    {
                        float a = -Mathf.PI / 2 + 2 * Mathf.PI * p * s2 / segs;
                        pts.Add(cx + Mathf.Cos(a) * 5); pts.Add(ry + 1 + Mathf.Sin(a) * 5);
                    }
                    if (pts.Count >= 4) k.PolyStroke(A(red, 0.9f), 3.2f, false, pts.ToArray());
                    float ax = x + 62 + (shown - 1) * 19 + 16;
                    k.Line(ax, ry + 1, ax + 18, ry + 1, A(red, 0.7f), 1.6f);
                    k.Line(ax + 12, ry - 3, ax + 18, ry + 1, A(red, 0.7f), 1.6f);
                    k.Line(ax + 12, ry + 5, ax + 18, ry + 1, A(red, 0.7f), 1.6f);
                }
            }
        }

        private static void DeviceShelf(Sk k, LabGrade g, LabModel m, bool workshop)
        {
            var sh = ShelfRange(m);
            float x0 = sh.x, y = sh.y, x1 = sh.z;
            var wood = g.T(Hex(0x6A5340)); var woodDark = g.T(Hex(0x3E3127));
            // shadow on the wall under the plank, then the brackets
            k.RectGrad(x0, y + 8, x1 - x0, 28, A(Black, 0.40f), A(Black, 0f), 6);
            foreach (var bx in new[] { x0 + 22, x1 - 26 })
            {
                k.Poly(g.T(Hex(0x24272C)), bx - 1, y + 8, bx + 4, y + 8, bx + 4, y + 28, bx - 1, y + 24);
                k.Line(bx + 4, y + 8, bx + 4, y + 28, A(White, 0.08f), 1);
            }
            if (workshop)
            {
                // an upper plank for trophies, with a warm strip light under it
                float uy = y - 78;
                k.RectGrad(x0, uy + 8, x1 - x0, 22, A(Black, 0.30f), A(Black, 0f), 5);
                k.Poly(Sk.Lift(wood, 0.08f), x0, uy, x1, uy, x1 + 8, uy - 8, x0 + 8, uy - 8);
                k.RectGrad(x0, uy, x1 - x0, 8, wood, woodDark, 3);
                k.Rect(x0 + 6, uy + 8, x1 - x0 - 12, 2.5f, Hex(0xFFE2A8, 0.9f));
            }
            k.Poly(Sk.Lift(wood, 0.08f), x0, y, x1, y, x1 + 8, y - 8, x0 + 8, y - 8);
            k.RectGrad(x0, y, x1 - x0, 8, wood, woodDark, 3);
            k.Line(x0, y, x1, y, A(g.Key, 0.25f), 1);
        }

        private static void ShelfItems(Sk k, LabGrade g, LabModel m)
        {
            bool workshop = m.Workshop;
            var sh = ShelfRange(m);
            float x0 = sh.x, y = sh.y, x1 = sh.z;
            if (workshop) Trophies(k, m, x0 + 20, y - 80, m.Trophies);
            // the devices, one per shipped product, in their shell colours
            float slot = workshop ? 30 : 29;
            float dx = x0 + 18;
            int cap = ShelfCapacity(m);
            for (int i = 0; i < m.Shelf.Count && i < cap; i++)
            {
                ShelfPhone(k, g, dx, y - 3, m.Shelf[i]);
                dx += slot;
            }
            if (!workshop) Trophies(k, m, x1 - 46, y - 3, m.Trophies);
        }

        private static void ShelfPhone(Sk k, LabGrade g, float cx, float baseY, ShelfDevice d)
        {
            float w = 19, h = Mathf.Clamp(w * d.Aspect, 34, 58);
            float x = cx - w / 2, y = baseY - h;
            k.Ellipse(cx + 3, baseY + 0.5f, w * 0.75f, 3, A(Black, 0.5f));
            var shell = g.T(d.Shell, 0.12f);
            k.RRect(x, y, w, h, 5, Sk.Shade(shell, 0.75f));
            k.RRect(x + 0.5f, y, w - 2, h - 1, 5, shell);
            k.RRect(x + 1.5f, y + 2, 3.2f, h - 6, 1.6f, A(White, 0.22f));
            k.RRect(x + w - 4, y + 3, 2.5f, h - 8, 1.2f, A(Black, 0.22f));
            // screen
            float sh = h * 0.36f;
            k.RRect(x + 3.5f, y + 5, w - 7, sh, 1.5f, Hex(0x18221C));
            if (d.OnSale) k.RRect(x + 4.5f, y + 6, w - 9, sh - 2, 1f, A(Hex(0x9CC27A), 0.30f));
            k.Line(x + 4.5f, y + 6, x + w - 5, y + 6, A(White, 0.15f), 0.8f);
            // keypad
            float ky = y + 8 + sh;
            for (int r = 0; r < 4; r++)
                for (int c = 0; c < 3; c++)
                {
                    float kx = x + 5 + c * 4.6f, kyy = ky + r * ((h - sh - 12) / 4.2f);
                    if (kyy > baseY - 4) continue;
                    k.Circle(kx, kyy, 1.2f, A(Sk.Shade(shell, 0.55f), 0.9f));
                }
        }

        private static void Trophies(Sk k, LabModel m, float x, float baseY, int n)
        {
            n = Mathf.Min(n, 4);
            for (int i = 0; i < n; i++)
            {
                float cx = x + i * 26;
                k.Ellipse(cx + 3, baseY + 0.5f, 12, 2.5f, A(Black, 0.5f));
                k.RRect(cx - 8, baseY - 8, 16, 8, 1.5f, Hex(0x2A211A));
                k.Rect(cx - 2, baseY - 15, 4, 7, Hex(0xB48A32));
                k.Poly(Hex(0xC9A043), cx - 9, baseY - 34, cx + 9, baseY - 34, cx + 6, baseY - 20, cx + 2, baseY - 15, cx - 2, baseY - 15, cx - 6, baseY - 20);
                k.Poly(Hex(0xF0D27A), cx - 8, baseY - 33, cx - 3, baseY - 33, cx - 3, baseY - 18, cx - 5.5f, baseY - 20);
                k.EllipseStroke(cx - 10, baseY - 28, 3.5f, 4.5f, Hex(0xC9A043), 1.6f);
                k.EllipseStroke(cx + 10, baseY - 28, 3.5f, 4.5f, Hex(0xC9A043), 1.6f);
                k.Ellipse(cx, baseY - 34, 9, 1.8f, Hex(0x7A5A1E));
            }
        }
    }
}
