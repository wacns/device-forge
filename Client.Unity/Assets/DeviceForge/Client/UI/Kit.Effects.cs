using System.Collections.Generic;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.UI
{
    public static partial class ArtKeys
    {
        public static string Effect(EffectKind kind)
        {
            switch (kind)
            {
                case EffectKind.Cash: return "icons/cash";
                case EffectKind.Awareness: return "icons/stat_reach";
                case EffectKind.Loyalty: return "icons/fx_loyalty";
                case EffectKind.Morale: return "icons/fx_morale";
                case EffectKind.Skill: return "icons/fx_skill";
                case EffectKind.Research: return "icons/rp";
                case EffectKind.UnitCost: return "icons/stat_cost";
                case EffectKind.Price: return "icons/stat_price";
                case EffectKind.Time: return "icons/stat_time";
                case EffectKind.Reputation: return "icons/fx_reputation";
                case EffectKind.Pay: return "icons/stat_cost";
                case EffectKind.Leaves: return "people/seat_empty";
                default: return "icons/fx_nothing";
            }
        }

        /// <summary>A card option has no picture of its own: it shows its first effect.</summary>
        public static string Option(Game.DilemmaOption o)
        {
            return o != null && o.Effects != null && o.Effects.Count > 0 ? Effect(o.Effects[0].Kind) : "icons/fx_nothing";
        }
    }

    public static partial class Kit
    {
        /// <summary>One effect of a choice: its picture, the amount as Core words it, green or red with a plus or minus, and the odds if it is not sure.</summary>
        public static VisualElement EffectChip(CardEffect e)
        {
            var c = Chip(ArtKeys.Effect(e.Kind), e.Text ?? "", e.Kind == EffectKind.Nothing ? Theme.TextDim : e.Good ? Theme.Lime : Theme.Red);
            if (e.Odds > 0 && e.Odds < 0.995)
            {
                var pie = new Pie((float)e.Odds, Theme.Warn, 16);
                pie.style.marginLeft = 6;
                c.Add(pie);
                var l = Display((e.Odds * 100).ToString("0") + "%", Theme.FsTiny, Theme.Text);
                l.style.marginLeft = 3;
                l.pickingMode = PickingMode.Ignore;
                c.Add(l);
            }
            return c;
        }

        /// <summary>The effects of a choice as a wrapping row of chips.</summary>
        public static VisualElement EffectChips(IEnumerable<CardEffect> effects)
        {
            var row = new VisualElement();
            row.pickingMode = PickingMode.Ignore;
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            if (effects == null) return row;
            foreach (var e in effects)
            {
                var c = EffectChip(e);
                c.style.marginRight = 4;
                c.style.marginTop = 4;
                row.Add(c);
            }
            return row;
        }

        /// <summary>A small pie for a chance (0..1).</summary>
        public sealed class Pie : Drawn
        {
            private float _v;
            private readonly Color _color;
            public Pie(float value, Color color, float size)
            {
                _v = value; _color = color;
                pickingMode = PickingMode.Ignore;
                style.width = size; style.height = size;
                style.flexShrink = 0;
            }

            public void Set(float v) { _v = Mathf.Clamp01(v); Redraw(); }

            protected override void Draw(Painter2D p, Rect r)
            {
                float rad = Mathf.Min(r.width, r.height) / 2;
                p.fillColor = new Color(_color.r, _color.g, _color.b, 0.25f);
                p.BeginPath(); p.Arc(r.center, rad, 0, 360); p.Fill();
                if (_v <= 0) return;
                p.fillColor = _color;
                p.BeginPath(); p.MoveTo(r.center); p.Arc(r.center, rad, -90, -90 + 360 * Mathf.Min(_v, 0.999f)); p.ClosePath(); p.Fill();
            }
        }
    }
}
