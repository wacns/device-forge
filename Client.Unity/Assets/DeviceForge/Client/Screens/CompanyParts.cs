using System;
using DeviceForge.Client.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>Small builders shared by the Research, Company and Money screens.</summary>
    public static class DeskUi
    {
        /// <summary>
        /// A line of a detail sheet: the picture, one or two words and the figure on a dark well. The whole line opens its tip.
        /// </summary>
        public static VisualElement PicLine(string key, string words, out Label value, Func<string> tip = null, float pic = 32)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.minHeight = Theme.T.MinTarget + 2;
            row.style.flexShrink = 0;
            row.Add(Kit.Pic(key, pic));
            var w = Kit.Text(words, Theme.Fs);
            w.style.marginLeft = 10;
            w.style.flexShrink = 1;
            row.Add(w);
            row.Add(Kit.Spacer());
            var well = Kit.Well(4);
            well.style.paddingLeft = well.style.paddingRight = 10;
            well.style.minWidth = 72;
            well.style.marginLeft = 8;
            well.style.flexShrink = 0;
            value = Kit.Display("", Theme.Fs, Theme.Text, true);
            value.style.unityTextAlign = TextAnchor.MiddleRight;
            value.style.whiteSpace = WhiteSpace.NoWrap;
            well.Add(value);
            row.Add(well);
            if (tip != null) Kit.Tip(row, tip);
            return row;
        }

        /// <summary>
        /// Wraps an element (usually a button that may be disabled) so a hover tip still shows: disabled
        /// elements get no pointer events, their enabled parent does.
        /// </summary>
        public static VisualElement Wrap(VisualElement b, Func<string> tip)
        {
            var w = new VisualElement();
            w.style.flexShrink = 0;
            w.Add(b);
            if (tip != null) Kit.Tip(w, tip);
            return w;
        }

        /// <summary>Sets gap margins on a container's children now (Kit.Row/Col only do it on a geometry change).</summary>
        public static void ApplyGap(VisualElement e, float gap, bool row)
        {
            int i = 0;
            foreach (var c in e.Children())
            {
                if (c.style.position == Position.Absolute) continue;
                if (row) c.style.marginLeft = i == 0 ? 0 : gap; else c.style.marginTop = i == 0 ? 0 : gap;
                i++;
            }
        }

        /// <summary>A round plus or minus (the icon family has Plus only).</summary>
        public static Button Round(bool plus, Action onClick, float size = 44)
        {
            var b = Kit.Button("", onClick);
            b.style.width = size; b.style.height = size;
            b.style.paddingLeft = b.style.paddingRight = 0;
            Kit.Radius(b, size / 2);
            if (plus) { b.Add(new Icon(IconKind.Plus, size * 0.45f, Theme.Text)); return b; }
            var bar = new VisualElement();
            bar.style.width = size * 0.34f; bar.style.height = 4;
            Kit.Radius(bar, 2);
            bar.style.backgroundColor = Theme.Text;
            bar.pickingMode = PickingMode.Ignore;
            b.Add(bar);
            return b;
        }
    }
}
