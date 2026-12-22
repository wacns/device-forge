using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.UI
{
    /// <summary>
    /// The colours of one screen (docs/VISUAL.md §1.2): every room of the game has its own hue. Cards, buttons and wells take
    /// their colours from the world's USS class (Main.uss, --df-*) and from the Theme colours that follow <see cref="Theme.W"/>.
    /// The hex values here and in Main.uss must match.
    /// </summary>
    public sealed class World
    {
        public string Name;
        /// <summary>The USS class that carries this world's variables ("w-bench").</summary>
        public string Css;
        public Color Top, Bottom, Card, Accent;
        /// <summary>One step lighter than the card: plain buttons and raised tiles.</summary>
        public Color CardLight;
        /// <summary>Darker bottom edge of cards and buttons.</summary>
        public Color Edge;
        /// <summary>Thin separators on a card.</summary>
        public Color Line;
        /// <summary>The backdrop picture, or null (the Lab draws its own room).</summary>
        public string Backdrop;

        private static World Make(string name, uint top, uint bottom, uint card, uint accent, string backdrop)
        {
            var c = Theme.Hex(card);
            return new World
            {
                Name = name, Css = "w-" + name, Top = Theme.Hex(top), Bottom = Theme.Hex(bottom), Card = c, Accent = Theme.Hex(accent),
                CardLight = Color.Lerp(c, Color.white, 0.12f), Edge = Color.Lerp(c, Color.black, 0.38f), Line = Color.Lerp(c, Color.white, 0.2f),
                Backdrop = backdrop,
            };
        }

        public static readonly World Lab = Make("lab", 0x5A2E4A, 0x2A1B3D, 0x4A2B52, 0xFF9F5A, null);
        public static readonly World Bench = Make("bench", 0x0F4A4A, 0x10283A, 0x17505A, 0x2FD3C0, "scenes/bg_bench");
        public static readonly World Research = Make("research", 0x43278A, 0x20164A, 0x46308C, 0xB08CFF, "scenes/bg_research");
        public static readonly World Market = Make("market", 0x1B3F86, 0x12214E, 0x24478C, 0x5AA9FF, "scenes/bg_market");
        public static readonly World Products = Make("products", 0x7A3A1E, 0x3A1B26, 0x7A3F2A, 0xFF8A4C, "scenes/bg_products");
        public static readonly World Deals = Make("deals", 0x7A2450, 0x351536, 0x74305C, 0xFF6FA8, "scenes/bg_deals");
        public static readonly World Company = Make("company", 0x2B5E2F, 0x142F2C, 0x2F5F3C, 0x8EDB5A, "scenes/bg_company");
        public static readonly World Money = Make("money", 0x66500F, 0x2E2418, 0x5E4A1C, 0xFFCB3D, "scenes/bg_money");
        public static readonly World Sheet = Make("sheet", 0x2C2A5E, 0x17173A, 0x343368, 0x8FA2FF, "scenes/bg_sheet");
        public static readonly World Stage = Make("stage", 0x2A1F5C, 0x0E0C26, 0x332A66, 0xFFB02E, null);

        public static readonly World[] All = { Lab, Bench, Research, Market, Products, Deals, Company, Money, Sheet, Stage };

        /// <summary>Gives an element this world: its cards, buttons, tabs and rows take the world's colours.</summary>
        public void ApplyTo(VisualElement e)
        {
            foreach (var w in All) e.EnableInClassList(w.Css, w == this);
        }
    }

    public static partial class Theme
    {
        private static World _ambient;
        private static readonly List<World> Scopes = new List<World>();

        /// <summary>The world in force: the open sheet's, else the screen's. The shell sets it; Theme.Use overrides it for a while.</summary>
        public static World W { get { return Scopes.Count > 0 ? Scopes[Scopes.Count - 1] : _ambient ?? (_ambient = World.Lab); } }

        internal static void SetAmbient(World w) { _ambient = w; }

        /// <summary>using (Theme.Use(World.Deals)) { build a sheet and open it }: the sheet keeps that world while it is open.</summary>
        public static IDisposable Use(World w) { return new Scope(w ?? W); }

        private sealed class Scope : IDisposable
        {
            private readonly int _depth;
            public Scope(World w) { _depth = Scopes.Count; Scopes.Add(w); }
            public void Dispose() { if (Scopes.Count > _depth) Scopes.RemoveRange(_depth, Scopes.Count - _depth); }
        }
    }
}
