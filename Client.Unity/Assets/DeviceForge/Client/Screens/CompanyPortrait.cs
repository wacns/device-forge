using System;
using System.Collections.Generic;
using DeviceForge.Client.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// A lead's vector portrait (GAME_DESIGN §11.1, §14.4), drawn with Painter2D from the seed in
    /// Lead.Portrait: shoulders, neck, head, one of 12 hair silhouettes, a few features, lit from the
    /// top left. The same seed always draws the same face. Public so the lab or a toast can reuse it.
    /// </summary>
    public sealed class LeadPortrait : Drawn
    {
        public int Seed;
        public bool Locked;          // an empty or locked seat: a dim silhouette with no features
        public bool Empty;           // an open seat nobody fills yet: the silhouette without the padlock
        public Color Accent = Theme.Amber;

        // Art palette for faces (skin, hair, clothes). Muted so it sits on the graphite panels.
        private static readonly Color[] Skins = { Theme.Hex(0xF1C9A5), Theme.Hex(0xE0AC84), Theme.Hex(0xC68B62), Theme.Hex(0xA66F4B), Theme.Hex(0x7E5136), Theme.Hex(0x5C3B27) };
        private static readonly Color[] Hairs = { Theme.Hex(0x1E1A17), Theme.Hex(0x3B2A20), Theme.Hex(0x6B4A2F), Theme.Hex(0xA8743E), Theme.Hex(0xD8B370), Theme.Hex(0x8C8C8C), Theme.Hex(0xC9C4BC), Theme.Hex(0x7A2E22) };
        private static readonly Color[] Clothes = { Theme.Hex(0x34495E), Theme.Hex(0x4B3F5E), Theme.Hex(0x2F5C55), Theme.Hex(0x5E4A35), Theme.Hex(0x6B2F33), Theme.Hex(0x3A4A2E), Theme.Hex(0x50565F), Theme.Hex(0x2E3F66) };

        public LeadPortrait(int seed, float size = 96)
        {
            Seed = seed;
            style.width = size; style.height = size;
            style.flexShrink = 0;
            pickingMode = PickingMode.Ignore;
        }

        private static Color Shade(Color c, float k) { return new Color(c.r * k, c.g * k, c.b * k, c.a); }
        private static Color A(Color c, float a) { return new Color(c.r, c.g, c.b, a); }

        protected override void Draw(Painter2D p, Rect r)
        {
            float s = Mathf.Min(r.width, r.height);
            var box = new Rect(r.center.x - s / 2, r.center.y - s / 2, s, s);
            // backdrop: panel with a warm key light from the top left
            FillRoundRect(p, box, s * 0.14f, Theme.Raised);
            // (the key light is carried by the face shading below: a glow disc here spilled outside the frame)

            var rng = new System.Random(Seed * 7919 + 17);
            var skin = Skins[rng.Next(Skins.Length)];
            var hair = Hairs[rng.Next(Hairs.Length)];
            var cloth = Clothes[rng.Next(Clothes.Length)];
            int hairShape = rng.Next(12);
            bool glasses = rng.NextDouble() < 0.28;
            float headW = 0.92f + 0.16f * (float)rng.NextDouble();
            float smile = (float)rng.NextDouble();
            bool beard = hairShape != 3 && hairShape != 2 && rng.NextDouble() < 0.18;

            if (Locked)
            {
                skin = Theme.Raised2; hair = Theme.Hairline; cloth = Theme.Hairline;
                glasses = false; beard = false;
            }

            var c = new Vector2(box.center.x, box.yMin + s * 0.44f);
            float hr = s * 0.2f;
            float rx = hr * headW, ry = hr * 1.08f;

            // hair that sits behind the head
            p.fillColor = Shade(hair, 0.85f);
            switch (hairShape)
            {
                case 2: Ellipse(p, c + new Vector2(0, hr * 0.15f), rx * 1.2f, ry * 1.12f); p.Fill(); break;   // bob
                case 3: // long
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(-rx * 1.18f, -hr * 0.1f));
                    p.BezierCurveTo(c + new Vector2(-rx * 1.3f, -hr * 1.6f), c + new Vector2(rx * 1.3f, -hr * 1.6f), c + new Vector2(rx * 1.18f, -hr * 0.1f));
                    p.LineTo(c + new Vector2(rx * 1.3f, hr * 1.55f));
                    p.LineTo(c + new Vector2(-rx * 1.3f, hr * 1.55f));
                    p.ClosePath(); p.Fill(); break;
                case 5: Circle(p, c + new Vector2(0, -hr * 0.3f), hr * 1.42f, Shade(hair, 0.9f)); break;      // full curls
                case 8: // ponytail
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(rx * 0.6f, -hr * 0.6f));
                    p.BezierCurveTo(c + new Vector2(rx * 1.9f, -hr * 0.4f), c + new Vector2(rx * 1.5f, hr * 0.9f), c + new Vector2(rx * 1.15f, hr * 1.2f));
                    p.BezierCurveTo(c + new Vector2(rx * 1.2f, hr * 0.5f), c + new Vector2(rx * 1.1f, 0), c + new Vector2(rx * 0.7f, -hr * 0.2f));
                    p.ClosePath(); p.Fill(); break;
            }

            // shoulders and collar
            float shY = box.yMax;
            var neckTop = c + new Vector2(0, ry * 0.7f);
            p.fillColor = Shade(skin, 0.72f);
            p.BeginPath();
            p.MoveTo(neckTop + new Vector2(-hr * 0.38f, 0));
            p.LineTo(neckTop + new Vector2(hr * 0.38f, 0));
            p.LineTo(neckTop + new Vector2(hr * 0.42f, hr * 0.75f));
            p.LineTo(neckTop + new Vector2(-hr * 0.42f, hr * 0.75f));
            p.ClosePath(); p.Fill();

            float sw = s * 0.36f;
            var shTop = new Vector2(c.x, neckTop.y + hr * 0.55f);
            p.fillColor = cloth;
            p.BeginPath();
            p.MoveTo(new Vector2(c.x - sw, shY));
            p.BezierCurveTo(new Vector2(c.x - sw, shTop.y + hr * 0.2f), new Vector2(c.x - sw * 0.6f, shTop.y), new Vector2(c.x - hr * 0.45f, shTop.y));
            p.LineTo(new Vector2(c.x + hr * 0.45f, shTop.y));
            p.BezierCurveTo(new Vector2(c.x + sw * 0.6f, shTop.y), new Vector2(c.x + sw, shTop.y + hr * 0.2f), new Vector2(c.x + sw, shY));
            p.ClosePath(); p.Fill();
            // light from the top left on the near shoulder, shade on the far one
            p.fillColor = A(Color.white, Locked ? 0.02f : 0.08f);
            p.BeginPath();
            p.MoveTo(new Vector2(c.x - sw, shY));
            p.BezierCurveTo(new Vector2(c.x - sw, shTop.y + hr * 0.2f), new Vector2(c.x - sw * 0.6f, shTop.y), new Vector2(c.x - hr * 0.45f, shTop.y));
            p.LineTo(new Vector2(c.x - hr * 0.2f, shY));
            p.ClosePath(); p.Fill();
            p.fillColor = A(Color.black, 0.18f);
            p.BeginPath();
            p.MoveTo(new Vector2(c.x + sw, shY));
            p.BezierCurveTo(new Vector2(c.x + sw, shTop.y + hr * 0.2f), new Vector2(c.x + sw * 0.75f, shTop.y + hr * 0.05f), new Vector2(c.x + sw * 0.55f, shTop.y + hr * 0.1f));
            p.LineTo(new Vector2(c.x + sw * 0.45f, shY));
            p.ClosePath(); p.Fill();
            // collar V
            p.fillColor = Shade(skin, 0.8f);
            p.BeginPath();
            p.MoveTo(new Vector2(c.x - hr * 0.42f, shTop.y));
            p.LineTo(new Vector2(c.x + hr * 0.42f, shTop.y));
            p.LineTo(new Vector2(c.x, shTop.y + hr * 0.55f));
            p.ClosePath(); p.Fill();
            Line(p, new Vector2(c.x - hr * 0.42f, shTop.y), new Vector2(c.x, shTop.y + hr * 0.55f), Shade(cloth, 1.35f), Mathf.Max(1, s * 0.015f));
            Line(p, new Vector2(c.x + hr * 0.42f, shTop.y), new Vector2(c.x, shTop.y + hr * 0.55f), Shade(cloth, 1.35f), Mathf.Max(1, s * 0.015f));

            // ears
            Circle(p, c + new Vector2(-rx * 0.98f, hr * 0.08f), hr * 0.2f, Shade(skin, 0.82f));
            Circle(p, c + new Vector2(rx * 0.98f, hr * 0.08f), hr * 0.2f, Shade(skin, 0.7f));

            // head: base, shade on the lower right, highlight on the upper left
            p.fillColor = skin;
            Ellipse(p, c, rx, ry); p.Fill();
            p.fillColor = A(Color.black, Locked ? 0.05f : 0.16f);
            p.BeginPath();
            p.MoveTo(c + new Vector2(rx, 0));
            p.BezierCurveTo(c + new Vector2(rx, ry * 0.56f), c + new Vector2(rx * 0.56f, ry), c + new Vector2(0, ry));
            p.BezierCurveTo(c + new Vector2(rx * 0.5f, ry * 0.7f), c + new Vector2(rx * 0.78f, ry * 0.4f), c + new Vector2(rx, 0));
            p.ClosePath(); p.Fill();
            p.fillColor = A(Color.white, Locked ? 0.03f : 0.13f);
            Ellipse(p, c + new Vector2(-rx * 0.35f, -ry * 0.4f), rx * 0.4f, ry * 0.3f); p.Fill();

            if (beard)
            {
                p.fillColor = Shade(hair, 0.95f);
                p.BeginPath();
                p.MoveTo(c + new Vector2(-rx * 0.95f, ry * 0.1f));
                p.BezierCurveTo(c + new Vector2(-rx * 0.9f, ry * 1.2f), c + new Vector2(rx * 0.9f, ry * 1.2f), c + new Vector2(rx * 0.95f, ry * 0.1f));
                p.BezierCurveTo(c + new Vector2(rx * 0.6f, ry * 0.5f), c + new Vector2(-rx * 0.6f, ry * 0.5f), c + new Vector2(-rx * 0.95f, ry * 0.1f));
                p.ClosePath(); p.Fill();
            }

            // hair on top of the head
            p.fillColor = hair;
            DrawHairFront(p, hairShape, c, rx, ry, hr, hair, rng);

            if (!Locked)
            {
                // features
                var ink = Shade(skin, 0.35f);
                float ey = c.y + ry * 0.05f, ex = rx * 0.38f;
                Circle(p, new Vector2(c.x - ex, ey), Mathf.Max(1.2f, hr * 0.085f), Theme.Hex(0x1A1716));
                Circle(p, new Vector2(c.x + ex, ey), Mathf.Max(1.2f, hr * 0.085f), Theme.Hex(0x1A1716));
                float bw = Mathf.Max(1, hr * 0.07f);
                Line(p, new Vector2(c.x - ex - hr * 0.16f, ey - hr * 0.24f), new Vector2(c.x - ex + hr * 0.14f, ey - hr * 0.28f), Shade(hair, 0.8f), bw);
                Line(p, new Vector2(c.x + ex - hr * 0.14f, ey - hr * 0.28f), new Vector2(c.x + ex + hr * 0.16f, ey - hr * 0.24f), Shade(hair, 0.8f), bw);
                // nose shadow on the lit-away side
                Line(p, new Vector2(c.x + hr * 0.04f, ey + hr * 0.12f), new Vector2(c.x + hr * 0.1f, ey + hr * 0.34f), A(ink, 0.6f), Mathf.Max(1, hr * 0.06f));
                // mouth
                p.strokeColor = A(ink, 0.9f); p.lineWidth = Mathf.Max(1, hr * 0.07f); p.lineCap = LineCap.Round;
                p.BeginPath();
                var m0 = new Vector2(c.x - hr * 0.22f, ey + hr * 0.55f);
                var m1 = new Vector2(c.x + hr * 0.22f, ey + hr * 0.55f);
                p.MoveTo(m0);
                p.QuadraticCurveTo(new Vector2(c.x, ey + hr * (0.55f + 0.22f * smile)), m1);
                p.Stroke();
                if (glasses)
                {
                    p.strokeColor = Theme.Hex(0x22252B); p.lineWidth = Mathf.Max(1, hr * 0.07f);
                    p.BeginPath(); p.Arc(new Vector2(c.x - ex, ey), hr * 0.24f, 0, 360); p.Stroke();
                    p.BeginPath(); p.Arc(new Vector2(c.x + ex, ey), hr * 0.24f, 0, 360); p.Stroke();
                    Line(p, new Vector2(c.x - ex + hr * 0.24f, ey), new Vector2(c.x + ex - hr * 0.24f, ey), Theme.Hex(0x22252B), Mathf.Max(1, hr * 0.06f));
                }
                // rim light along the upper-left edge of the head
                p.strokeColor = A(Theme.Paper, 0.35f); p.lineWidth = Mathf.Max(1, s * 0.012f);
                p.BeginPath(); p.Arc(c, Mathf.Max(rx, ry) * 0.99f, 195, 255); p.Stroke();
            }
            else if (!Empty)
            {
                var lockC = new Vector2(c.x, c.y);
                FillRoundRect(p, new Rect(lockC.x - hr * 0.35f, lockC.y - hr * 0.05f, hr * 0.7f, hr * 0.55f), hr * 0.08f, Theme.TextFaint);
                p.strokeColor = Theme.TextFaint; p.lineWidth = Mathf.Max(1.5f, hr * 0.1f);
                p.BeginPath(); p.Arc(new Vector2(lockC.x, lockC.y - hr * 0.05f), hr * 0.22f, 180, 360); p.Stroke();
            }
            StrokeRoundRect(p, box, s * 0.14f, Locked ? Theme.Hairline : A(Accent, 0.35f), 1);
        }

        private static void DrawHairFront(Painter2D p, int shape, Vector2 c, float rx, float ry, float hr, Color hair, System.Random rng)
        {
            switch (shape)
            {
                case 0: // close crop
                case 2: // bob (front)
                case 3: // long (front)
                case 7: // buzz
                {
                    if (shape == 7) p.fillColor = new Color(hair.r, hair.g, hair.b, 0.75f);
                    Cap(p, c, rx, ry, shape == 7 ? -0.42f : -0.3f, shape == 2 || shape == 3 ? 0.25f : 0.12f);
                    p.Fill();
                    break;
                }
                case 1: // side part with a swept fringe
                    Cap(p, c, rx, ry, -0.35f, 0.1f); p.Fill();
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(-rx * 0.2f, -ry * 1.02f));
                    p.BezierCurveTo(c + new Vector2(rx * 0.6f, -ry * 1.0f), c + new Vector2(rx * 1.0f, -ry * 0.5f), c + new Vector2(rx * 1.02f, -ry * 0.1f));
                    p.BezierCurveTo(c + new Vector2(rx * 0.6f, -ry * 0.55f), c + new Vector2(0, -ry * 0.45f), c + new Vector2(-rx * 0.2f, -ry * 1.02f));
                    p.ClosePath(); p.Fill();
                    break;
                case 4: // bun
                    Cap(p, c, rx, ry, -0.4f, 0.1f); p.Fill();
                    Circle(p, c + new Vector2(0, -ry * 1.12f), hr * 0.36f, hair);
                    break;
                case 5: // curls: a scalloped hairline
                    Cap(p, c, rx, ry, -0.4f, 0.05f); p.Fill();
                    for (int i = 0; i < 7; i++)
                    {
                        float t = Mathf.Lerp(-0.9f, 0.9f, i / 6f);
                        Circle(p, c + new Vector2(rx * t, -ry * (0.48f + 0.42f * t * t)), hr * 0.2f, hair);
                    }
                    break;
                case 6: // quiff
                    Cap(p, c, rx, ry, -0.45f, 0.08f); p.Fill();
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(-rx * 0.7f, -ry * 0.7f));
                    p.BezierCurveTo(c + new Vector2(-rx * 0.5f, -ry * 1.6f), c + new Vector2(rx * 0.7f, -ry * 1.55f), c + new Vector2(rx * 0.75f, -ry * 0.75f));
                    p.ClosePath(); p.Fill();
                    break;
                case 8: // ponytail (front is a smooth cap)
                    Cap(p, c, rx, ry, -0.4f, 0.12f); p.Fill();
                    break;
                case 9: // centre part
                    Cap(p, c, rx, ry, -0.25f, 0.2f); p.Fill();
                    Line(p, c + new Vector2(0, -ry * 1.04f), c + new Vector2(0, -ry * 0.55f), new Color(0, 0, 0, 0.25f), Mathf.Max(1, hr * 0.06f));
                    break;
                case 10: // receding: patches over the ears only
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(-rx * 1.02f, ry * 0.1f));
                    p.BezierCurveTo(c + new Vector2(-rx * 1.05f, -ry * 0.6f), c + new Vector2(-rx * 0.7f, -ry * 0.9f), c + new Vector2(-rx * 0.45f, -ry * 0.9f));
                    p.LineTo(c + new Vector2(-rx * 0.8f, -ry * 0.2f));
                    p.ClosePath(); p.Fill();
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(rx * 1.02f, ry * 0.1f));
                    p.BezierCurveTo(c + new Vector2(rx * 1.05f, -ry * 0.6f), c + new Vector2(rx * 0.7f, -ry * 0.9f), c + new Vector2(rx * 0.45f, -ry * 0.9f));
                    p.LineTo(c + new Vector2(rx * 0.8f, -ry * 0.2f));
                    p.ClosePath(); p.Fill();
                    break;
                case 11: // spikes
                    Cap(p, c, rx, ry, -0.4f, 0.08f); p.Fill();
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(-rx * 0.95f, -ry * 0.45f));
                    for (int i = 0; i <= 8; i++)
                    {
                        float t = Mathf.Lerp(-0.95f, 0.95f, i / 8f);
                        float yBase = -ry * (0.45f + 0.5f * (1 - t * t));
                        float spike = (i % 2 == 0) ? 0.25f + 0.1f * (float)rng.NextDouble() : 0;
                        p.LineTo(c + new Vector2(rx * t, yBase - ry * spike));
                    }
                    p.LineTo(c + new Vector2(rx * 0.95f, -ry * 0.45f));
                    p.ClosePath(); p.Fill();
                    break;
            }
        }

        /// <summary>Hair cap: the top of the head down to a hairline (fraction of ry, negative is up), with sideburns to sideY.</summary>
        private static void Cap(Painter2D p, Vector2 c, float rx, float ry, float hairline, float sideY)
        {
            float ox = rx * 1.06f, oy = ry * 1.08f;
            p.BeginPath();
            p.MoveTo(c + new Vector2(-ox, ry * sideY));
            p.BezierCurveTo(c + new Vector2(-ox, -oy * 0.6f), c + new Vector2(-ox * 0.6f, -oy), c + new Vector2(0, -oy));
            p.BezierCurveTo(c + new Vector2(ox * 0.6f, -oy), c + new Vector2(ox, -oy * 0.6f), c + new Vector2(ox, ry * sideY));
            p.LineTo(c + new Vector2(rx * 0.86f, ry * sideY));
            p.BezierCurveTo(c + new Vector2(rx * 0.85f, ry * hairline), c + new Vector2(rx * 0.4f, ry * (hairline - 0.12f)), c + new Vector2(0, ry * (hairline - 0.1f)));
            p.BezierCurveTo(c + new Vector2(-rx * 0.4f, ry * (hairline - 0.12f)), c + new Vector2(-rx * 0.85f, ry * hairline), c + new Vector2(-rx * 0.86f, ry * sideY));
            p.ClosePath();
        }

        private static void Ellipse(Painter2D p, Vector2 c, float rx, float ry)
        {
            const float k = 0.5523f;
            p.BeginPath();
            p.MoveTo(c + new Vector2(rx, 0));
            p.BezierCurveTo(c + new Vector2(rx, ry * k), c + new Vector2(rx * k, ry), c + new Vector2(0, ry));
            p.BezierCurveTo(c + new Vector2(-rx * k, ry), c + new Vector2(-rx, ry * k), c + new Vector2(-rx, 0));
            p.BezierCurveTo(c + new Vector2(-rx, -ry * k), c + new Vector2(-rx * k, -ry), c + new Vector2(0, -ry));
            p.BezierCurveTo(c + new Vector2(rx * k, -ry), c + new Vector2(rx, -ry * k), c + new Vector2(rx, 0));
            p.ClosePath();
        }
    }
}
