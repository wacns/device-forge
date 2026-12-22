using System.Collections.Generic;
using DeviceForge.Core;
using UnityEngine;

namespace DeviceForge.Client
{
    /// <summary>
    /// Everything the 3D phone needs to know about a design (docs/DEPTH.md §10), in one flat object.
    /// <see cref="From"/> is the only place of the renderer that reads the technology fields of Core.
    /// The gallery and the "keypad leaves" moment fill one in directly.
    /// </summary>
    public sealed class DeviceSpec
    {
        public const int Slider = 2, Touch = 3, Fold = 4;          // InputKind
        // PartKind numbers of DEPTH §8.4
        public const int KMemory = 5, KStorage = 6, KCamera = 7, KTorch = 8, KMusic = 9, KLoudSpeaker = 10, KCardSlot = 11, KWayFinder = 12,
            KFrontCamera = 13, KFingerKey = 14, KTapPay = 15, KAirCharge = 16, KFaceKey = 17, KBigSound = 18, KSkyText = 19, KMagnetBack = 20;

        public int Shape;                                  // InputKind
        public int Body = 1, Screen = 1, Camera, Software = 1, Network = 1;   // generations
        public float W = 50, H = 115, T = 18;              // mm
        public float ScreenW = 29, ScreenH = 39;           // lit area, mm
        public float Cell = 8, Zone = 40;                  // board cell and keypad zone, mm
        public int HingeRow = -1;
        public int Owner = -1;
        public bool Flash, Seal;
        public List<Placement> Parts = new List<Placement>();
        public List<int> Signed = new List<int>();         // person ids of the makers

        public bool IsSlab { get { return Shape >= Touch; } }
        public bool IsFold { get { return Shape == Fold; } }
        /// <summary>One lens to Camera 6, two from 7, three from 9 (DEPTH §4.3).</summary>
        public int Lenses { get { return Camera >= 9 ? 3 : Camera >= 7 ? 2 : 1; } }
        /// <summary>Keypad phones from 2004 on: no stub antenna, flat metal keys. Earlier phones keep their look.</summary>
        public bool LateKeypad { get { return !IsSlab && (Network >= 4 || Body >= 5); } }

        public Placement Part(int kind)
        {
            foreach (var p in Parts) if (p.Kind == kind) return p;
            return null;
        }

        public bool Has(int kind) { return Part(kind) != null; }

        /// <summary>Width over height of the lit panel: 3:4 keypads, 2:3 first touch, 9:16 from Body 7, 9:19.5 from Body 8.</summary>
        public static float Aspect(int shape, int body)
        {
            return shape < Touch ? 0.75f : body >= 8 ? 9f / 19.5f : body == 7 ? 9f / 16f : 2f / 3f;
        }

        /// <summary>Reads a design. Numbers the design does not carry come from Bench, so board, bench screen and 3D phone agree.</summary>
        public static DeviceSpec From(Design d)
        {
            var s = new DeviceSpec
            {
                Shape = Mathf.Clamp(d.Input, 0, Fold), W = (float)d.W, H = (float)d.H, T = (float)d.T, Owner = d.Owner,
                Body = Mathf.Max(d.BodyTier, Design.BodyFor(d.Input)), Screen = Mathf.Max(1, d.DisplayTier), Camera = Mathf.Max(0, d.CameraTier),
                Software = Mathf.Max(1, d.SoftwareTier), Network = Mathf.Max(1, d.RadioTier),
                Cell = (float)Bench.CellMm(d.Input), Zone = (float)Bench.ZoneMm(d.Input), HingeRow = Bench.HingeRow(d),
                Flash = d.Flash, Seal = d.Seal,
            };
            foreach (var p in d.Parts) s.Parts.Add(p.Clone());
            if (d.Signed != null) s.Signed.AddRange(d.Signed);
            return s.WithDiagonal(d.Diagonal);
        }

        /// <summary>Sets the lit area from a diagonal in inches, for the shape and body already filled in.</summary>
        public DeviceSpec WithDiagonal(double inches)
        {
            float a = Aspect(Shape, Body), d = (float)inches * 25.4f;
            ScreenH = d / Mathf.Sqrt(1f + a * a);
            ScreenW = ScreenH * a;
            return this;
        }

        public DeviceSpec Copy()
        {
            var s = (DeviceSpec)MemberwiseClone();
            s.Parts = new List<Placement>();
            foreach (var p in Parts) s.Parts.Add(p.Clone());
            s.Signed = new List<int>(Signed);
            return s;
        }

        /// <summary>A number that changes whenever the phone would look different.</summary>
        public ulong Signature()
        {
            ulong h = 14695981039346656037UL;
            void Mix(long v) { unchecked { h ^= (ulong)v; h *= 1099511628211UL; } }
            void Mm(float v) { Mix(Mathf.RoundToInt(v * 20f)); }
            Mix(Shape); Mix(Body); Mix(Screen); Mix(Camera); Mix(Software); Mix(Network); Mix(HingeRow); Mix(Owner);
            Mm(W); Mm(H); Mm(T); Mm(ScreenW); Mm(ScreenH); Mm(Cell); Mm(Zone);
            Mix((Flash ? 1 : 0) | (Seal ? 2 : 0));
            foreach (var p in Parts) { Mix(p.Kind); Mix(p.X); Mix(p.Y); Mix(p.W); Mix(p.H); }
            Mix(-7);
            foreach (int id in Signed) Mix(id);
            return h;
        }
    }
}
