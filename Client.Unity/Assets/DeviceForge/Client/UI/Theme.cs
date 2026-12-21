using UnityEngine;

namespace DeviceForge.Client.UI
{
    /// <summary>Design tokens (GAME_DESIGN §14.2). Every colour in the UI comes from here.</summary>
    public static class Theme
    {
        public static Color Hex(uint rgb, float a = 1f)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, a);
        }

        public static readonly Color Ink = Hex(0x101317);
        public static readonly Color Panel = Hex(0x1A1E24);
        public static readonly Color Raised = Hex(0x232933);
        public static readonly Color Raised2 = Hex(0x2B323E);
        public static readonly Color Hairline = Hex(0x313945);
        public static readonly Color Text = Hex(0xE8ECF1);
        public static readonly Color TextDim = Hex(0x8C96A3);
        public static readonly Color TextFaint = Hex(0x5D6672);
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
        public static readonly Color Overlay = new Color(0.063f, 0.075f, 0.09f, 0.72f);

        /// <summary>Axis colours (PERF, SCREEN, STAMINA, BUILD, FEATURES): data only.</summary>
        public static readonly Color[] Axis = { Amber, Teal, Blue, Violet, Lime };
        public static readonly Color[] Rival = { Hex(0xE0603A), Hex(0xD9C8A9), Hex(0x7A8CA3), Hex(0x3FB8E8) };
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

        // Sizes at the 1920 x 1080 reference.
        public const float Rail = 72, TopBar = 60, TickerH = 32, Pad = 24, Gap = 16, Radius = 12;
        public const int Fs = 18, FsSmall = 15, FsTiny = 13, FsBig = 24, FsTitle = 32, FsHuge = 56, FsGiant = 96;
    }
}
