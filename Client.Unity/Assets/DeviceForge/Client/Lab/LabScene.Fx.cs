using UnityEngine;

namespace DeviceForge.Client.Lab
{
    public static partial class LabScene
    {
        public static Vector2 IronTip(LabModel m) { float x1 = m.Workshop ? 636 : 884; return new Vector2(x1 - 150 + 60, 586); }
        public static Vector2 PipOnBench(LabModel m) { return new Vector2((m.Workshop ? 232 : 376) + 60, 580); }

        /// <summary>
        /// The live layer, repainted every frame: dust motes drifting in the lamp's cone, the iron's tip
        /// and its thread of smoke, the phone's message light, Pip blinking, a car passing outside and,
        /// in the Workshop, the scope trace. <paramref name="t"/> is seconds.
        /// </summary>
        public static void Fx(ILabPen pen, LabModel m, float t)
        {
            var k = new Sk(pen);
            var g = LabGrade.For(m.Era);
            var L = Lamp(m);

            // dust motes inside the cone
            var poolL = new Vector2(L.Aim.x - L.PoolRx * 0.9f, L.Aim.y);
            var poolR = new Vector2(L.Aim.x + L.PoolRx * 0.9f, L.Aim.y);
            for (int i = 0; i < 30; i++)
            {
                float speed = 0.010f + 0.012f * Sk.Hash(i * 7 + 3);
                float u = Mathf.Repeat(Sk.Hash(i * 13 + 1) - t * speed, 1f);
                float v = Mathf.Clamp01(Sk.Hash(i * 29 + 5) + 0.06f * Mathf.Sin(t * (0.3f + 0.4f * Sk.Hash(i)) + i * 1.7f));
                var top = Vector2.Lerp(L.M1, L.M2, v);
                var bot = Vector2.Lerp(poolL, poolR, v);
                var p = Vector2.Lerp(top, bot, 0.08f + u * 0.86f);
                p.x += 4 * Mathf.Sin(t * 0.7f + i * 2.3f);
                float twinkle = 0.55f + 0.45f * Mathf.Sin(t * (1.2f + Sk.Hash(i + 40) * 2f) + i);
                float a = Mathf.Sin(Mathf.PI * u) * 0.55f * twinkle;
                float r = 0.9f + 1.3f * Sk.Hash(i * 3 + 11);
                k.Circle(p.x, p.y, r, A(g.KeyHot, a));
            }

            // the iron's tip and a thread of rosin smoke
            var tip = IronTip(m);
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 2.1f);
            k.Glow(tip.x, tip.y, 9, 7, A(Hex(0xFF7A2E), 0.55f + 0.2f * pulse), 6);
            k.Circle(tip.x, tip.y, 1.6f, Hex(0xFFD08A));
            for (int s = 0; s < 3; s++)
            {
                float ph = t * 0.55f + s * 2.1f;
                float x0 = tip.x, y0 = tip.y - 4;
                float sway = 7 * Mathf.Sin(ph) + 3 * Mathf.Sin(ph * 2.3f);
                float rise = 70 + 14 * s;
                k.Curve(x0, y0, x0 + sway * 0.4f, y0 - rise * 0.35f, x0 - sway, y0 - rise * 0.7f, x0 + sway * 0.6f + 6, y0 - rise, A(Hex(0xE8ECF1), 0.06f - s * 0.012f), 2.2f + s);
            }

            // the phone: a blinking message light while offers wait, a dim green otherwise
            var led = PhoneLed(m);
            if (m.OffersOpen > 0)
            {
                bool on = Mathf.Repeat(t, 1.3f) < 0.65f;
                if (on) k.Glow(led.x, led.y, 12, 10, A(Hex(0xFF5A4E), 0.55f), 6);
                k.Circle(led.x, led.y, 2.2f, on ? Hex(0xFF8A80) : Hex(0x5A1A16));
            }
            else
            {
                k.Circle(led.x, led.y, 1.8f, Hex(0x3A8A5A));
            }

            // Pip blinks every few seconds
            var pip = PipOnBench(m);
            float bt = Mathf.Repeat(t + 1.3f, 5.2f);
            if (bt < 0.14f)
            {
                k.Rect(pip.x + 7.2f, pip.y - 30.6f, 10, 5.6f, Hex(0x9FB28A));
                k.Line(pip.x + 8, pip.y - 27.8f, pip.x + 10.6f, pip.y - 27.8f, Hex(0x1C2418), 1.1f);
                k.Line(pip.x + 13.6f, pip.y - 27.8f, pip.x + 16.2f, pip.y - 27.8f, Hex(0x1C2418), 1.1f);
            }

            // a car passes in the street now and then
            var win = WindowRect(m);
            float ct = Mathf.Repeat(t, 23f);
            if (ct < 3.2f)
            {
                float f = ct / 3.2f;
                float cx = Mathf.Lerp(win.x + 16, win.xMax - 16, f);
                float a = Mathf.Sin(Mathf.PI * f) * 0.5f;
                k.Glow(cx, win.yMax - 12, 22, 6, A(Hex(0xFFF2D0), a), 6);
            }

            if (m.Workshop)
            {
                // the scope trace
                float ox = 734, oy = 528, w = 56, h = 44;
                var pts = new float[2 * 41];
                for (int i = 0; i <= 40; i++)
                {
                    float x = i / 40f;
                    pts[2 * i] = ox + x * w;
                    pts[2 * i + 1] = oy + h / 2 + Mathf.Sin(x * 12f - t * 3f) * h * 0.28f * (0.7f + 0.3f * Mathf.Sin(t * 0.7f));
                }
                k.PolyStroke(A(Hex(0x3DDC97), 0.25f), 3.4f, false, pts);
                k.PolyStroke(A(Hex(0x8BFFC8), 0.95f), 1.2f, false, pts);
            }
        }
    }
}
