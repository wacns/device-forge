using UnityEngine;

namespace DeviceForge.Client.UI
{
    /// <summary>
    /// Design tokens (docs/VISUAL.md §1.2). Every colour in the UI comes from here. Surfaces (Panel, Raised, ...) follow the
    /// world in force (Worlds.cs), so read them when you build, never into a static field.
    /// </summary>
    public static partial class Theme
    {
        public static Color Hex(uint rgb, float a = 1f)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, a);
        }

        /// <summary>The dark inset that coloured figures, bars and charts sit in; also dark text on a light fill.</summary>
        public static readonly Color Well = Hex(0x14122B);
        public static readonly Color Ink = Well;
        /// <summary>Rail and top bar.</summary>
        public static readonly Color Frame = Hex(0x17122E);
        public static readonly Color Text = Hex(0xFFF8EC);
        /// <summary>Quiet text: readable on every card.</summary>
        public static readonly Color TextDim = Hex(0xD9D2E6);
        /// <summary>Older code only; the same quiet text, a little darker. New text uses Text or TextDim.</summary>
        public static readonly Color TextFaint = Hex(0xC6BED8);
        /// <summary>Text on amber.</summary>
        public static readonly Color OnAmber = Hex(0x2A1600);
        // surfaces of the world in force
        public static Color Panel { get { return W.Card; } }
        public static Color Raised { get { return W.Card; } }
        public static Color Raised2 { get { return W.CardLight; } }
        public static Color Hairline { get { return W.Line; } }
        public static Color Accent { get { return W.Accent; } }
        public static readonly Color Amber = Hex(0xFFB02E);
        public static readonly Color AmberDeep = Hex(0xC9861A);
        public static readonly Color Teal = Hex(0x2EC4B6);
        public static readonly Color Blue = Hex(0x4C9BFF);
        public static readonly Color Violet = Hex(0xA47CFF);
        public static readonly Color Lime = Hex(0x9BD94C);
        public static readonly Color Red = Hex(0xFF5A4E);
        public static readonly Color Warn = Hex(0xFFD166);
        public static readonly Color BoardGreen = Hex(0x1F3B2E);
        public static readonly Color BoardGreenLight = Hex(0x2A4D3C);
        public static readonly Color Copper = Hex(0xC8894A);
        public static readonly Color Paper = Hex(0xF3EEE4);
        public static readonly Color PaperInk = Hex(0x1C1B19);
        public static readonly Color Overlay = new Color(0.055f, 0.047f, 0.149f, 0.74f);

        /// <summary>Axis colours (PERF, SCREEN, STAMINA, BUILD, FEATURES): data only.</summary>
        public static readonly Color[] Axis = { Amber, Teal, Blue, Violet, Lime };
        /// <summary>One colour a rival, from Core's table.</summary>
        public static readonly Color[] Rival = System.Array.ConvertAll(Core.Defs.Rivals, r => Hex(r.Color));
        public static readonly uint[] CompanyHex = { 0xFF6B9A, 0xE8E8E8, 0x00C2A8, 0x6C7BFF, 0xF28C28, 0xC77DFF, 0x3DDC97, 0xFF4FD8, 0x8FD3FF, 0xB8F35C, 0xFF8F70, 0x7FE0D8 };
        public static Color Company(int i) { return Hex(CompanyHex[Mathf.Clamp(i, 0, CompanyHex.Length - 1)]); }

        public static Color OwnerColor(int owner, int companyColor)
        {
            return owner < 0 ? Company(companyColor) : Rival[Mathf.Clamp(owner, 0, Rival.Length - 1)];
        }

        /// <summary>Rating colour ramp: red under 4, amber to 7, green above.</summary>
        public static Color RatingColor(double r)
        {
            if (r < 4) return Red;
            if (r < 5.5) return Color.Lerp(Red, Warn, (float)((r - 4) / 1.5));
            if (r < 7) return Color.Lerp(Warn, Lime, (float)((r - 5.5) / 1.5));
            return Lime;
        }

        // Shell colours for devices (procedural material tints).
        public static readonly Color[] Shells =
        {
            Hex(0x2A3140), Hex(0xC9CED6), Hex(0x1B1D22), Hex(0xB5463A), Hex(0x2E6F7A), Hex(0xD9B26A),
            Hex(0x5A4A8A), Hex(0x6E8B3D), Hex(0xE6E1D6), Hex(0x2F5AA8), Hex(0xE07A3A), Hex(0x8A8F99),
        };
        public static readonly string[] ShellNames = { "Graphite", "Silver", "Onyx", "Brick", "Petrol", "Brass", "Iris", "Moss", "Chalk", "Cobalt", "Ember", "Steel" };

        // ---------------------------------------------------------------- sizes (docs/LAYOUT.md §2)

        // Type tokens. These consts are the Wide (desktop) sizes and double as token ids: pass them to Kit.Text/Display/...
        // and Kit maps them to the current size class (Theme.Size). For a raw style.fontSize use Theme.T.Fs etc.
        public const int Fs = 18, FsSmall = 15, FsTiny = 13, FsBig = 24, FsTitle = 32, FsHuge = 56, FsGiant = 96;

        /// <summary>The token set of the current size class (swapped by Layout on a class change).</summary>
        public static Tokens T { get; private set; } = Tokens.For(SizeClass.Wide, false);

        // Spacing and shell metrics follow the current class (they were consts at the 1920 x 1080 reference).
        public static float Rail { get { return T.RailW; } }
        public static float TopBar { get { return T.TopBar; } }
        public static float TickerH { get { return T.Ticker; } }
        public static float Pad { get { return T.Pad; } }
        public static float Gap { get { return T.Gap; } }
        public static float Radius { get { return T.Radius; } }

        internal static void Apply(SizeClass c, bool touch) { T = Tokens.For(c, touch); }

        private static readonly int[] WideType = { 13, 15, 18, 24, 32, 56, 96 };

        /// <summary>
        /// Maps a font size written for the Wide layout (13/15/18/24/32/56/96 or anything between) to the current class:
        /// identity on Wide; on Compact 13→12, 15→13, 18→14, 24→18, 32→20, 56→32, 96→48 (interpolated between),
        /// never below 12. Kit's text builders apply this to their size argument.
        /// </summary>
        public static int Size(float wide)
        {
            var t = T;
            if (t.Class == SizeClass.Wide) return Mathf.RoundToInt(wide);
            int[] dst = { t.FsTiny, t.FsSmall, t.Fs, t.FsBig, t.FsTitle, t.FsHuge, t.FsGiant };
            float v;
            if (wide <= WideType[0]) v = dst[0] - (WideType[0] - wide) * 0.5f;
            else if (wide >= WideType[6]) v = dst[6] * wide / WideType[6];
            else
            {
                int i = 0;
                while (i < 5 && wide > WideType[i + 1]) i++;
                float k = (wide - WideType[i]) / (WideType[i + 1] - WideType[i]);
                v = Mathf.Lerp(dst[i], dst[i + 1], k);
            }
            return Mathf.Max(12, Mathf.RoundToInt(v));
        }

        /// <summary>Maps a spacing written for Wide (padding, margin, gap) to the current class (x1 / x0.75 / x0.5).</summary>
        public static float Sp(float wide) { return Mathf.Round(wide * T.Space); }
    }

    /// <summary>
    /// Size tokens of one size class (docs/LAYOUT.md §2.1 to §2.4). Read the current set through <see cref="Theme.T"/>.
    /// All values are in UI units (u).
    /// </summary>
    public sealed class Tokens
    {
        public SizeClass Class;
        public bool Touch;
        // type (§2.1)
        public int FsTiny, FsSmall, Fs, FsFigure, FsBig, FsTitle, FsHuge, FsGiant;
        // spacing (§2.2)
        public float Pad, Gap, GapS, CardPad, Radius, RadiusCtl;
        /// <summary>Multiplier from Wide spacing to this class (1, 0.75, 0.5).</summary>
        public float Space;
        // controls (§2.3): heights of the hit box
        public float CtlH, CtlHPrimary, CtlHSmall, RowH, RowH2, Stepper, Chip, ChipTap, Swatch, Field;
        /// <summary>Minimum hit size (44 on Compact, Regular and any touch run; 24 on Wide with a mouse).</summary>
        public float MinTarget;
        // icons and shell (§2.4)
        public float Icon, RailIcon, RailItemW, RailItemH, RailW, TopBar, Ticker, Badge, SheetHeader, ToastW;
        public int ToastMax;
        // pictures (docs/VISUAL.md §1.3), raw u
        public float Hero, CardPic, TilePic, StatPic, ChipPic;

        public static Tokens For(SizeClass c, bool touch)
        {
            Tokens t;
            if (c == SizeClass.Compact)
                t = new Tokens
                {
                    FsTiny = 12, FsSmall = 13, Fs = 14, FsFigure = 16, FsBig = 18, FsTitle = 20, FsHuge = 32, FsGiant = 48,
                    Pad = 12, Gap = 8, GapS = 4, CardPad = 12, Radius = 16, RadiusCtl = 14, Space = 0.5f,
                    CtlH = 44, CtlHPrimary = 44, CtlHSmall = 44, RowH = 48, RowH2 = 56, Stepper = 44, Chip = 24, ChipTap = 44, Swatch = 44, Field = 44,
                    Icon = 20, RailIcon = 28, RailItemW = 64, RailItemH = 48, RailW = 64, TopBar = 48, Ticker = 0, Badge = 18, SheetHeader = 52, ToastW = 400, ToastMax = 2,
                    Hero = 150, CardPic = 72, TilePic = 56, StatPic = 24, ChipPic = 20,
                };
            else if (c == SizeClass.Regular)
                t = new Tokens
                {
                    FsTiny = 12, FsSmall = 14, Fs = 16, FsFigure = 18, FsBig = 22, FsTitle = 26, FsHuge = 44, FsGiant = 72,
                    Pad = 16, Gap = 12, GapS = 6, CardPad = 16, Radius = 18, RadiusCtl = 14, Space = 0.75f,
                    CtlH = 44, CtlHPrimary = 48, CtlHSmall = 44, RowH = 48, RowH2 = 60, Stepper = 48, Chip = 26, ChipTap = 44, Swatch = 48, Field = 48,
                    // the ticker is 44 (not LAYOUT's 32) on Regular: the whole bar is a tap target
                    Icon = 22, RailIcon = 36, RailItemW = 84, RailItemH = 60, RailW = 84, TopBar = 56, Ticker = 44, Badge = 18, SheetHeader = 56, ToastW = 380, ToastMax = 3,
                    Hero = 220, CardPic = 96, TilePic = 72, StatPic = 28, ChipPic = 22,
                };
            else
                t = new Tokens
                {
                    FsTiny = 13, FsSmall = 15, Fs = 18, FsFigure = 18, FsBig = 24, FsTitle = 32, FsHuge = 56, FsGiant = 96,
                    Pad = 24, Gap = 16, GapS = 8, CardPad = 18, Radius = 20, RadiusCtl = 14, Space = 1f,
                    CtlH = 44, CtlHPrimary = 44, CtlHSmall = touch ? 44 : 32, RowH = 40, RowH2 = 52, Stepper = touch ? 44 : 32, Chip = 26, ChipTap = touch ? 44 : 26, Swatch = touch ? 44 : 28, Field = 36,
                    Icon = 22, RailIcon = 40, RailItemW = 88, RailItemH = 68, RailW = 88, TopBar = 60, Ticker = touch ? 44 : 32, Badge = 18, SheetHeader = 56, ToastW = 420, ToastMax = 3,
                    Hero = 260, CardPic = 112, TilePic = 80, StatPic = 28, ChipPic = 22,
                };
            t.Class = c;
            t.Touch = touch;
            t.MinTarget = c == SizeClass.Wide && !touch ? 24 : 44;
            return t;
        }
    }
}
