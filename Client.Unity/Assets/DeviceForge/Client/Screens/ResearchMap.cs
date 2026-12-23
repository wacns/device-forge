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
    /// Every generation of every line and the extras, with its month (docs/DEPTH.md 7.2, behind [Map]). The line's picture stays
    /// at the left while the years scroll. A tap on a tile shows its name, its number and what is new; Open goes to its drawer.
    /// </summary>
    public sealed class ResearchMap : VisualElement
    {
        private readonly Shell _shell;
        private readonly Action _openLine;
        private readonly VisualElement _info;
        private readonly ScrollView _scroll;
        private readonly float _tileW, _tileH;
        private VisualElement _selected;
        private bool _scrolled;

        private static Game G { get { return Session.G; } }

        /// <param name="openLine">Runs before a drawer is opened from here (the sheet of the map closes itself).</param>
        public ResearchMap(Shell shell, float height, Action openLine)
        {
            _shell = shell; _openLine = openLine;
            var t = Theme.T;
            name = "map-grid";
            style.height = height;
            float pic = Layout.Compact ? 42 : 52;
            _tileH = pic + 24; _tileW = pic + 36;

            _info = Kit.Card();
            _info.name = "map-info";
            Kit.Pad(_info, 4);
            _info.style.flexDirection = FlexDirection.Row;
            _info.style.alignItems = Align.Center;
            _info.style.height = 58;
            _info.style.flexShrink = 0;
            Add(_info);

            var box = new VisualElement();
            box.style.flexDirection = FlexDirection.Row;
            box.style.flexGrow = 1; box.style.flexShrink = 1; box.style.flexBasis = 0;
            box.style.minHeight = 0;
            box.style.marginTop = t.Gap;
            Add(box);
            var clip = new VisualElement();
            clip.style.width = Layout.Compact ? 74 : 96;
            clip.style.flexShrink = 0;
            clip.style.overflow = Overflow.Hidden;
            var heads = new VisualElement();
            heads.style.position = Position.Absolute;
            heads.style.left = heads.style.right = heads.style.top = 0;
            clip.Add(heads);
            box.Add(clip);
            _scroll = new ScrollView(ScrollViewMode.VerticalAndHorizontal);
            _scroll.AddToClassList("df-scroll");
            _scroll.style.flexGrow = 1; _scroll.style.flexShrink = 1; _scroll.style.minWidth = 0;
            _scroll.horizontalScrollerVisibility = _scroll.verticalScrollerVisibility = Layout.Touch ? ScrollerVisibility.Hidden : ScrollerVisibility.Auto;
            _scroll.verticalScroller.valueChanged += v => heads.style.translate = new Translate(0, -v);
            _scroll.RegisterCallback<GeometryChangedEvent>(_ => ToFront());
            box.Add(_scroll);

            for (int i = 0; i < Lines.Count; i++)
            {
                var line = (LineId)i;
                heads.Add(Head(Lines.Line(line).Name, ResearchModel.LinePicture(G, line), ResearchModel.LineColor(line)));
                var row = NewRow();
                for (int n = 1; n <= Lines.Line(line).Gens; n++) row.Add(GenTile(Lines.Gen(line, n), pic));
                _scroll.contentContainer.Add(row);
            }
            heads.Add(Head("Extras", "icons/line_extras", ArtKeys.Extras));
            var extras = NewRow();
            foreach (var x in Lines.Extras) extras.Add(ExtraTile(x, pic));
            _scroll.contentContainer.Add(extras);
            ShowFirst();
        }

        private VisualElement NewRow()
        {
            var r = TeamKit.Row();
            r.style.marginBottom = 6;
            r.style.flexShrink = 0;
            return r;
        }

        private VisualElement Head(string words, string key, Color c)
        {
            var h = new VisualElement();
            h.style.height = _tileH;
            h.style.marginBottom = 6;
            h.style.alignItems = Align.Center;
            h.style.justifyContent = Justify.Center;
            h.Add(Kit.PicTile(key, 40, c));
            var l = Kit.Display(words, Theme.FsTiny, Theme.Text, true);
            l.style.whiteSpace = WhiteSpace.NoWrap;
            h.Add(l);
            return h;
        }

        private VisualElement Tile(string name, string key, float pic, string words, bool own, bool next, bool ahead, Action tap)
        {
            var b = new VisualElement();
            b.name = name;
            b.AddToClassList("df-card");
            b.AddToClassList("df-card--hover");
            Kit.Pad(b, 0);
            Kit.Radius(b, 12);
            b.style.width = _tileW; b.style.height = _tileH;
            b.style.flexShrink = 0;
            b.style.marginRight = 6;
            b.style.alignItems = Align.Center;
            b.style.justifyContent = Justify.Center;
            var p = Kit.Pic(key, pic);
            p.style.opacity = own ? 1 : ahead ? 0.35f : 0.75f;
            b.Add(p);
            var l = Kit.Display(words, Theme.FsTiny, own ? Theme.Text : Theme.TextDim, true);
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.pickingMode = PickingMode.Ignore;
            b.Add(l);
            if (own || next)
            {
                var c = Kit.Pic(own ? "icons/state_ok" : "icons/star", 18);
                c.style.position = Position.Absolute;
                c.style.right = 1; c.style.top = 1;
                b.Add(c);
            }
            Kit.Click(b, () => { Select(b); tap(); });
            return b;
        }

        private void Select(VisualElement b)
        {
            _selected?.EnableInClassList("df-card--selected", false);
            _selected = b;
            b?.EnableInClassList("df-card--selected", true);
        }

        private VisualElement GenTile(GenDef g, float pic)
        {
            int best = G.BestGen(g.Line);
            bool own = g.Gen <= best, ahead = g.Week > G.S.Week;
            return Tile("gen-" + g.Line + "-" + g.Gen, g.Picture, pic, own ? g.Number : ResearchModel.Month(g.Year, g.Month), own, !ahead && g.Gen == best + 1, ahead,
                () => ShowGen(g));
        }

        private VisualElement ExtraTile(ExtraDef x, float pic)
        {
            bool own = G.S.Tech.Extras.Contains(x.Id), ahead = x.Week > G.S.Week;
            return Tile("map-extra-" + x.Id, ResearchModel.ExtraPicture(x.Id), pic, own ? x.Name : ResearchModel.Month(x.Year, x.Month), own, !own && !ahead, ahead,
                () => Info(ResearchModel.ExtraPicture(x.Id), ArtKeys.Extras, x.Name, x.Effect, own ? null : ResearchModel.Month(x.Year, x.Month), ResearchModel.Points(Lines.ExtraRp(x.Id)), own, () => SpecDrawer.OpenExtras(_shell)));
        }

        private void ShowGen(GenDef g)
        {
            bool own = g.Gen <= G.BestGen(g.Line);
            string news = g.News.Length > 0 ? char.ToUpperInvariant(g.News[0]) + g.News.Substring(1) : "";
            Info(g.Picture, ResearchModel.LineColor(g.Line), g.Name + "  ·  " + g.Number, news, own ? null : ResearchModel.Month(g.Year, g.Month), ResearchModel.Points(Lines.BigRp(g.Line, g.Gen, G.S.Week)), own, () => SpecDrawer.Open(_shell, g.Line));
        }

        private void Info(string key, Color c, string title, string say, string month, string rp, bool own, Action open)
        {
            _info.Clear();
            _info.Add(Kit.PicTile(key, 44, c));
            var words = new VisualElement();
            words.style.marginLeft = 8;
            words.style.flexGrow = 1; words.style.flexShrink = 1; words.style.minWidth = 0;
            var n = Kit.Display(title, Theme.Fs, Theme.Text, true);
            n.style.whiteSpace = WhiteSpace.NoWrap;
            words.Add(n);
            if (say.Length > 0) words.Add(Kit.Dim(say, Theme.FsTiny));
            _info.Add(words);
            if (month != null)
            {
                _info.Add(Kit.Chip("icons/calendar", month));
                var r = Kit.Chip("icons/rp", rp);
                r.style.marginLeft = 5;
                _info.Add(r);
            }
            else _info.Add(Kit.Chip("icons/state_ok", "Yours", Theme.Lime));
            var b = Kit.ActionButton("Open", null, () => { _openLine?.Invoke(); open(); });
            b.name = "map-open";
            b.style.marginLeft = 8;
            _info.Add(b);
        }

        /// <summary>The next breakthrough to look at first: the one that can start or is nearest.</summary>
        private void ShowFirst()
        {
            GenDef first = null;
            for (int i = 0; i < Lines.Count; i++)
            {
                var g = Lines.Gen((LineId)i, G.BestGen((LineId)i) + 1);
                if (g != null && (first == null || g.Week < first.Week)) first = g;
            }
            if (first == null) first = Lines.Gen(LineId.Chip, Math.Max(1, G.BestGen(LineId.Chip)));
            Select(_scroll.contentContainer.Q("gen-" + first.Line + "-" + first.Gen));
            ShowGen(first);
        }

        /// <summary>Opens at today: one owned step before the ones that can start.</summary>
        private void ToFront()
        {
            if (_scrolled || !(_scroll.contentViewport.layout.width > 2)) return;
            _scrolled = true;
            int least = int.MaxValue;
            for (int i = 0; i < Lines.Count; i++) least = Math.Min(least, G.BestGen((LineId)i));
            float x = Math.Max(0, least - 1) * (_tileW + 6);
            if (x > 0) _scroll.scrollOffset = new Vector2(x, 0);
        }

        // ---------------------------------------------------------------- as a sheet

        public static void Open(Shell shell)
        {
            if (shell == null || G == null) return;
            using (Theme.Use(World.Research))
            {
                VisualElement sheet = null;
                float h = Layout.Compact ? Layout.Safe.height - Theme.T.SheetHeader - 2 * Theme.T.Pad - 2 : Mathf.Min(560, Layout.Safe.height * 0.7f);
                var map = new ResearchMap(shell, h, () => shell.CloseModal(sheet));
                sheet = shell.OpenSheet("Every year", map, 1100);
            }
            Intro.Show("i_map");
        }
    }
}
