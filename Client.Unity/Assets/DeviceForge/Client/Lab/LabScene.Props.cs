using System.Collections.Generic;
using UnityEngine;

namespace DeviceForge.Client.Lab
{
    public static partial class LabScene
    {
        // ---------------------------------------------------------------- props layer

        public static void Props(ILabPen pen, LabModel m)
        {
            var k = new Sk(pen);
            var g = LabGrade.For(m.Era);
            var lamp = Lamp(m);
            if (m.Workshop)
            {
                Cartons(k, g, 34, 872, m.Cartons);
                Bench(k, g, 232, 636, true);
                Cabinet(k, g, 1040, 590, 124, 150);
                Phone(k, g, 1052, 586);
                MailTray(k, g, 1116, 586, m.OffersOpen);
                Bench(k, g, 690, 1010, true);
                SecondBench(k, g, m);
                BenchTop(k, g, m, 232, 636);
                Stool(k, g, 470, 712);
                Stool(k, g, 840, 708);
                DeskLamp(k, g, lamp, new Vector2(262, 552), new Vector2(300, 402));
                Cable(k, g, 250, 606, 214, 760, 132, 806);
            }
            else
            {
                Cartons(k, g, 34, 872, m.Cartons);
                Bench(k, g, 376, 884, false);
                Cabinet(k, g, 902, 590, 128, 146);
                Phone(k, g, 914, 586);
                MailTray(k, g, 980, 586, m.OffersOpen);
                BenchTop(k, g, m, 376, 884);
                Stool(k, g, 640, 716);
                DeskLamp(k, g, lamp, new Vector2(412, 552), new Vector2(456, 400));
                Cable(k, g, 392, 606, 380, 640, 377, 628);
            }
        }

        private static void Cable(Sk k, LabGrade g, float x0, float y0, float cx, float cy, float x1, float y1)
        {
            k.Curve(x0, y0, x0 - 10, y0 + 90, cx + 40, cy + 40, x1, y1, A(Black, 0.35f), 4.5f);
            k.Curve(x0, y0, x0 - 12, y0 + 86, cx + 36, cy + 34, x1, y1 - 2, g.T(Hex(0x15171B)), 3.2f);
        }

        /// <summary>A bench: top from x0 to x1 (front edge y 592), folding legs in the Garage, a sturdy workbench later.</summary>
        private static void Bench(Sk k, LabGrade g, float x0, float x1, bool sturdy)
        {
            float back = 548, front = 592, face = 14;
            float bx0 = x0 + (x0 < Vp.x ? 22 : -22) * 0.9f, bx1 = x1 + (x1 > Vp.x ? -22 : 22) * 0.9f;
            float floorY = 800;
            // contact shadow on the floor and a shadow cast back onto the wall
            k.Glow((x0 + x1) / 2 + 20, floorY + 2, (x1 - x0) / 2 + 60, 30, A(Black, 0.70f), 12);
            k.Poly(A(Black, 0.18f), bx0 + 10, back, bx1 + 30, back, bx1 + 30, FloorY, bx0 + 10, FloorY);

            var legC = g.T(Hex(0x3B3F46)); var legD = g.T(Hex(0x24272C));
            if (!sturdy)
            {
                // back legs (in shadow), then the folding X legs at each end
                k.Line(bx0 + 22, front, bx0 + 26, 704, legD, 5);
                k.Line(bx1 - 22, front, bx1 - 26, 704, legD, 5);
                foreach (float lx in new[] { x0 + 30, x1 - 72 })
                {
                    k.Line(lx, front + face, lx + 42, floorY, legC, 5.5f);
                    k.Line(lx + 42, front + face, lx, floorY, legC, 5.5f);
                    k.Line(lx + 1.5f, front + face, lx + 43.5f, floorY, A(White, 0.10f), 1.2f);
                    k.Circle(lx + 21, (front + face + floorY) / 2, 3.5f, legD);
                    k.RRect(lx - 5, floorY - 3, 12, 5, 2, Hex(0x101114));
                    k.RRect(lx + 37, floorY - 3, 12, 5, 2, Hex(0x101114));
                }
                // a box and a crate stored under the bench
                Box(k, g, x0 + 110, 780, 74, 50, Hex(0x7E603E));
                Box(k, g, x1 - 230, 790, 96, 40, Hex(0x5B4A3A));
            }
            else
            {
                var post = g.T(Hex(0x5A4636)); var postD = g.T(Hex(0x3A2D23));
                k.Rect(bx0 + 14, front, 14, 704 - front, postD);
                k.Rect(bx1 - 28, front, 14, 704 - front, postD);
                // lower shelf
                k.Poly(g.T(Hex(0x4A3A2C)), x0 + 10, 732, x1 - 10, 732, bx1 - 8, 700, bx0 + 8, 700);
                k.Rect(x0 + 10, 732, x1 - x0 - 20, 9, g.T(Hex(0x35291F)));
                Box(k, g, x0 + 40, 731, 60, 26, Hex(0x7E603E));
                Box(k, g, x0 + 110, 731, 46, 20, Hex(0x36506A));
                foreach (float lx in new[] { x0 + 12, x1 - 30 })
                {
                    k.RectGrad(lx, front + face, 18, floorY - front - face, post, postD, 6, true);
                    k.Line(lx, front + face, lx, floorY, A(g.Key, 0.12f), 1.2f);
                }
            }

            // the top: laminate, lighter toward the front edge where the lamp falls
            var topBack = g.T(sturdy ? Hex(0x5C4632) : Hex(0x4D463E));
            var topFront = g.T(sturdy ? Hex(0x7A5E44) : Hex(0x5F564B));
            k.QuadGrad(bx0, back, bx1, back, x1, front, x0, front, topBack, topFront, 10);
            if (sturdy)
            {
                // butcher-block strips
                for (int i = 1; i < 6; i++)
                {
                    float t = i / 6f;
                    float ya = Mathf.Lerp(back, front, t);
                    k.Line(Mathf.Lerp(bx0, x0, t), ya, Mathf.Lerp(bx1, x1, t), ya, A(Black, 0.12f), 1);
                }
            }
            k.Line(bx0, back, bx1, back, A(Black, 0.4f), 1.2f);
            k.RectGrad(x0, front, x1 - x0, face, g.T(sturdy ? Hex(0x4A3828) : Hex(0x302A25)), g.T(sturdy ? Hex(0x2E2219) : Hex(0x201C19)), 4);
            k.Line(x0, front, x1, front, A(g.Key, 0.35f), 1.4f);
            k.Line(x0, front + face, x1, front + face, A(Black, 0.5f), 1.2f);
        }

        private static void BenchTop(Sk k, LabGrade g, LabModel m, float x0, float x1)
        {
            float mid = (x0 + x1) / 2;
            bool ws = m.Workshop;
            // cutting mat with a grid
            float mx0 = mid - (ws ? 60 : 104), mx1 = mid + (ws ? 60 : 104);
            k.Poly(g.T(Hex(0x24423A)), mx0 + 8, 553, mx1 - 4, 553, mx1 + 6, 586, mx0, 586);
            for (int i = 1; i < 10; i++)
            {
                float t = i / 10f;
                k.Line(Mathf.Lerp(mx0 + 8, mx1 - 4, t), 553, Mathf.Lerp(mx0, mx1 + 6, t), 586, A(Hex(0x8FC0A8), 0.10f), 0.8f);
            }
            for (int i = 1; i < 4; i++)
            {
                float t = i / 4f; float yy = Mathf.Lerp(553, 586, t);
                k.Line(Mathf.Lerp(mx0 + 8, mx0, t), yy, Mathf.Lerp(mx1 - 4, mx1 + 6, t), yy, A(Hex(0x8FC0A8), 0.10f), 0.8f);
            }

            // the circuit board in progress
            float px = mid - 46;
            k.Poly(A(Black, 0.4f), px + 4, 563, px + 86, 563, px + 92, 583, px + 2, 583);
            k.Poly(Hex(0x1F3B2E), px, 559, px + 80, 559, px + 86, 579, px - 4, 579);
            k.Line(px, 559, px + 80, 559, A(Hex(0x5FA37E), 0.5f), 1);
            var cu = Hex(0xC8894A);
            k.Line(px + 8, 566, px + 40, 566, A(cu, 0.9f), 1.2f);
            k.Line(px + 40, 566, px + 46, 572, A(cu, 0.9f), 1.2f);
            k.Line(px + 46, 572, px + 74, 572, A(cu, 0.9f), 1.2f);
            k.Line(px + 6, 574, px + 30, 574, A(cu, 0.9f), 1.2f);
            k.Poly(Hex(0x14161A), px + 20, 562, px + 36, 562, px + 37, 570, px + 19, 570);
            k.Poly(Hex(0x14161A), px + 52, 563, px + 62, 563, px + 63, 569, px + 51, 569);
            k.Rect(px + 66, 562, 6, 3, Hex(0xD9C8A9));
            k.Rect(px + 10, 562, 5, 3, Hex(0x3C6FB8));

            if (m.Prototyping && !ws)
            {
                ProtoShell(k, g, m, mid + 50);
            }
            else if (!ws)
            {
                // a sketchbook with the outline of a device
                float nx = mid + 50;
                k.Poly(A(Black, 0.35f), nx + 3, 562, nx + 52, 560, nx + 58, 588, nx + 5, 590);
                k.Poly(g.T(Hex(0xE6E0D2)), nx, 558, nx + 50, 556, nx + 55, 584, nx + 2, 586);
                k.Line(nx + 25, 557, nx + 28, 585, A(Black, 0.15f), 1);
                k.PolyStroke(A(Hex(0x2B3A67), 0.7f), 1.1f, true, nx + 8, 562, nx + 18, 562, nx + 20, 580, nx + 9, 580);
                k.Line(nx + 32, 564, nx + 46, 563, A(Hex(0x2B3A67), 0.5f), 1);
                k.Line(nx + 32, 569, nx + 44, 568, A(Hex(0x2B3A67), 0.5f), 1);
            }

            // Pip, the founder's battered multimeter, with its probe leads over the front edge
            float pipX = x0 + 60;
            Multimeter(k, g, pipX, 580);
            k.Curve(pipX + 7, 581, pipX + 4, 600, pipX - 14, 606, pipX - 18, 660, Hex(0xB8352C), 2.6f);
            k.Curve(pipX + 15, 581, pipX + 18, 604, pipX + 2, 610, pipX + 4, 672, Hex(0x1A1A1A), 2.6f);
            k.RRect(pipX - 21, 656, 6, 16, 2, Hex(0xB8352C));
            k.RRect(pipX + 1, 668, 6, 16, 2, Hex(0x1A1A1A));
            k.Line(pipX - 18, 672, pipX - 18, 680, Hex(0xA7AEB6), 1.2f);
            k.Line(pipX + 4, 684, pipX + 4, 692, Hex(0xA7AEB6), 1.2f);

            // solder spool and the iron in its stand
            float ix = x1 - 150;
            float spx = x0 + (ws ? 112 : 128);
            k.Ellipse(spx + 1, 578, 11, 5, A(Black, 0.4f));
            k.RRect(spx - 10, 562, 20, 16, 3, g.T(Hex(0x3A3D42)));
            k.Ellipse(spx, 562, 10, 3.6f, g.T(Hex(0xBFC5CC)));
            k.Ellipse(spx, 562, 3, 1.2f, Hex(0x1A1A1A));
            k.Curve(spx + 8, 566, spx + 19, 570, spx + 13, 580, spx + 25, 582, g.T(Hex(0xBFC5CC)), 1.2f);
            // station
            k.Ellipse(ix + 24, 584, 30, 5, A(Black, 0.45f));
            k.RRect(ix, 560, 46, 24, 4, g.T(Hex(0x2A2D33)));
            k.Rect(ix, 560, 46, 2, A(White, 0.12f));
            k.RRect(ix + 6, 565, 20, 8, 1.5f, Hex(0x1A0E0A));
            k.Rect(ix + 8, 567, 16, 4, A(Hex(0xFF7A3A), 0.85f));
            k.Circle(ix + 36, 572, 4.5f, g.T(Hex(0x52565E)));
            k.Line(ix + 36, 572, ix + 38, 569, Hex(0x14161A), 1.2f);
            // holder coil and the iron
            float hx = ix + 64;
            k.Ellipse(hx + 2, 584, 16, 4, A(Black, 0.45f));
            k.Ellipse(hx, 580, 13, 4, g.T(Hex(0x2A2D33)));
            for (int i = 0; i < 6; i++) k.EllipseStroke(hx + 4 + i * 3.2f, 572 - i * 3.2f, 5, 5, g.T(Hex(0xA9B0B8)), 1.4f);
            k.Line(hx - 4, 586, hx + 6, 576, g.T(Hex(0x8E959D)), 2.2f);
            k.Line(hx + 6, 576, hx + 30, 548, g.T(Hex(0xA9B0B8)), 2.4f);
            k.Line(hx + 22, 557, hx + 42, 534, g.T(Hex(0x3A5F8A)), 7);
            k.Line(hx + 22, 556, hx + 41, 533, A(White, 0.18f), 1.4f);
            k.Curve(hx + 42, 534, hx + 58, 520, hx + 40, 560, ix + 46, 574, Hex(0x15171B), 2);
            // a mug in the company colour
            float mugX = x1 - 34;
            k.Ellipse(mugX + 3, 584, 13, 3.5f, A(Black, 0.45f));
            var mc = g.T(m.Company, 0.15f);
            k.EllipseStroke(mugX + 12, 570, 5, 6, Sk.Shade(mc, 0.8f), 2.4f);
            k.RRect(mugX - 9, 558, 18, 24, 4, mc);
            k.Rect(mugX - 9, 560, 5, 20, A(White, 0.18f));
            k.Rect(mugX + 4, 560, 5, 20, A(Black, 0.18f));
            k.Ellipse(mugX, 558, 9, 2.6f, Sk.Shade(mc, 0.6f));
            k.Ellipse(mugX, 558.5f, 7.5f, 1.8f, Hex(0x2A1A10));
        }

        private static void ProtoShell(Sk k, LabGrade g, LabModel m, float sx)
        {
            // the prototype's open shell, its board seated inside
            var sc = g.T(m.ProtoShell, 0.1f);
            k.Poly(A(Black, 0.4f), sx + 4, 558, sx + 40, 558, sx + 48, 586, sx + 2, 586);
            k.Poly(Sk.Shade(sc, 0.7f), sx, 554, sx + 36, 554, sx + 44, 582, sx - 2, 582);
            k.Poly(sc, sx + 1, 554, sx + 36, 554, sx + 42, 579, sx, 579);
            k.Poly(Sk.Shade(sc, 0.45f), sx + 5, 557, sx + 32, 557, sx + 36, 576, sx + 4, 576);
            k.Poly(Hex(0x1F3B2E), sx + 8, 559, sx + 29, 559, sx + 32, 574, sx + 7, 574);
            k.Rect(sx + 14, 562, 8, 5, Hex(0x14161A));
            k.Line(sx + 1, 554, sx + 36, 554, A(White, 0.3f), 1);
        }

        /// <summary>Pip on the bench: yellow body, rubber bumper, a display with two eyes, a dial.</summary>
        private static void Multimeter(Sk k, LabGrade g, float x, float baseY)
        {
            k.Ellipse(x + 13, baseY + 1, 16, 3.5f, A(Black, 0.5f));
            k.RRect(x - 1, baseY - 37, 26, 37, 5, g.T(Hex(0xA9781F), 0.08f));
            k.RRect(x + 1, baseY - 36, 22, 34, 4, g.T(Hex(0xE6B23A), 0.08f));
            k.RRect(x + 2, baseY - 35, 5, 30, 2, A(White, 0.25f));
            k.RRect(x + 4.5f, baseY - 32, 15, 9, 1.5f, Hex(0x9FB28A));
            k.RRect(x + 8, baseY - 30, 2.6f, 4.4f, 1.2f, Hex(0x1C2418));
            k.RRect(x + 13.6f, baseY - 30, 2.6f, 4.4f, 1.2f, Hex(0x1C2418));
            k.Circle(x + 12, baseY - 14, 5.2f, Hex(0x2A2A2A));
            k.Line(x + 12, baseY - 14, x + 15, baseY - 18, Hex(0xE6E6E6), 1.4f);
            k.Circle(x + 7, baseY - 5, 1.6f, Hex(0xB8352C));
            k.Circle(x + 17, baseY - 5, 1.6f, Hex(0x1A1A1A));
            // scuffs and a strip of tape: battered, beloved
            k.Line(x + 19, baseY - 34, x + 23, baseY - 27, A(Black, 0.35f), 0.9f);
            k.Poly(A(Hex(0xD8D2C2), 0.8f), x - 1, baseY - 21, x + 7, baseY - 22, x + 7, baseY - 18, x - 1, baseY - 17);
        }

        /// <summary>The articulated desk lamp clamped to the back edge of the bench.</summary>
        private static void DeskLamp(Sk k, LabGrade g, LampGeo L, Vector2 clamp, Vector2 elbow)
        {
            var arm = g.T(Hex(0x2A2D33)); var armLit = g.T(Hex(0x4A505A));
            // clamp
            k.RRect(clamp.x - 9, clamp.y - 6, 18, 16, 2, g.T(Hex(0x1E2024)));
            k.Rect(clamp.x - 9, clamp.y - 6, 18, 2, A(White, 0.15f));
            k.Line(clamp.x, clamp.y + 10, clamp.x, clamp.y + 26, g.T(Hex(0x1E2024)), 3);
            k.Line(clamp.x - 6, clamp.y + 26, clamp.x + 6, clamp.y + 26, g.T(Hex(0x1E2024)), 3);
            // lower arm: two rails and a spring
            Rails(k, clamp, elbow, arm, armLit);
            Spring(k, clamp + new Vector2(8, -10), elbow + new Vector2(8, 14), g.T(Hex(0x8E959D)));
            // upper arm
            var pivot = L.Pivot;
            Rails(k, elbow, pivot, arm, armLit);
            Spring(k, elbow + new Vector2(10, -2), pivot + new Vector2(-18, 10), g.T(Hex(0x8E959D)));
            k.Circle(elbow.x, elbow.y, 5.5f, g.T(Hex(0x1E2024)));
            k.Circle(elbow.x - 1, elbow.y - 1, 2, armLit);
            // the shade, lit on its upper-left side
            var d = (L.Mouth - pivot).normalized;
            var n = new Vector2(-d.y, d.x);
            var b1 = pivot + n * 11 - d * 6; var b2 = pivot - n * 11 - d * 6;
            Vector2 m1 = L.Mouth + n * 31, m2 = L.Mouth - n * 31;
            var lit = g.T(Hex(0x3A5C4E)); var dark = g.T(Hex(0x14211C));
            bool nUp = n.y < 0;
            k.QuadGrad(b1.x, b1.y, b2.x, b2.y, m2.x, m2.y, m1.x, m1.y, nUp ? lit : dark, nUp ? dark : lit, 8, true);
            var back = pivot - d * 9;
            k.Circle(back.x, back.y, 11, g.T(Hex(0x1E2F28)));
            k.Circle(back.x - 3, back.y - 3, 4, A(White, 0.10f));
            float ang = Mathf.Atan2(n.y, n.x);
            k.EllipseRot(L.Mouth.x, L.Mouth.y, 31, 8.5f, ang, g.T(Hex(0x0C1210)));
            k.EllipseRot(L.Mouth.x, L.Mouth.y, 31, 8.5f, ang, A(White, 0.25f), true, 1.4f);
            k.EllipseRot(L.Mouth.x + d.x * 1.5f, L.Mouth.y + d.y * 1.5f, 24, 6, ang, g.KeyHot);
            k.Circle(pivot.x, pivot.y, 4.5f, g.T(Hex(0x1E2024)));
        }

        private static void Rails(Sk k, Vector2 a, Vector2 b, Color c, Color lit)
        {
            var d = (b - a).normalized; var n = new Vector2(-d.y, d.x) * 3;
            k.Line(a.x + n.x, a.y + n.y, b.x + n.x, b.y + n.y, c, 3.2f);
            k.Line(a.x - n.x, a.y - n.y, b.x - n.x, b.y - n.y, c, 3.2f);
            k.Line(a.x + n.x - 1, a.y + n.y - 1, b.x + n.x - 1, b.y + n.y - 1, lit, 1f);
        }

        private static void Spring(Sk k, Vector2 a, Vector2 b, Color c)
        {
            var d = b - a; var n = new Vector2(-d.y, d.x).normalized * 2.6f;
            int z = 14;
            var pts = new List<float> { a.x, a.y };
            for (int i = 1; i < z; i++)
            {
                var p = Vector2.Lerp(a, b, (float)i / z) + (i % 2 == 0 ? n : -n);
                pts.Add(p.x); pts.Add(p.y);
            }
            pts.Add(b.x); pts.Add(b.y);
            k.PolyStroke(c, 1.1f, false, pts.ToArray());
        }

        private static void Cabinet(Sk k, LabGrade g, float x, float top, float w, float h)
        {
            var body = g.T(Hex(0x3A4239)); var bodyD = g.T(Hex(0x262B25));
            k.Glow(x + w / 2 + 10, top + h + 2, w * 0.7f, 14, A(Black, 0.6f), 10);
            k.Poly(Sk.Shade(body, 0.6f), x + w, top, x + w + 10, top - 8, x + w + 10, top + h - 8, x + w, top + h);
            k.Poly(Sk.Lift(body, 0.1f), x, top, x + w, top, x + w + 10, top - 8, x + 10, top - 8);
            k.RectGrad(x, top, w, h, body, bodyD, 8);
            k.Line(x, top, x + w, top, A(g.Key, 0.25f), 1.2f);
            for (int i = 0; i < 2; i++)
            {
                float dy = top + 10 + i * (h / 2);
                k.RRect(x + 8, dy, w - 16, h / 2 - 16, 3, Sk.Lift(body, 0.04f));
                k.RRectStroke(x + 8, dy, w - 16, h / 2 - 16, 3, A(Black, 0.35f), 1);
                k.Rect(x + w / 2 - 14, dy + 10, 28, 9, A(Hex(0xE6E0D2), 0.55f));
                k.RRect(x + w / 2 - 16, dy + 26, 32, 5, 2, g.T(Hex(0x8E959D)));
            }
        }

        private static void Phone(Sk k, LabGrade g, float x, float baseY)
        {
            var body = g.T(Hex(0x77726A)); var bodyD = g.T(Hex(0x4E4A44));
            k.Ellipse(x + 34, baseY - 1, 36, 4, A(Black, 0.5f));
            k.Poly(bodyD, x, baseY - 2, x + 64, baseY - 2, x + 58, baseY - 24, x + 6, baseY - 24);
            k.Poly(body, x + 6, baseY - 24, x + 58, baseY - 24, x + 54, baseY - 30, x + 10, baseY - 30);
            // handset
            k.RRect(x + 2, baseY - 40, 60, 12, 6, g.T(Hex(0x3E3B37)));
            k.RRect(x + 4, baseY - 39, 56, 3, 1.5f, A(White, 0.15f));
            k.RRect(x - 2, baseY - 42, 16, 15, 6, g.T(Hex(0x3E3B37)));
            k.RRect(x + 50, baseY - 42, 16, 15, 6, g.T(Hex(0x3E3B37)));
            // keypad and the answering-machine window
            for (int r = 0; r < 3; r++) for (int c = 0; c < 3; c++) k.RRect(x + 30 + c * 7, baseY - 21 + r * 5.5f, 5, 3.5f, 1, g.T(Hex(0xC9C4B8)));
            k.RRect(x + 8, baseY - 20, 16, 7, 1.5f, Hex(0x14161A));
            // curly cord
            var pts = new List<float>();
            for (int i = 0; i <= 18; i++)
            {
                float t = i / 18f;
                pts.Add(x - 4 - t * 10 + Mathf.Sin(i * 2.2f) * 2.2f);
                pts.Add(baseY - 34 + t * 34 + Mathf.Cos(i * 2.2f) * 1.5f);
            }
            k.PolyStroke(g.T(Hex(0x2A2724)), 1.4f, false, pts.ToArray());
        }

        public static Vector2 PhoneLed(LabModel m) { return m.Workshop ? new Vector2(1056 + 5, 586 - 17) : new Vector2(914 + 5, 586 - 17); }

        private static void MailTray(Sk k, LabGrade g, float x, float baseY, int letters)
        {
            var wire = g.T(Hex(0x8A8F99));
            k.Ellipse(x + 22, baseY - 1, 26, 3.5f, A(Black, 0.45f));
            int n = Mathf.Clamp(letters, 0, 4);
            // envelopes, each tilted a little
            for (int i = 0; i < n; i++)
            {
                float t = i * 3.5f, lean = (i % 2 == 0 ? -1 : 1) * (1.5f + i);
                float ex = x + 4 + i * 2, ey = baseY - 30 - i * 3;
                k.Poly(A(Black, 0.25f), ex + 2 + lean, ey + 2 - t * 0.2f, ex + 38 + lean, ey + 1, ex + 38, baseY - 4, ex + 2, baseY - 4);
                k.Poly(g.T(i == n - 1 ? Hex(0xF3EEE4) : Hex(0xDCD5C6)), ex + lean, ey - t * 0.2f, ex + 36 + lean, ey - 1, ex + 36, baseY - 6, ex, baseY - 6);
                k.Line(ex + lean, ey, ex + 18 + lean * 0.5f, ey + 10, A(Black, 0.18f), 1);
                k.Line(ex + 18 + lean * 0.5f, ey + 10, ex + 36 + lean, ey - 1, A(Black, 0.18f), 1);
                if (i == n - 1) k.Rect(ex + 26 + lean, ey + 3, 6, 7, Hex(0xC23A30, 0.85f));
            }
            // the wire tray around them
            k.PolyStroke(wire, 1.6f, false, x, baseY - 22, x + 4, baseY - 2, x + 42, baseY - 2, x + 46, baseY - 22);
            k.Line(x + 2, baseY - 12, x + 44, baseY - 12, wire, 1.2f);
            k.Line(x + 4, baseY - 2, x + 42, baseY - 2, wire, 2f);
        }

        private static void Stool(Sk k, LabGrade g, float x, float seatY)
        {
            float floorY = seatY + 94;
            k.Glow(x + 8, floorY, 46, 10, A(Black, 0.6f), 8);
            var leg = g.T(Hex(0x2E3238));
            k.Line(x - 18, seatY + 6, x - 28, floorY, leg, 4);
            k.Line(x + 18, seatY + 6, x + 28, floorY, leg, 4);
            k.Line(x + 2, seatY + 8, x + 4, floorY - 12, Sk.Shade(leg, 0.7f), 3.5f);
            k.EllipseStroke(x, seatY + 58, 22, 5, leg, 2.5f);
            k.Ellipse(x, seatY + 4, 30, 9, g.T(Hex(0x1C1A18)));
            k.Ellipse(x, seatY, 30, 9, g.T(Hex(0x3C302A)));
            k.Ellipse(x - 6, seatY - 2, 16, 4, A(g.Key, 0.12f));
        }

        private static void Cartons(Sk k, LabGrade g, float x, float baseY, int n)
        {
            n = Mathf.Clamp(n, 0, 6);
            // bottom row of three, then two, then one
            int[] row = { 0, 0, 0, 1, 1, 2 };
            int[] col = { 0, 1, 2, 0, 1, 0 };
            for (int i = 0; i < n; i++)
            {
                float bx = x + col[i] * 66 + row[i] * 33, by = baseY - row[i] * 44;
                Box(k, g, bx, by, 64, 44, Hex(0x8F6E46));
                k.Rect(bx + 8, by - 36, 18, 12, A(Hex(0xF3EEE4), 0.75f));
                k.Rect(bx + 10, by - 33, 12, 1.2f, A(Black, 0.4f));
                k.Rect(bx + 10, by - 29, 9, 1.2f, A(Black, 0.4f));
            }
        }

        private static void SecondBench(Sk k, LabGrade g, LabModel m)
        {
            // oscilloscope
            float ox = 726, oy = 520;
            k.Ellipse(ox + 52, 584, 58, 6, A(Black, 0.5f));
            k.Poly(g.T(Hex(0x24282E)), ox + 100, oy, ox + 112, oy - 10, ox + 112, oy + 52, ox + 100, oy + 62);
            k.Poly(g.T(Hex(0x4A5059)), ox, oy, ox + 100, oy, ox + 112, oy - 10, ox + 12, oy - 10);
            k.RectGrad(ox, oy, 100, 62, g.T(Hex(0x3A4048)), g.T(Hex(0x2A2F36)), 6);
            k.RRect(ox + 8, oy + 8, 56, 44, 3, Hex(0x081A12));
            for (int i = 1; i < 4; i++) k.Line(ox + 8 + i * 14, oy + 8, ox + 8 + i * 14, oy + 52, A(Hex(0x3DDC97), 0.12f), 0.8f);
            for (int i = 1; i < 3; i++) k.Line(ox + 8, oy + 8 + i * 14.6f, ox + 64, oy + 8 + i * 14.6f, A(Hex(0x3DDC97), 0.12f), 0.8f);
            for (int i = 0; i < 4; i++) k.Circle(ox + 78 + (i % 2) * 12, oy + 16 + (i / 2) * 16, 4, g.T(Hex(0x1A1C20)));
            k.Circle(ox + 84, oy + 50, 3, Hex(0x2EC4B6));
            k.Line(ox, oy, ox + 100, oy, A(White, 0.12f), 1);
            // bench power supply
            float sx = 850, sy = 544;
            k.Ellipse(sx + 34, 584, 40, 5, A(Black, 0.5f));
            k.Poly(g.T(Hex(0x5A5F66)), sx, sy, sx + 64, sy, sx + 72, sy - 7, sx + 8, sy - 7);
            k.RectGrad(sx, sy, 64, 38, g.T(Hex(0x4A4F57)), g.T(Hex(0x33373D)), 5);
            k.RRect(sx + 6, sy + 6, 24, 10, 1.5f, Hex(0x1A0A08));
            k.RRect(sx + 34, sy + 6, 24, 10, 1.5f, Hex(0x1A0A08));
            k.Rect(sx + 8, sy + 8, 20, 6, A(Hex(0xFF5A4E), 0.85f));
            k.Rect(sx + 36, sy + 8, 20, 6, A(Hex(0x9BD94C), 0.85f));
            k.Circle(sx + 16, sy + 27, 4.5f, g.T(Hex(0x1A1C20)));
            k.Circle(sx + 44, sy + 27, 4.5f, g.T(Hex(0x1A1C20)));
            k.Circle(sx + 56, sy + 30, 2, Hex(0xB8352C));
            k.Circle(sx + 60, sy + 30, 2, Hex(0x1A1A1A));
            // a rival's handset, opened up for a look inside (or our own prototype, when there is one)
            float rx = 940;
            if (m.Prototyping) ProtoShell(k, g, m, rx);
            else
            {
                k.Poly(A(Black, 0.4f), rx + 4, 566, rx + 40, 566, rx + 46, 588, rx + 2, 588);
                k.Poly(Hex(0x7A8CA3), rx, 562, rx + 34, 562, rx + 40, 584, rx - 2, 584);
                k.Poly(Hex(0x1F3B2E), rx + 4, 565, rx + 30, 565, rx + 34, 581, rx + 2, 581);
                k.Rect(rx + 12, 568, 10, 6, Hex(0x14161A));
            }
            k.RRect(rx + 46, 572, 26, 10, 2, Hex(0x5A6878));
            // pendant lamp over the second bench
            float lx = 874;
            k.Line(lx, 0, lx, 318, Hex(0x14161A), 2);
            k.Poly(g.T(Hex(0x2B4A3E)), lx - 8, 318, lx + 8, 318, lx + 34, 352, lx - 34, 352);
            k.Poly(A(White, 0.12f), lx - 8, 318, lx - 2, 318, lx - 22, 352, lx - 34, 352);
            k.Ellipse(lx, 352, 34, 5, g.T(Hex(0x0C1210)));
            k.Ellipse(lx, 353, 24, 3.5f, g.KeyHot);
        }

        // ---------------------------------------------------------------- light layer

        public static void Light(ILabPen pen, LabModel m)
        {
            var k = new Sk(pen);
            var g = LabGrade.For(m.Era);
            var L = Lamp(m);
            // the warm wash on the wall behind the lamp
            k.Glow(L.Mouth.x + 10, L.Mouth.y + 40, 440, 320, A(g.Key, 0.17f), 18);
            // the cone, brighter near the lamp
            var poolL = new Vector2(L.Aim.x - L.PoolRx, L.Aim.y + 6);
            var poolR = new Vector2(L.Aim.x + L.PoolRx, L.Aim.y + 6);
            k.QuadGrad(L.M1.x, L.M1.y, L.M2.x, L.M2.y, poolR.x, poolR.y, poolL.x, poolL.y, A(g.Key, 0.13f), A(g.Key, 0.04f), 14);
            // the pool on the bench and its spill onto the floor
            k.Glow(L.Aim.x, L.Aim.y + 6, L.PoolRx + 30, L.PoolRy + 8, A(g.Key, 0.42f), 14);
            k.Glow(L.Aim.x, L.Aim.y + 4, L.PoolRx * 0.55f, L.PoolRy * 0.6f, A(g.KeyHot, 0.20f), 10);
            k.Glow(L.Aim.x + 10, 830, L.PoolRx + 140, 70, A(g.Key, 0.10f), 12);
            // hot core at the mouth
            var dn = (L.Aim - L.Mouth).normalized;
            k.Glow(L.Mouth.x + dn.x * 22, L.Mouth.y + dn.y * 22, 60, 46, A(g.KeyHot, 0.38f), 12);
            if (m.Workshop)
            {
                // pendant over the second bench, the strip light under the trophy shelf
                k.QuadGrad(850, 354, 898, 354, 1020, 586, 690, 586, A(g.Key, 0.10f), A(g.Key, 0.03f), 12);
                k.Glow(856, 582, 200, 28, A(g.Key, 0.35f), 12);
                k.Glow(874, 362, 60, 26, A(g.KeyHot, 0.40f), 10);
                var sh = ShelfRange(m);
                k.QuadGrad(sh.x + 6, sh.y - 68, sh.z - 6, sh.y - 68, sh.z + 10, sh.y, sh.x - 10, sh.y, A(g.Key, 0.16f), A(g.Key, 0.02f), 8);
            }
            // cool rim from the window: a pane-shaped patch on the floor
            var win = WindowRect(m);
            k.Glow(win.center.x - 30, 770, win.width * 0.8f, 70, A(g.Rim, 0.08f), 12);
            k.Glow(win.center.x, win.center.y, win.width * 0.9f, win.height * 0.8f, A(g.Rim, 0.06f), 10);
        }

        // ---------------------------------------------------------------- vignette

        public static void Vignette(ILabPen pen)
        {
            var k = new Sk(pen);
            k.Vignette(-40, -40, W + 80, H + 80, 300, A(Hex(0x05060A), 0.62f), 14);
            k.RectGrad(-40, -40, W + 80, 150, A(Hex(0x05060A), 0.55f), A(Hex(0x05060A), 0f), 10);
            k.RectGrad(-40, H - 110, W + 80, 150, A(Hex(0x05060A), 0f), A(Hex(0x05060A), 0.45f), 10);
        }
    }
}
