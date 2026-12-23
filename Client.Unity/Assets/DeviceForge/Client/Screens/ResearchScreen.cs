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
    /// RESEARCH (docs/DEPTH.md 3, 4 and 7.2): the spec sheet of the company. On top the breakthroughs being worked on, with
    /// faces and weeks; under them ten tiles, one a line and Extras, each with today's number, its small upgrades and the
    /// cheapest price. A tap on a tile opens its drawer; a tap there buys. Every year of every line is behind [Map], and under
    /// the tiles where there is room.
    /// </summary>
    public sealed class ResearchScreen : Instrument
    {
        public override string Title { get { return "Research"; } }

        private const int Columns = 5;
        private Vector2 _builtArea;
        private float _stripH;
        private bool _built, _narrow, _inlineMap;
        private Game _builtFor;
        private VisualElement _strip, _projects, _mapHost;
        private Button _shrink;
        private Label _bank, _rate;
        private string _projectSig, _mapSig, _rowSig;
        private List<SpecRow> _rows;
        private readonly List<ResearchTile> _tiles = new List<ResearchTile>();   // the nine lines, then Extras
        private readonly List<int> _done = new List<int>();                       // line * 16 + generation, to celebrate
        private static Shell _shell;
        private static int _startedLine = -1;

        // ---------------------------------------------------------------- the ways in

        [AppInit]
        private static void Init(Shell shell) { _shell = shell; }

        /// <summary>Goes to Research and opens a line's drawer.</summary>
        public static void Focus(Shell shell, LineId line)
        {
            if (shell == null || Session.G == null) return;
            shell.Show(ScreenId.Research);
            SpecDrawer.Open(shell, line);
        }

        public static void OpenLine(LineId line) { Focus(_shell, line); }

        /// <summary>The old way in, by track.</summary>
        public static void Focus(Shell shell, TrackId track)
        {
            var line = Defs.LineOf(track);
            Focus(shell, line.HasValue ? line.Value : LineId.Chip);
        }

        /// <summary>A breakthrough began (from any screen): its tile jumps at the next refresh.</summary>
        internal static void Started(LineId line) { _startedLine = (int)line; }

        // ---------------------------------------------------------------- build

        public override void Build(VisualElement root)
        {
            _tiles.Clear();
            _builtFor = null;
            _projectSig = _mapSig = null;
            var t = Theme.T;
            var area = _builtArea = Shell.ContentSize;
            _narrow = area.x < 660;
            root.style.flexDirection = FlexDirection.Column;

            _stripH = Layout.Compact ? (area.y < 310 ? 48 : 56) : 68;
            root.Add(BuildStrip());

            float inner = area.y - (Layout.Wide ? 40 : Layout.Regular ? 32 : 20) - _stripH - t.Gap;
            float gap = Layout.Compact ? 6 : t.Gap;
            float width = area.x - 2 * t.Pad;
            float tileW = Mathf.Floor((width - (Columns - 1) * gap) / Columns);
            _inlineMap = !Layout.Compact && inner >= 640;
            float tileH = Mathf.Floor(_inlineMap ? Mathf.Min(210, (inner - gap) * 0.24f) : Mathf.Min(260, (inner - gap) / 2));
            tileH = Mathf.Max(88, tileH);

            var grid = new VisualElement();
            grid.name = "research-cards";
            grid.style.flexShrink = 0;
            grid.style.marginTop = t.Gap;
            for (int r = 0; r < 2; r++)
            {
                var row = TeamKit.Row();
                row.style.marginBottom = r == 0 ? gap : 0;
                for (int c = 0; c < Columns; c++)
                {
                    int i = r * Columns + c, index = i < Lines.Count ? i : -1;
                    var tile = new ResearchTile(index, tileW, tileH, () => OpenTile(index));
                    tile.style.marginRight = c < Columns - 1 ? gap : 0;
                    _tiles.Add(tile);
                    row.Add(tile);
                }
                grid.Add(row);
            }
            // the smallest screens scroll a little rather than lose a row
            if (2 * tileH + gap > inner + 1) { var s = Kit.Scroll(); s.Add(grid); root.Add(s); }
            else root.Add(grid);
            _mapHost = null;
            if (_inlineMap)
            {
                _mapHost = new VisualElement();
                _mapHost.style.flexGrow = 1; _mapHost.style.flexShrink = 1; _mapHost.style.flexBasis = 0;
                _mapHost.style.marginTop = t.Gap;
                _mapHost.userData = inner - 2 * tileH - gap - t.Gap;
                root.Add(_mapHost);
            }
            _built = true;
        }

        private VisualElement BuildStrip()
        {
            var t = Theme.T;
            _strip = TeamKit.Row();
            _strip.name = "research-strip";
            _strip.style.height = _stripH;
            _strip.style.flexShrink = 0;
            _projects = TeamKit.Row();
            _projects.style.flexGrow = 1; _projects.style.flexShrink = 1; _projects.style.flexBasis = 0;
            _projects.style.minWidth = 0;
            _strip.Add(_projects);

            _shrink = Kit.ActionButton(_narrow ? "" : "Shrink", "research/assembly_t2", () => ResearchMiniPick.Open(Shell), Kit.BtnKind.Primary);
            _shrink.name = "research-shrink";
            _shrink.style.flexShrink = 0;
            _shrink.style.marginRight = 6;
            _strip.Add(_shrink);

            // the bank again, beside the work it pays for: a tap says who makes the points
            var bank = TeamKit.Row();
            bank.name = "research-rp";
            bank.style.backgroundColor = Theme.Well;
            Kit.Radius(bank, 12);
            bank.style.height = Mathf.Min(_stripH, 56);
            bank.style.paddingLeft = 8; bank.style.paddingRight = 12;
            bank.style.flexShrink = 0;
            bank.Add(Kit.Pic("icons/rp", 30));
            var two = new VisualElement();
            two.style.marginLeft = 6;
            _bank = Kit.Display("", Theme.FsBig, Theme.Text, true);
            _bank.style.whiteSpace = WhiteSpace.NoWrap;
            two.Add(_bank);
            _rate = Kit.Dim("", Theme.FsTiny);
            _rate.style.whiteSpace = WhiteSpace.NoWrap;
            two.Add(_rate);
            bank.Add(two);
            bank.Query<VisualElement>().ForEach(e => { if (e != bank) e.pickingMode = PickingMode.Ignore; });
            Kit.Click(bank, () => PointsSheet.Open(Shell));
            _strip.Add(bank);

            var map = Kit.PicButton("icons/calendar", "Map", () => ResearchMap.Open(Shell));
            map.name = "research-map";
            map.style.marginLeft = 6;
            map.style.backgroundColor = Theme.Well;
            if (!Layout.Compact && _builtArea.y > 800) map.style.display = DisplayStyle.None;
            _strip.Add(map);
            return _strip;
        }

        private void OpenTile(int index)
        {
            if (G == null) return;
            if (index < 0) SpecDrawer.OpenExtras(Shell); else SpecDrawer.Open(Shell, (LineId)index);
        }

        // ---------------------------------------------------------------- life

        public override void OnLayout()
        {
            if (Root == null || (Shell.ContentSize - _builtArea).sqrMagnitude < 1) return;
            Root.Clear();
            Build(Root);
            Refresh();
        }

        public override void OnShow() { _rows = null; ResearchMiniPick.Unsnooze(); }

        public override void Refresh()
        {
            if (G == null || !_built) return;
            if (_builtFor != G) { _builtFor = G; _projectSig = _mapSig = null; _rows = null; _done.Clear(); }

            bool hold = TeamKit.FingerHolds(Root, Refresh);
            if (!hold || _projectSig == null) FillProjects();
            _bank.text = Math.Floor(G.Rp + 1e-9).ToString("0");
            _rate.text = TeamKit.Signed(G.RpPerWeek()) + " / wk";

            var phone = ResearchModel.Phone(G);
            // working out the sheet evaluates the board many times: only when something in it can have changed
            string sig = phone == null ? "" : phone.Id + "|" + phone.Parts.Count + "|" + G.Year + "|" + G.S.People.RpSpent + "|" + G.S.MiniPicks.Count + "|" + string.Join(",", G.S.Tech.Gen);
            if (phone == null) _rows = null;
            else if (_rows == null || sig != _rowSig) _rows = G.SpecSheet(phone, null);
            _rowSig = sig;
            var rows = _rows;
            foreach (var tile in _tiles)
            {
                if (tile.Index < 0) tile.ShowExtras(G);
                else tile.Show(G, rows != null ? rows[tile.Index] : null);
            }
            bool due = ResearchMiniPick.Due;
            _shrink.style.display = due ? DisplayStyle.Flex : DisplayStyle.None;
            if (due) ResearchMiniPick.AutoOpen(Shell);
            if (!hold || _mapSig == null) FillMap();
            Celebrate();
        }

        private void FillProjects()
        {
            var list = G.S.Tech.Projects;
            string sig = G.ProjectCap + "|";
            foreach (var p in list) sig += p.Id + ":" + p.Done.ToString("0.0") + ":" + string.Join(",", p.People) + ":" + G.WeeksLeft(p) + ";";
            if (sig == _projectSig) return;
            _projectSig = sig;
            _projects.Clear();
            int places = Math.Max(G.ProjectCap, list.Count);
            bool narrow = _narrow || places > 2 && Layout.Compact;
            for (int i = 0; i < places; i++)
            {
                if (i > list.Count) break;   // one free place says it for all
                var p = i < list.Count ? list[i] : null;
                int id = p != null ? p.Id : -1;
                var c = new ResearchProjectCard(G, p, i, _stripH, narrow, () => { if (id >= 0) ProjectSheet.Open(Shell, id); else PickFirst(); });
                c.style.marginRight = 6;
                c.style.maxWidth = 330;
                if (p != null) { c.style.flexGrow = 1; c.style.flexBasis = 0; }
                _projects.Add(c);
            }
        }

        /// <summary>A free place: the drawer of the breakthrough to begin with, or of the nearest one.</summary>
        private void PickFirst()
        {
            Upgrade best = null;
            for (int i = 0; i < Lines.Count; i++)
            {
                var u = G.Big((LineId)i, null);
                if (u == null || ResearchModel.ProjectOn(G, u.Line) != null) continue;
                if (Lesson.Active && u.Line == LineId.Battery) { best = u; break; }
                if (best == null || u.CanBuy && !best.CanBuy || u.CanBuy == best.CanBuy && u.WeeksAway < best.WeeksAway) best = u;
            }
            if (best != null) SpecDrawer.Open(Shell, best.Line);
            else Shell.Toast("Everything is invented", Theme.Lime, "icons/state_ok");
        }

        private void FillMap()
        {
            if (_mapHost == null) return;
            string sig = string.Join(",", G.S.Tech.Gen) + "|" + G.S.Tech.Extras.Count + "|" + G.S.Week / 4;
            if (sig == _mapSig) return;
            _mapSig = sig;
            _mapHost.Clear();
            _mapHost.Add(new ResearchMap(Shell, (float)_mapHost.userData, null));
        }

        public override void OnWeek(List<GameEvent> events)
        {
            foreach (var e in events) if (e.Kind == EventKind.ResearchDone && e.Id >= 0) _done.Add(e.Id);
            if (_done.Count > 6) _done.RemoveRange(0, _done.Count - 6);
        }

        private ResearchTile TileOf(int line) { foreach (var x in _tiles) if (x.Index == line) return x; return null; }

        private void Celebrate()
        {
            if (Root == null || Root.panel == null) return;
            if (_startedLine >= 0) { var s = TileOf(_startedLine); _startedLine = -1; if (s != null) s.Celebrate(0.1f); }
            if (_done.Count == 0) return;
            float delay = 0.2f;
            foreach (int key in _done) { var tile = TileOf(key / 16); if (tile != null) { tile.Celebrate(delay); delay += 0.12f; } }
            int last = _done[_done.Count - 1];
            _done.Clear();
            var over = TileOf(last / 16);
            var g = Lines.Gen((LineId)(last / 16), last % 16);
            if (over != null && g != null)
                Root.schedule.Execute(() => { if (over.panel != null) Reward.Pop(over, g.Picture, g.Name + "!", Theme.Lime, 48); }).StartingIn(120);
            Sfx.Chime();
        }
    }

    /// <summary>Where the points come from: every head with what it makes a week, and what makes all of them faster.</summary>
    public static class PointsSheet
    {
        public static void Open(Shell shell)
        {
            var g = Session.G;
            if (shell == null || g == null) return;
            using (Theme.Use(World.Research))
            {
                var t = Theme.T;
                var body = new VisualElement();
                body.name = "points-sheet";
                VisualElement sheet = null;
                var faces = TeamKit.Row();
                faces.style.flexWrap = Wrap.Wrap;
                faces.style.alignItems = Align.FlexStart;
                foreach (var p in g.Team())
                {
                    int id = p.Id;
                    var f = new VisualElement();
                    f.name = "points-" + id;
                    f.AddToClassList("df-card");
                    f.AddToClassList("df-card--hover");
                    Kit.Pad(f, 4);
                    f.style.width = 92;
                    f.style.alignItems = Align.Center;
                    f.style.marginRight = 6; f.style.marginBottom = 6;
                    f.Add(TeamKit.Face(p, 60));
                    f.Add(Kit.Display(Game.FirstName(p), Theme.FsSmall, Theme.Text, true));
                    double ideas = g.IdeasPerWeek(p);
                    f.Add(ideas > 0 ? Kit.Chip("icons/rp", TeamKit.Signed(ideas), Theme.Lime) : Kit.Chip(TeamKit.JobIcon((Job)p.Job), TeamKit.JobWord((Job)p.Job)));
                    f.Query<VisualElement>().ForEach(e => { if (e != f) e.pickingMode = PickingMode.Ignore; });
                    Kit.Click(f, () => { shell.CloseModal(sheet); PersonCard.Open(shell, id); });
                    faces.Add(f);
                }
                body.Add(faces);
                Label v;
                body.Add(DeskUi.PicLine("icons/rp", "Together each week", out v)); v.text = TeamKit.Signed(g.RpPerWeek());
                body.Add(DeskUi.PicLine(ArtKeys.LabLevel(Math.Max(1, g.S.LabLevel)), "Lab level " + g.S.LabLevel, out v)); v.text = "+" + 5 * g.S.LabLevel + "%";
                body.Add(DeskUi.PicLine(ArtKeys.Facility(g.S.Facility), g.Facility.Name, out v)); v.text = "x" + g.Facility.PointsX.ToString("0.0");
                body.Add(DeskUi.PicLine("icons/fx_morale", "Mood", out v)); v.text = "x" + g.S.Morale.ToString("0.00");
                body.Add(DeskUi.PicLine("icons/state_ok", "Earned so far", out v)); v.text = g.S.People.RpEarned.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture);
                sheet = shell.OpenSheet("Your points", body, 760);
            }
        }
    }
}
