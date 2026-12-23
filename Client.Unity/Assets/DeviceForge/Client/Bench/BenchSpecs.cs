using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.Tutorial;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// The spec sheet of the phone on the bench (docs/DEPTH.md 3 and 7.3): ten rows, two abreast. A row is a picture, the
    /// line's name, the number of the phone it follows and its number now. On the right: a lime arrow when a newer generation is
    /// waiting, or a violet drop with a price when it can be made better at this moment. A tap opens the line (BenchLine.cs).
    /// </summary>
    public sealed partial class BenchScreen
    {
        private const int ExtrasRow = 9;   // after the nine lines
        // left column, right column: the battery is in the second row, so it shows on the lowest phone too
        private static readonly int[] RowOrder =
        {
            (int)LineId.Chip, (int)LineId.Camera, (int)LineId.Memory, (int)LineId.Battery, (int)LineId.Storage, (int)LineId.Network, (int)LineId.Screen, (int)LineId.Software,
            (int)LineId.Body, ExtrasRow,
        };

        /// <summary>One row of the sheet.</summary>
        private sealed class SpecTile
        {
            public readonly VisualElement Root = new VisualElement();
            private readonly Picture _pic, _drop;
            private readonly Label _was, _now, _price;
            private readonly VisualElement _caret, _up;
            private readonly int _room;

            public SpecTile(string id, string title, string key, Color accent, float width, Action onClick)
            {
                Root.name = "specs-" + id;
                Root.style.width = width;
                Root.style.height = Layout.Compact ? 44 : 56;
                Root.style.flexDirection = FlexDirection.Row;
                Root.style.alignItems = Align.Center;
                Root.style.backgroundColor = Theme.Well;
                Root.style.paddingLeft = 4; Root.style.paddingRight = 4;
                Kit.Radius(Root, 10);
                float pic = Layout.Compact ? 32 : 42;
                _room = Mathf.Max(3, Mathf.FloorToInt((width - pic - 18 - 30 - 13) / (Layout.Compact ? 7.2f : 7.8f)));   // letters that fit beside the picture, the arrow and the price
                var tile = Kit.PicTile(key, pic, accent);
                tile.pickingMode = PickingMode.Ignore;
                _pic = tile.Q<Picture>();
                Root.Add(tile);

                var mid = new VisualElement { pickingMode = PickingMode.Ignore };
                mid.style.flexGrow = 1; mid.style.flexShrink = 1; mid.style.flexBasis = 0; mid.style.minWidth = 0;
                mid.style.marginLeft = 6;
                var name = Kit.Display(title, Theme.FsTiny, Theme.TextDim);
                Ellipsis(name);
                mid.Add(name);
                var line = new VisualElement { pickingMode = PickingMode.Ignore };
                line.style.flexDirection = FlexDirection.Row;
                line.style.alignItems = Align.Center;
                _was = Kit.Display("", Theme.FsTiny, Theme.TextDim);
                _was.pickingMode = PickingMode.Ignore;
                _was.style.whiteSpace = WhiteSpace.NoWrap;
                line.Add(_was);
                _caret = new Kit.BenchGlyphIcon(Kit.BenchGlyph.Caret, 13, Theme.TextDim);
                _caret.style.rotate = new Rotate(-90);
                line.Add(_caret);
                _now = Kit.Display("", Theme.FsSmall, Theme.Text, true);
                Ellipsis(_now);
                line.Add(_now);
                mid.Add(line);
                Root.Add(mid);

                _up = new Kit.BenchGlyphIcon(Kit.BenchGlyph.Up, 18, Theme.Lime);
                Root.Add(_up);
                _drop = Kit.Pic("icons/rp", 16);
                _drop.pickingMode = PickingMode.Ignore;
                Root.Add(_drop);
                _price = Kit.Display("", Theme.FsTiny, Theme.Hex(0xCDB6FF), true);
                _price.pickingMode = PickingMode.Ignore;
                _price.style.whiteSpace = WhiteSpace.NoWrap;
                Root.Add(_price);
                Kit.Click(Root, onClick);
            }

            /// <summary>change: -1 worse, 0 same, 1 better than before. drop: points for a step that can be bought now, 0 = none.</summary>
            public void Set(string key, bool shadow, string before, string now, int change, bool newer, double drop, bool missing)
            {
                _pic.Key = key;
                _pic.style.opacity = shadow ? 0.4f : 1f;
                string was, value;
                BenchWords.Pair(before, now, _room, out was, out value);
                _was.text = was;
                _was.style.display = _caret.style.display = was.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                _now.text = value.Length > 0 ? value : "none";
                _now.style.color = change > 0 ? Theme.Lime : change < 0 ? Theme.Warn : Theme.Text;
                _up.style.display = newer ? DisplayStyle.Flex : DisplayStyle.None;
                bool buy = !newer && drop > 0;
                _drop.style.display = _price.style.display = buy ? DisplayStyle.Flex : DisplayStyle.None;
                if (buy) _price.text = drop.ToString("0");
                Kit.BenchCorner(Root, "missing", missing ? "icons/state_bad" : null, 16, true);
            }
        }

        private readonly Dictionary<int, SpecTile> _specs = new Dictionary<int, SpecTile>();
        private VisualElement _specsNewest;
        private Label _specsBefore;
        private bool _specsDirty = true;
        private Design _typical;
        private int _typicalWeek = -1;

        private VisualElement SpecRowOf(LineId line) { SpecTile t; return _specs.TryGetValue((int)line, out t) ? t.Root : null; }

        private VisualElement BuildSpecsPage(float width)
        {
            _specs.Clear();
            _specsDirty = true;
            var scroll = Kit.Scroll();
            scroll.name = "bench-specs";
            _specsNewest = Kit.ActionButton("Put all the newest in", "icons/state_new", Upgrade);
            _specsNewest.name = "specs-newest";
            _specsNewest.style.marginBottom = 4;
            _specsNewest.style.display = DisplayStyle.None;
            scroll.Add(_specsNewest);
            var grid = new VisualElement();
            VisualElement pair = null;
            const float gap = 4;
            float w = Mathf.Floor((width - gap - 12) / 2);   // 12: the scroll bar
            for (int i = 0; i < RowOrder.Length; i++)
            {
                int id = RowOrder[i];
                var line = (LineId)id;
                var t = id == ExtrasRow
                    ? new SpecTile("Extras", "Extras", BenchArt.ExtrasIcon, ArtKeys.Extras, w, OpenExtras)
                    : new SpecTile(line.ToString(), Lines.Line(line).Name, BenchArt.LineKey(line, 1), BenchArt.LineAccent(line), w, () => OpenLineSheet(line));
                // always two abreast, whatever the scroll bar leaves of the width
                if (i % 2 == 0)
                {
                    grid.Add(pair = new VisualElement());
                    pair.style.flexDirection = FlexDirection.Row;
                    pair.style.flexShrink = 0;
                    if (i < RowOrder.Length - 2) pair.style.marginBottom = Layout.Compact ? 2 : gap;
                    t.Root.style.marginRight = gap;
                }
                t.Root.style.flexGrow = 1; t.Root.style.flexShrink = 1; t.Root.style.minWidth = 0;
                _specs[id] = t;
                pair.Add(t.Root);
            }
            scroll.Add(grid);
            _specsBefore = Kit.Text("", Theme.FsTiny, Theme.TextDim);
            _specsBefore.style.marginTop = 4;
            scroll.Add(_specsBefore);
            return scroll;
        }

        /// <summary>What the numbers are compared with: the phone this one follows, or for a first phone the usual one in the shops.</summary>
        private Design ComparedWith(out string name)
        {
            var b = G.BeforeOf(_d);
            if (b != null) { name = b.Name; return b; }
            if (_typical == null || _typicalWeek != G.S.Week) { _typical = G.TypicalPhone(Band.Mainstream); _typicalWeek = G.S.Week; }
            name = null;
            return _typical;
        }

        /// <summary>Worked out only while the page is open: the sheet weighs every line's next step on this phone.</summary>
        private void RefreshSpecs()
        {
            if (!_specsDirty || _tab != TabSpecs || _specs.Count == 0 || _d == null || G == null || _s == null) return;
            _specsDirty = false;
            string who;
            var before = ComparedWith(out who);
            foreach (var r in G.SpecSheet(_d, before))
            {
                var best = r.Best;
                bool newer = !_locked && r.BestGen > r.Gen;
                _specs[(int)r.Line].Set(r.Gen > 0 || r.BestGen > 0 ? BenchArt.LineKey(r.Line, r.Gen > 0 ? r.Gen : r.BestGen) : BenchArt.LineIcon(r.Line), r.Gen == 0,
                    r.Before, r.Gen == 0 && r.BestGen == 0 && best != null && best.OpensWeek > G.S.Week ? Month(best.OpensWeek) : r.Now, r.Change, newer, !_locked && best != null && best.CanBuy ? best.Rp : 0, r.Missing);
            }
            double cheapest = 0;
            if (!_locked) foreach (var u in G.ExtraOffers(null)) if (u.CanBuy && (cheapest <= 0 || u.Rp < cheapest)) cheapest = u.Rp;
            int had = BenchWords.Extras(before), has = BenchWords.Extras(_d);
            bool wants = false;
            foreach (var m in Rating.MustHaves) if (m.Extra > 0 && m.Bands[(int)_s.Band] && G.Year >= m.Year && !m.Met(_d, _s.B)) wants = true;
            _specs[ExtrasRow].Set(BenchArt.ExtrasIcon, false, had.ToString(), has.ToString(), Math.Sign(has - had), false, cheapest, wants);
            _specsNewest.style.display = !_locked && !_peeking && !Lesson.Active && CanUpgrade() ? DisplayStyle.Flex : DisplayStyle.None;
            _specsBefore.text = "Small number: " + (who ?? "a usual phone in the shops") + ".";
        }

        /// <summary>"Sep 2002" from Core's date line.</summary>
        private static string Month(int week)
        {
            string s = Game.DateString(week);
            return s.Substring(s.LastIndexOf('·') + 1).Trim();
        }
    }
}
