using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace DeviceForge.Client.Lab
{
    /// <summary>One shipped device standing on the lab shelf.</summary>
    public struct ShelfDevice
    {
        public Color Shell;
        public float Aspect;     // height / width of the design
        public bool OnSale;
    }

    /// <summary>
    /// Everything the lab illustration shows, copied from the game by <see cref="LabView"/>. Plain data
    /// with no game references, so the art can be drawn (and previewed) from it alone.
    /// </summary>
    public sealed class LabModel
    {
        public int Facility = 1;              // 1 Garage, 2+ Workshop (the slice ends at 2)
        public int Era = 1;
        public int Month;                     // 0..11
        public int Year = 2000;
        public int WeekOfMonth;               // 0..4, for the calendar
        public readonly List<ShelfDevice> Shelf = new List<ShelfDevice>();
        public int ShelfMore;                 // shipped devices that do not fit on the shelf
        public int Trophies;
        public int OffersOpen;
        public int Cartons;                   // stock, in cartons (0..6)
        public bool Prototyping;
        public Color ProtoShell = Sk.Hex(0x2A3140);
        public bool ExpoInvite;
        public bool DilemmaOpen;
        public readonly int[] Tiers = { 1, 1, 1, 1, 1, 1 };
        public readonly int[] MaxTiers = { 12, 8, 9, 12, 10, 10 };
        public readonly float[] Progress = { -1, -1, -1, -1, -1, -1 };   // active research per track, -1 none
        public readonly string[] TrackShort = { "SIL", "PRC", "RAD", "DSP", "CEL", "ASM" };
        public Color Company = Sk.Hex(0xFF6B9A);

        public bool Workshop { get { return Facility >= 2; } }

        public static readonly string[] MonthNames = { "JAN", "FEB", "MAR", "APR", "MAY", "JUN", "JUL", "AUG", "SEP", "OCT", "NOV", "DEC" };

        private static int Rgb(Color c) { return ((int)(c.r * 255) << 16) | ((int)(c.g * 255) << 8) | (int)(c.b * 255); }

        /// <summary>The walls, window and wall props: only the facility and the era change them.</summary>
        public string RoomSignature() { return Facility + "|" + Era; }

        /// <summary>The benches and what is on them.</summary>
        public string PropsSignature()
        {
            return Facility + "|" + Era + "|" + Cartons + "|" + Mathf.Min(OffersOpen, 4) + "|" + (Prototyping ? Rgb(ProtoShell) : -1) + "|" + Rgb(Company);
        }

        /// <summary>Changes whenever any layer needs repainting (the thin live layer included).</summary>
        public string Signature()
        {
            var sb = new StringBuilder(128);
            sb.Append(Facility).Append('|').Append(Era).Append('|').Append(Month).Append('|').Append(WeekOfMonth).Append('|').Append(Year).Append('|');
            foreach (var d in Shelf) sb.Append(Rgb(d.Shell)).Append(d.OnSale ? '+' : '-').Append((int)(d.Aspect * 10)).Append(',');
            sb.Append('|').Append(ShelfMore).Append('|').Append(Trophies).Append('|').Append(OffersOpen).Append('|').Append(Cartons).Append('|');
            sb.Append(Prototyping ? 1 : 0).Append(Rgb(ProtoShell)).Append(ExpoInvite ? 1 : 0).Append(DilemmaOpen ? 1 : 0).Append('|');
            for (int i = 0; i < 6; i++) sb.Append(Tiers[i]).Append(':').Append(Progress[i] < 0 ? -1 : (int)(Progress[i] * 50)).Append(',');
            sb.Append(Rgb(Company));
            return sb.ToString();
        }
    }

    /// <summary>The room light of an era (§4.1): tungsten in Era 1, then fluorescent, daylight, neon, holographic.</summary>
    public sealed class LabGrade
    {
        public Color Key;       // the lamp
        public Color KeyHot;    // the bulb itself
        public Color Rim;       // the cool light from the window
        public Color Tint;      // pulled into the base colours of the room

        public static LabGrade For(int era)
        {
            switch (era)
            {
                case 2: return new LabGrade { Key = Sk.Hex(0xD8E6FF), KeyHot = Sk.Hex(0xF4F8FF), Rim = Sk.Hex(0x7FC4FF), Tint = Sk.Hex(0x1E252C) };
                case 3: return new LabGrade { Key = Sk.Hex(0xFFF3E2), KeyHot = Sk.Hex(0xFFFFFF), Rim = Sk.Hex(0x9ED4FF), Tint = Sk.Hex(0x25272A) };
                case 4: return new LabGrade { Key = Sk.Hex(0xF2D8FF), KeyHot = Sk.Hex(0xFFF0FF), Rim = Sk.Hex(0x3FE3FF), Tint = Sk.Hex(0x261E2C) };
                case 5: return new LabGrade { Key = Sk.Hex(0xE4F6FF), KeyHot = Sk.Hex(0xFFFFFF), Rim = Sk.Hex(0xA6FFE4), Tint = Sk.Hex(0x1E282A) };
                default: return new LabGrade { Key = Sk.Hex(0xFFB259), KeyHot = Sk.Hex(0xFFE6B8), Rim = Sk.Hex(0x7393D8), Tint = Sk.Hex(0x2B241D) };
            }
        }

        /// <summary>Pulls a base colour a little toward the era's room tint.</summary>
        public Color T(Color c, float k = 0.18f) { return Color.Lerp(c, new Color(Tint.r, Tint.g, Tint.b, c.a), k); }
    }

    public enum LabSpot { Bench, Research, Offers, Products }

    /// <summary>A clickable prop: its area in scene units and the parallax layer it is drawn on.</summary>
    public struct LabHot
    {
        public LabSpot Spot;
        public Rect Area;
        public int Layer;       // 0 room, 1 props
    }

    /// <summary>Text written in the scene (the calendar month, whiteboard labels): drawn as real labels.</summary>
    public struct LabText
    {
        public float X, Y;      // top-left, scene units
        public string Text;
        public float Size;      // scene units
        public Color Color;
        public int Layer;
        public bool Bold;
        public float Rotate;    // degrees
    }

    /// <summary>Where the desk lamp is and where it points; shared by the props, light and particle layers.</summary>
    public struct LampGeo
    {
        public Vector2 Pivot, Mouth, M1, M2, Aim;
        public float PoolRx, PoolRy;
    }
}
