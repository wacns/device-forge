using System.Collections.Generic;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;

namespace DeviceForge.Client
{
    /// <summary>
    /// Sample phones from 2000 to 2026 and the pose to look at them in, for checking the 3D phone by eye
    /// (DevicePreview.ShowSample). They are descriptions, not saves: no game is needed and nothing is balanced.
    /// </summary>
    public static class DeviceGallery
    {
        public sealed class Sample
        {
            public string Name;              // also the file name of a screenshot
            public int Year;
            public DeviceSpec Spec;
            public Color Shell, Company;
            public float Yaw = -30f, Fold = -1f;   // Fold -1: the pose decides
            public bool XRay, Open = true;   // Open: a fold bent, a slider up
            public string Look;              // what must be true of the picture
        }

        private static Sample[] _all;
        public static Sample[] All { get { return _all ?? (_all = Make()); } }

        private static Placement At(int kind, int x, int y, int w = 1, int h = 1) { return new Placement { Kind = kind, X = x, Y = y, W = w, H = h }; }

        private static DeviceSpec Phone(int shape, int body, int screen, double diagonal, float w, float h, float t, int camera, int software, int network, params Placement[] parts)
        {
            bool slab = shape >= DeviceSpec.Touch;
            var s = new DeviceSpec
            {
                Shape = shape, Body = body, Screen = screen, Camera = camera, Software = software, Network = network, W = w, H = h, T = t,
                Cell = slab ? 14 : 8, Zone = slab ? 0 : (float)Defs.InputZoneMm[shape],
            };
            if (shape == DeviceSpec.Fold) s.HingeRow = Mathf.FloorToInt((h - 10) / 14f) / 2;
            s.Parts.AddRange(parts);
            return s.WithDiagonal(diagonal);
        }

        private static Sample[] Make()
        {
            const int cam = DeviceSpec.KCamera, front = DeviceSpec.KFrontCamera, face = DeviceSpec.KFaceKey, finger = DeviceSpec.KFingerKey;
            const int soc = 0, radio = 1;
            var l = new List<Sample>();
            Sample Add(string name, int year, DeviceSpec spec, int shell, int company, string look, float yaw = -30f)
            {
                var s = new Sample { Name = name, Year = year, Spec = spec, Shell = Theme.Shells[shell], Company = Theme.Company(company), Look = look, Yaw = yaw };
                l.Add(s);
                return s;
            }
            var first = Phone(0, 1, 1, 1.9, 50, 115, 18, 0, 1, 1, At(radio, 0, 0, 2, 2), At(soc, 2, 0, 2, 2));
            Add("2000_mono", 2000, first, 0, 0, "Unchanged from 0.2.0: stub antenna, rubber keys, green screen");
            Add("2000_xray", 2000, first, 0, 0, "Unchanged: board blocks and battery inside a clear shell", -20).XRay = true;
            Add("2001_compact", 2001, Phone(1, 3, 2, 2.0, 48, 100, 15, 0, 1, 2, At(radio, 0, 0, 2, 2), At(soc, 2, 0, 2, 2)), 1, 2, "Unchanged: grey screen, short keypad");
            var colour = Phone(1, 4, 4, 2.2, 48, 104, 13, 1, 3, 3, At(cam, 1, 0, 2, 2), At(radio, 3, 0, 2, 2), At(soc, 0, 2, 2, 2));
            Add("2003_colour_menu", 2003, colour, 5, 3, "Nine painted tiles, one lit; stub antenna still there", 0);
            Add("2003_first_camera_back", 2003, colour, 5, 3, "One small dark eye at the top of the back", 155);
            var mail = Phone(0, 4, 5, 2.4, 50, 116, 12, 2, 4, 4, At(cam, 2, 0, 2, 2), At(radio, 0, 0, 2, 2), At(soc, 0, 2, 2, 2));
            Add("2005_mail", 2005, mail, 9, 4, "No antenna, flat metal keys, mail page");
            var slider = Phone(2, 5, 5, 2.6, 48, 102, 13, 3, 4, 5, At(cam, 2, 0, 2, 2), At(radio, 0, 0, 2, 2), At(soc, 0, 2, 2, 2));
            slider.Flash = true;
            Add("2006_slider_open", 2006, slider, 2, 1, "Lid up, number keys on the tray below it");
            Add("2006_slider_closed", 2006, slider, 2, 1, "Closed: a groove round the side, no keys poke through", 0).Open = false;
            Add("2006_slider_back", 2006, slider, 2, 1, "Lens in a silver ring, flash beside it", 160).Open = false;

            var touch = Phone(3, 6, 6, 3.5, 64, 116, 11, 4, 5, 5, At(cam, 0, 0), At(radio, 2, 0, 2, 2), At(soc, 0, 1, 2, 2), At(DeviceSpec.KMemory, 2, 2), At(2, 2, 6, 2, 1));
            Add("2007_first_touch", 2007, touch, 0, 0, "Black glass face, wide top and bottom borders, one round key with a coloured dot, glossy pebbles");
            Add("2007_first_touch_front", 2007, touch, 0, 0, "Panel a little pale, 2:3", 0);
            Add("2007_first_touch_back", 2007, touch, 3, 0, "One moulded shell in the body colour, round edges, one eye", 155);
            var shop = Phone(3, 6, 7, 3.9, 64, 118, 9.6f, 5, 6, 6, At(cam, 3, 0), At(front, 2, 0), At(radio, 0, 0, 2, 2), At(soc, 0, 2, 2, 2));
            shop.Flash = true;
            Add("2010_app_shop", 2010, shop, 8, 5, "Sharper, hills at evening, many small apps with red counters, front camera left of the slot", 0);
            var metal = Phone(3, 7, 8, 4.8, 68, 138, 8.4f, 6, 7, 6, At(cam, 0, 0), At(front, 1, 0), At(radio, 2, 0, 2, 2), At(soc, 0, 1, 2, 2), At(finger, 0, 8), At(DeviceSpec.KLoudSpeaker, 3, 8));
            metal.Flash = true;
            Add("2013_metal", 2013, metal, 1, 2, "Brushed metal frame, true black, flat mosaic, wide flat key with a bright rim");
            Add("2013_metal_back", 2013, metal, 1, 2, "Metal back, dark window at each end, antenna breaks on the sides", 150);
            var edge = Phone(3, 8, 9, 5.8, 70, 146, 7.8f, 7, 8, 7, At(cam, 0, 0, 2, 1), At(front, 2, 0), At(radio, 2, 1, 2, 2), At(soc, 0, 1, 2, 2), At(finger, 0, 9));
            edge.Flash = true;
            Add("2016_edge", 2016, edge, 9, 7, "Thin borders, rounded panel corners, thin clock, listening line, camera in a hole");
            Add("2016_edge_back", 2016, edge, 9, 7, "Glossy glass back, two lenses in a dark pill, round finger key", 155);
            var night = Phone(3, 8, 10, 6.1, 72, 152, 7.6f, 8, 9, 8, At(cam, 1, 0, 2, 1), At(front, 3, 0), At(face, 0, 0), At(radio, 2, 1, 2, 2), At(soc, 0, 1, 2, 2));
            night.Flash = true; night.Seal = true;
            Add("2019_smooth", 2019, night, 6, 1, "Ribbons on black, two cards, keyhole; after 4 s it swipes to the apps", 0);
            var trio = Phone(3, 8, 11, 6.5, 74, 158, 7.6f, 9, 9, 8, At(cam, 0, 0, 3, 1), At(front, 3, 0), At(radio, 2, 1, 2, 2), At(soc, 0, 1, 2, 2), At(finger, 0, 5), At(DeviceSpec.KAirCharge, 1, 6, 2, 1));
            trio.Flash = true;
            Add("2022_trio", 2022, trio, 4, 6, "Full sun wallpaper, finger mark not drawn before Helper");
            Add("2022_trio_back", 2022, trio, 4, 6, "Three lenses on one island, flash in the free corner", 155);
            var helper = Phone(3, 9, 12, 6.8, 75, 162, 6.9f, 10, 10, 9, At(cam, 0, 0, 3, 1), At(front, 3, 0), At(face, 3, 1), At(radio, 2, 2, 2, 2), At(soc, 0, 1, 2, 2), At(DeviceSpec.KMemory, 2, 1), At(DeviceSpec.KStorage, 0, 3),
                At(DeviceSpec.KMagnetBack, 1, 7), At(finger, 0, 6), At(DeviceSpec.KBigSound, 3, 9), At(DeviceSpec.KTorch, 3, 5));
            helper.Flash = true;
            Add("2026_helper", 2026, helper, 5, 8, "Tinted metal, flat sides, northern light, bold clock, helper card, face bar; sleeps to a dim clock after 10 s");
            Add("2026_helper_front", 2026, helper, 5, 8, "Even thin border all round", 0);
            Add("2026_helper_back", 2026, helper, 5, 8, "Bright bar right across, three big lenses and a small eye, magnet ring round the mark", 155);
            var xr = Add("2026_xray", 2026, helper, 5, 8, "Board 4 by 10, battery is the largest free rectangle, nothing sticks out of the shell", -20);
            xr.XRay = true;
            var fold = Phone(4, 9, 11, 6.6, 75, 160, 7.5f, 9, 9, 8, At(cam, 0, 0, 3, 1), At(front, 3, 0), At(radio, 2, 1, 2, 2), At(soc, 0, 1, 2, 2), At(2, 2, 9, 2, 1));
            fold.Flash = true;
            Add("2022_fold_hero", 2022, fold, 10, 6, "Sits like an open book, one picture across both halves, metal hinge");
            Add("2022_fold_flat", 2022, fold, 10, 6, "Flat: a thin line across the middle", 0).Open = false;
            Add("2022_fold_card", 2022, fold, 10, 6, "How thumbnails show it: slightly bent, foot on the ground").Fold = 28;
            Add("2022_fold_back", 2022, fold, 10, 6, "Barrel between the halves", 150).Fold = 25;
            Add("2022_fold_nearly_shut", 2022, fold, 10, 6, "Halves do not cut through each other").Fold = 140;
            var fx = Add("2022_fold_xray", 2022, fold, 10, 6, "Two boards, two batteries, empty row at the hinge", -20);
            fx.XRay = true; fx.Open = false;

            Sample Rival(string name, int year, DeviceSpec spec, Color shell, uint mark, string look, float yaw = -30f)
            {
                var s = new Sample { Name = name, Year = year, Spec = spec, Shell = shell, Company = Theme.Hex(mark), Look = look, Yaw = yaw };
                l.Add(s);
                return s;
            }
            Rival("2007_corvane", 2007, touch, new Color(0.07f, 0.13f, 0.33f), 0x3D7BFF, "Dark blue glass slab with one round key");
            Rival("2017_zhurav", 2017, edge, new Color(0.24f, 0.80f, 0.32f), 0x3DDC6B, "Large, bright green", 150);
            Rival("2022_vantine_fold", 2022, fold, new Color(0.80f, 0.62f, 0.30f), 0xD9C8A9, "Fold in brass");
            return l.ToArray();
        }

        /// <summary>A board for the x-ray of a sample: its parts, and the battery in the largest free space (of each half).</summary>
        public static BenchResult Board(DeviceSpec s)
        {
            int cols = Mathf.Max(1, Mathf.FloorToInt((s.W - 6) / s.Cell)), rows = Mathf.Max(1, Mathf.FloorToInt((s.H - 10 - s.Zone) / s.Cell));
            var r = new BenchResult { Cols = cols, Rows = rows, Grid = new int[cols * rows] };
            for (int i = 0; i < r.Grid.Length; i++) r.Grid[i] = s.HingeRow >= 0 && i / cols == s.HingeRow ? -3 : -1;
            for (int k = 0; k < s.Parts.Count; k++)
            {
                var p = s.Parts[k];
                for (int y = p.Y; y < p.Y + p.H; y++) for (int x = p.X; x < p.X + p.W; x++) if (x < cols && y < rows) r.Grid[y * cols + x] = k;
            }
            for (int half = 0; half < (s.HingeRow >= 0 ? 2 : 1); half++)
            {
                int y0 = half == 0 ? 0 : s.HingeRow + 1, y1 = s.HingeRow >= 0 && half == 0 ? s.HingeRow : rows;
                int bx = 0, by = 0, bw = 0, bh = 0;
                for (int y = y0; y < y1; y++)
                    for (int x = 0; x < cols; x++)
                    {
                        if (r.Grid[y * cols + x] != -1) continue;
                        int ax, ay, aw, ah;
                        Bench.LargestRect(r.Grid, cols, rows, x, y, out ax, out ay, out aw, out ah);
                        if (aw * ah > bw * bh) { bx = ax; by = ay; bw = aw; bh = ah; }
                    }
                for (int y = by; y < by + bh; y++) for (int x = bx; x < bx + bw; x++) r.Grid[y * cols + x] = -2;
                r.BatteryCells += bw * bh;
            }
            return r;
        }
    }
}
