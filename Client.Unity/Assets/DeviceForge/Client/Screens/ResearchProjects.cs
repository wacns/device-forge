using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// A breakthrough being worked on, or a free place, in the strip on top of the Research screen: its picture, who works on
    /// it, how far it is and the weeks left. A tap opens its sheet (team and stop), or the line to begin with.
    /// </summary>
    public sealed class ResearchProjectCard : VisualElement
    {
        public ResearchProjectCard(Game g, Project p, int index, float height, bool narrow, Action onTap)
        {
            name = p != null ? "project-" + index : "project-free";
            AddToClassList("df-card");
            AddToClassList("df-card--hover");
            Kit.Pad(this, 0);
            Kit.Radius(this, 14);
            style.height = height;
            style.flexDirection = FlexDirection.Row;
            style.alignItems = Align.Center;
            style.paddingLeft = 5; style.paddingRight = 10;
            style.flexShrink = 1; style.minWidth = 0;
            Kit.Click(this, onTap);
            float pic = height - 16;
            if (p == null)
            {
                Add(Kit.Pic("icons/job_big", pic));
                var w = Kit.Display(narrow ? "Free" : "Free place", Theme.FsSmall, Theme.TextDim, true);
                w.style.marginLeft = 6;
                w.style.whiteSpace = WhiteSpace.NoWrap;
                Add(w);
                style.opacity = 0.85f;
            }
            else
            {
                var gen = Lines.Gen((LineId)p.Line, p.Gen);
                bool stands = p.People.Count == 0;   // it keeps its place, but nothing happens until somebody joins (Game.WaitingProject)
                Add(Kit.PicTile(gen.Picture, pic, ResearchModel.LineColor((LineId)p.Line)));
                if (stands) { var seat = Kit.Pic("people/seat_empty", pic - 2); seat.style.marginLeft = 5; Add(seat); }
                if (!narrow)
                {
                    int shown = 0;
                    foreach (int id in p.People)
                    {
                        var who = g.PersonById(id);
                        if (who == null || shown++ == 3) continue;
                        var f = Kit.Portrait(TeamKit.FaceKey(who), pic - 2);
                        f.style.marginLeft = shown == 1 ? 5 : -12;
                        Add(f);
                    }
                }
                var col = new VisualElement();
                col.style.marginLeft = 7;
                col.style.flexGrow = 1; col.style.flexShrink = 1; col.style.minWidth = 0;
                int weeks = g.WeeksLeft(p);
                var l = Kit.Display(narrow ? weeks >= 999 ? "waits" : weeks + " wk" : gen.Name, Theme.FsSmall, stands && narrow ? Theme.Warn : Theme.Text, true);
                l.style.whiteSpace = WhiteSpace.NoWrap;
                l.style.overflow = Overflow.Hidden;
                l.style.textOverflow = TextOverflow.Ellipsis;
                col.Add(l);
                var bar = new Kit.Bar(Theme.Lime, 8);
                bar.style.marginTop = 3;
                bar.SetValue(ResearchModel.Share(p));
                col.Add(bar);
                Add(col);
                if (!narrow)
                {
                    var w = Kit.Display(weeks >= 999 ? "waits" : weeks + " wk", Theme.Fs, weeks >= 999 ? Theme.Warn : Theme.Text, true);
                    w.style.marginLeft = 8;
                    w.style.whiteSpace = WhiteSpace.NoWrap;
                    Add(w);
                }
            }
            this.Query<VisualElement>().ForEach(e => { if (e != this) e.pickingMode = PickingMode.Ignore; });
        }
    }

    /// <summary>
    /// The faces to choose one to three people from for a line's work, best first (docs/DEPTH.md 7.2). A tap adds or takes
    /// away; the last one always stays, so there is never an empty team. Whoever is tied up elsewhere is dim and says why.
    /// </summary>
    public sealed class LeadPicker : VisualElement
    {
        public readonly List<int> Chosen;
        private readonly LineId _line;
        private readonly int _project;
        private readonly Action _changed;
        private readonly Dictionary<int, VisualElement> _faces = new Dictionary<int, VisualElement>();

        private static Game G { get { return Session.G; } }

        public LeadPicker(LineId line, int project, List<int> chosen, Action changed)
        {
            _line = line; _project = project; _changed = changed;
            Chosen = new List<int>(chosen);
            style.flexDirection = FlexDirection.Row;
            style.flexWrap = Wrap.Wrap;
            style.alignItems = Align.FlexStart;
            var order = new List<int>(chosen);
            foreach (int id in G.SuggestTeam(line, 99)) if (!order.Contains(id)) order.Add(id);
            foreach (var p in G.Team()) if (!order.Contains(p.Id)) order.Add(p.Id);
            foreach (int id in order) { var p = G.PersonById(id); if (p != null && p.Here) Add(FaceOf(p)); }
            Paint();
        }

        private bool Free(Person p) { return p.Job == (int)Job.Ideas || p.Job == (int)Job.Rest || p.Job == (int)Job.Breakthrough && p.Target == _project; }

        private VisualElement FaceOf(Person p)
        {
            var skill = Lines.SkillOf(_line);
            float size = Layout.Compact ? 72 : 96;
            var f = new VisualElement();
            f.name = "lead-" + p.Id;
            f.AddToClassList("df-card");
            f.AddToClassList("df-card--hover");
            Kit.Pad(f, 4);
            f.style.width = size + 26;
            f.style.marginRight = 6; f.style.marginBottom = 6;
            f.style.alignItems = Align.Center;
            f.Add(TeamKit.Face(p, size));
            var n = Kit.Display(Game.FirstName(p), Theme.Fs, Theme.Text, true);
            n.style.whiteSpace = WhiteSpace.NoWrap;
            f.Add(n);
            var chips = TeamKit.Row(Justify.Center);
            var s = Kit.Chip(TeamKit.SkillIcon(skill), p.Skill[(int)skill].ToString(), TeamKit.SkillColor(skill));
            chips.Add(s);
            int finisher = Defs.TalentIndex("Finisher");
            if (p.Talent == finisher || p.Talent2 == finisher) { var x = Kit.Pic(Defs.Talents[finisher].Icon, 24); x.style.marginLeft = 3; chips.Add(x); }
            f.Add(chips);
            var e = TeamKit.EnergyBar(p, size + 6, false);
            e.style.marginTop = 3;
            f.Add(e);
            if (!Free(p)) f.style.opacity = 0.45f;
            f.Query<VisualElement>().ForEach(x => { if (x != f) x.pickingMode = PickingMode.Ignore; });
            int id = p.Id;
            Kit.Click(f, () => Tap(id));
            _faces[id] = f;
            return f;
        }

        private void Tap(int id)
        {
            var p = G.PersonById(id);
            var f = _faces[id];
            if (p == null) return;
            if (!Free(p))
            {
                Sfx.Error();
                Tween.Shake(f);
                int held = G.HeldWeeks(p);
                Reward.Pop(f, TeamKit.JobIcon((Job)p.Job), TeamKit.JobWord((Job)p.Job) + (held > 0 ? ", " + ResearchModel.Weeks(held) : ""), Theme.Warn, 28, true);
                return;
            }
            if (Chosen.Contains(id))
            {
                if (Chosen.Count == 1) { Tween.Pulse(f, 0.05f, 0.3f); return; }   // somebody has to do it
                Chosen.Remove(id);
            }
            else
            {
                if (Chosen.Count >= Game.MostOnAJob) Chosen.RemoveAt(Chosen.Count - 1);   // three at most: the last one makes room
                Chosen.Add(id);
            }
            Paint();
            Tween.Pulse(f, 0.05f, 0.25f);
            _changed?.Invoke();
        }

        private void Paint()
        {
            foreach (var kv in _faces)
            {
                bool on = Chosen.Contains(kv.Key);
                kv.Value.EnableInClassList("df-card--selected", on);
                var tick = kv.Value.Q("tick");
                if (on && tick == null)
                {
                    var t = Kit.Pic("icons/state_ok", 26);
                    t.name = "tick";
                    t.style.position = Position.Absolute;
                    t.style.right = 0; t.style.top = 0;
                    kv.Value.Add(t);
                }
                else if (!on && tick != null) tick.RemoveFromHierarchy();
            }
        }
    }

    /// <summary>"Who leads Lithium?": faces, best first and one already chosen, the weeks it takes them, and Start.</summary>
    public static class LeadSheet
    {
        private static Game G { get { return Session.G; } }

        /// <param name="started">Runs after the breakthrough has begun and the state has changed, before this sheet closes.</param>
        public static void Open(Shell shell, LineId line, Action started = null)
        {
            if (shell == null || G == null) return;
            var u = G.Big(line, null);
            if (u == null) return;
            using (Theme.Use(World.Research))
            {
                var t = Theme.T;
                var gen = Lines.Gen(line, G.BestGen(line) + 1);
                VisualElement sheet = null;
                Label weeks = null;
                VisualElement loss = null;
                LeadPicker picker = null;
                bool done = false;

                Action start = () =>
                {
                    if (done) return;
                    string err;
                    if (!G.StartBreakthrough(line, picker.Chosen, out err))
                    {
                        Sfx.Error();
                        Reward.Pop(weeks, "icons/state_lock", picker.Chosen.Count == 0 ? "Everybody is busy" : err, Theme.Warn, 28);
                        return;
                    }
                    done = true;
                    var lead = G.PersonById(picker.Chosen[0]);
                    started?.Invoke();
                    shell.CloseModal(sheet);
                    Sfx.Stamp();
                    Kit.Haptic(HapticKind.Stamp);
                    shell.Toast(Game.FirstName(lead) + (lead.Id == 0 ? " start " : " starts ") + gen.Name, Theme.Lime, TeamKit.FaceKey(lead, "work"));
                    ResearchScreen.Started(line);
                    Session.Changed();
                };

                var body = TeamKit.Row();
                body.name = "lead-sheet";
                body.style.alignItems = Align.FlexStart;
                var side = Kit.Card();
                Kit.Pad(side, Mathf.Max(6, t.CardPad - 4));
                side.style.width = Layout.Compact ? 168 : 240;
                side.style.flexShrink = 0;
                side.style.alignItems = Align.Center;
                side.style.marginLeft = t.Gap;
                side.Add(Kit.PicTile(gen.Picture, Layout.Compact ? 72 : 128, ResearchModel.LineColor(line)));
                weeks = Kit.Display("", Theme.FsTitle, Theme.Text, true);
                weeks.name = "lead-weeks";
                weeks.style.marginTop = 4;
                side.Add(weeks);
                loss = TeamKit.Row(Justify.Center);
                side.Add(loss);
                var price = TeamKit.Row(Justify.Center);
                price.style.marginTop = 6;
                price.Add(Kit.Chip("icons/rp", ResearchModel.Points(u.Rp)));
                var cash = Kit.Chip("icons/cash", ResearchModel.CompactMoney(u.Cash));
                cash.style.marginLeft = 5;
                price.Add(cash);
                side.Add(price);

                Action paint = () =>
                {
                    int w = picker.Chosen.Count == 0 ? 0 : G.WeeksFor(line, picker.Chosen);
                    weeks.text = picker.Chosen.Count == 0 ? "All busy" : ResearchModel.Weeks(w);
                    Tween.Pulse(weeks, 0.1f, 0.25f);
                    double less = 0;
                    foreach (int id in picker.Chosen) less += G.IdeasPerWeek(G.PersonById(id));
                    loss.Clear();
                    if (less > 0.05) loss.Add(Kit.Chip("icons/rp", "−" + less.ToString("0.0") + " / wk", Theme.Warn));
                };
                picker = new LeadPicker(line, -1, G.SuggestTeam(line, 1), paint);
                picker.style.flexGrow = 1; picker.style.flexShrink = 1; picker.style.flexBasis = 0;
                body.Add(picker);
                body.Add(side);
                paint();
                var go = new SheetAction("Start", start, Kit.BtnKind.Primary);
                sheet = shell.OpenSheet("Who leads " + gen.Name + "?", body, 900, true, go);
                if (go.Button != null) go.Button.name = "res-start";
            }
        }
    }

    /// <summary>A running breakthrough: its team, which can change at any time, the weeks left, and Stop with what comes back.</summary>
    public static class ProjectSheet
    {
        private static Game G { get { return Session.G; } }

        private static Project Find(int id)
        {
            if (G != null) foreach (var p in G.S.Tech.Projects) if (p.Id == id) return p;
            return null;
        }

        public static void Open(Shell shell, int projectId, Action changed = null)
        {
            var p = Find(projectId);
            if (shell == null || p == null) return;
            using (Theme.Use(World.Research))
            {
                var t = Theme.T;
                var line = (LineId)p.Line;
                var gen = Lines.Gen(line, p.Gen);
                VisualElement sheet = null;
                LeadPicker picker = null;
                var body = TeamKit.Row();
                body.name = "project-sheet";
                body.style.alignItems = Align.FlexStart;
                var side = Kit.Card();
                Kit.Pad(side, Mathf.Max(6, t.CardPad - 4));
                side.style.width = Layout.Compact ? 190 : 260;
                side.style.flexShrink = 0;
                side.style.alignItems = Align.Stretch;
                side.style.marginLeft = t.Gap;
                var tile = Kit.PicTile(gen.Picture, Layout.Compact ? 64 : 128, ResearchModel.LineColor(line));
                tile.style.alignSelf = Align.Center;
                side.Add(tile);
                var number = Kit.Display(gen.Number, Theme.Fs, Theme.Text, true);
                number.style.unityTextAlign = TextAnchor.MiddleCenter;
                side.Add(number);
                var bar = new Kit.PicProgress("icons/stat_time", Theme.Lime, "");
                bar.style.marginTop = 6;
                side.Add(bar);
                Action paint = () =>
                {
                    var now = Find(projectId);
                    if (now != null) bar.Set(ResearchModel.Share(now), ResearchModel.Weeks(G.WeeksLeft(now)));
                };
                picker = new LeadPicker(line, projectId, new List<int>(p.People), () =>
                {
                    string err;
                    if (!G.SetProjectTeam(projectId, picker.Chosen, out err)) { Sfx.Error(); shell.Toast(Words.Short(err), Theme.Red, "icons/state_warn"); }
                    paint();
                    Session.Changed();
                    changed?.Invoke();
                });
                picker.name = "project-team";
                picker.style.flexGrow = 1; picker.style.flexShrink = 1; picker.style.flexBasis = 0;
                var stop = Kit.ActionButton("Stop", "icons/act_remove", () =>
                {
                    var now = Find(projectId);
                    if (now == null) { shell.CloseModal(sheet); return; }
                    var ask = shell.Alert("Stop " + gen.Name + "?", ResearchModel.Points(now.RpPaid) + " points and " + Game.Money(G.CancelRefundOf(now)) + " come back. The work done is lost.", "Stop it", () =>
                    {
                        if (!G.CancelBreakthrough(projectId)) return;
                        shell.CloseModal(sheet);
                        Sfx.Coin();
                        Session.Changed();
                        changed?.Invoke();
                    }, "Go on", true);
                    if (ask != null) ask.name = "project-stop-ask";
                });
                stop.name = "project-cancel";
                stop.style.marginTop = t.Gap;
                side.Add(stop);
                body.Add(picker);
                body.Add(side);
                paint();
                sheet = shell.OpenSheet(gen.Name, body, 900);
            }
        }
    }
}
