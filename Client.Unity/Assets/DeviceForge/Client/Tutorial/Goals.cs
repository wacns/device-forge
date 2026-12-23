using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.SetPieces;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Tutorial
{
    /// <summary>
    /// The to-do card (docs/VISUAL.md §4.4): one goal at a time through the first year, a picture, two or three words and a
    /// thick bar. A reached goal is stamped, celebrated and becomes a sticker. No money and no bonus, so nothing in the game
    /// depends on it. After the first year come the first times of the later years (a camera, a phone without keys) and the
    /// marks of the chapter that runs.
    /// </summary>
    public static class Goals
    {
        internal sealed class Goal
        {
            public string Id, Words, Picture;
            public ScreenId Screen;
            public string Ring;                      // element to ring when the card is tapped
            public Func<Game, float> Progress;       // 0..1; 1 = reached
            public Func<Game, string> Number;        // the text on the bar
            public Func<Game, bool> Open;            // false: not yet, leave it out for now
            public Func<Game, bool> Gone;            // true: can not be reached any more
            public bool Later;                       // not one of the first year: stays until it is reached
        }

        private static readonly Goal[] FirstYear = Define();
        private static readonly Dictionary<string, Goal> Marks = new Dictionary<string, Goal>();
        private static Shell _shell;
        private static Game _game;
        private static bool _off;
        private static Goal _current;
        private static float _progress, _readyAt, _lookedAt;
        private static int _row;
        private static readonly List<WeakReference<VisualElement>> Views = new List<WeakReference<VisualElement>>();
        private static VisualElement _flag;

        /// <summary>The goal on the card changed, or it was stamped (the Lab redraws its stickers).</summary>
        public static event Action Changed;

        /// <summary>The lesson hides the card until its last step hands it over.</summary>
        private static bool Held { get { return Lesson.Active && Lesson.StepId != "done"; } }

        /// <summary>True while there is a goal to show.</summary>
        public static bool Any { get { return _current != null && !Held; } }

        /// <summary>Pictures of the goals reached so far, for the garage whiteboard.</summary>
        public static List<string> Stickers()
        {
            var list = new List<string>();
            if (Session.G == null) return list;
            foreach (var g in FirstYear) if (Stamped(g)) list.Add(g.Picture);
            foreach (var g in Marks.Values) if (Stamped(g)) list.Add(g.Picture);
            return list;
        }

        // ---------------------------------------------------------------- the goals

        private static int Own(Game g, Func<Product, bool> f)
        {
            int n = 0;
            foreach (var p in g.S.Products) if (p.Owner < 0 && f(p)) n++;
            return n;
        }

        private static long Sold(Game g) { long n = 0; foreach (var p in g.S.Products) if (p.Owner < 0) n += p.Units; return n; }

        /// <summary>The first phone's score, and the best later one.</summary>
        private static void Scores(Game g, out double first, out double best)
        {
            first = best = 0;
            foreach (var p in g.S.Products)
            {
                if (p.Owner >= 0 || p.Review == null) continue;
                if (first <= 0) first = p.Review.R; else best = Math.Max(best, p.Review.R);
            }
        }

        private static float Research(Game g)
        {
            for (int i = 0; i < Lines.Count; i++) if (g.BestGen((LineId)i) > (i == (int)LineId.Camera ? 0 : 1)) return 1;
            float best = 0;
            foreach (var p in g.S.Tech.Projects) if (p.Work > 0) best = Mathf.Max(best, (float)(p.Done / p.Work));
            return Mathf.Min(best, 0.99f);
        }

        /// <summary>Small upgrades and extras bought so far.</summary>
        private static int Upgrades(Game g)
        {
            var t = g.S.Tech;
            int n = t.Extras.Count;
            for (int i = 0; i < t.Strong.Length; i++) n += t.Strong[i] + t.Lean[i] + t.Refine[i];
            return n;
        }

        private static int BestSkill(Game g) { int n = 0; foreach (var p in g.Team()) n = Math.Max(n, p.Skill[(int)Game.BestSkill(p)]); return n; }

        private static float Of(double have, double want) { return want <= 0 ? 1 : Mathf.Clamp01((float)(have / want)); }

        private static bool YearOver(Game g) { return g.S.Years.Count > 0; }

        private static Goal[] Define()
        {
            return new[]
            {
                new Goal { Id = "g_sell_1k", Words = "Sell 1,000 phones", Picture = "icons/stat_sales", Screen = ScreenId.Products,
                    Progress = g => Of(Sold(g), 1000), Number = g => Game.Units(Math.Min(1000, Sold(g))) },
                new Goal { Id = "g_research_1", Words = "Finish a breakthrough", Picture = "icons/job_big", Screen = ScreenId.Research, Ring = "project-0",
                    Progress = Research, Number = g => Mathf.RoundToInt(Research(g) * 100) + "%" },
                new Goal { Id = "g_restock", Words = "Never run out", Picture = "icons/stat_stock", Screen = ScreenId.Products, Ring = "product-restock",
                    Progress = g => Of(LessonStore.Number("n.stocked"), 8), Number = g => Math.Min(8, (int)LessonStore.Number("n.stocked")) + "/8",
                    Open = g => Own(g, g.OnSale) > 0 || LessonStore.Number("n.stocked") >= 8 },
                new Goal { Id = "g_deal", Words = "Close a deal", Picture = "icons/nav_deals", Screen = ScreenId.Offers, Ring = "deal-accept",
                    Progress = g => Dealt(g) ? 1 : 0, Number = g => Dealt(g) ? "1/1" : "0/1" },
                new Goal { Id = "g_phone_2", Words = "Launch phone two", Picture = "parts/phone_unfinished", Screen = ScreenId.Bench, Ring = "bench-build",
                    Progress = g => SecondPhone(g) / 3f, Number = g => SecondPhone(g) + "/3" },
                new Goal { Id = "g_better", Words = "Beat your score", Picture = "icons/star", Screen = ScreenId.Products,
                    Progress = Better, Number = g => { double a, b; Scores(g, out a, out b); return (b > 0 ? b.ToString("0.0") : "?") + "/" + a.ToString("0.0"); },
                    Open = g => { double a, b; Scores(g, out a, out b); return a > 0; } },
                new Goal { Id = "g_upgrades", Words = "Buy 5 upgrades", Picture = "icons/step_strong", Screen = ScreenId.Research, Ring = "rp-tile",
                    Progress = g => Of(Upgrades(g), 5), Number = g => Math.Min(5, Upgrades(g)) + "/5" },
                new Goal { Id = "g_hire", Words = "Hire someone", Picture = "people/lead_01", Screen = ScreenId.Company, Ring = "company-tab-door",
                    Progress = g => g.TeamSize > 2 ? 1 : 0, Number = g => g.TeamSize > 2 ? "1/1" : "0/1" },
                new Goal { Id = "g_skill5", Words = "Someone reaches 5", Picture = "icons/skill_circuit", Screen = ScreenId.Home, Ring = "team-row",
                    Progress = g => Of(BestSkill(g), 5), Number = g => Math.Min(5, BestSkill(g)) + "/5" },
                new Goal { Id = "g_million", Words = "Earn $1M", Picture = "icons/cash", Screen = ScreenId.Finance,
                    Progress = g => Of(g.S.Life.Revenue, 1_000_000), Number = g => Game.Money(Math.Min(1_000_000, g.S.Life.Revenue)) },
                new Goal { Id = "g_workshop", Words = "Move house", Picture = "research/facility_2", Screen = ScreenId.Company, Ring = "build-upgrade|company-tab-building",
                    Progress = g => g.S.Facility >= 2 ? 1 : Mathf.Min(0.99f, Of(g.S.Cash, Defs.Facilities[1].Cost)), Number = g => Game.Money(Defs.Facilities[1].Cost) },
                new Goal { Id = "g_expo", Words = "Visit the Expo", Picture = "scenes/ev_expo", Screen = ScreenId.Home, Ring = "home-expo",
                    Progress = g => g.S.ExpoStand >= 0 || LessonStore.Has("n.expo") ? 1 : 0, Number = g => "0/1",
                    Open = g => g.S.ExpoInviteOpen || g.S.ExpoStand >= 0 || LessonStore.Has("n.expo"), Gone = YearOver },
                new Goal { Id = "g_profit", Words = "End the year up", Picture = "icons/stat_profit", Screen = ScreenId.Finance,
                    // closes with the year report: until then the bar only shows where the year stands
                    Progress = g => YearOver(g) ? (g.S.Years[0].Profit > 0 ? 1 : 0) : Mathf.Min(0.95f, 0.5f + 0.45f * Mathf.Clamp((float)(YearSoFar(g) / 500_000), -1, 1)),
                    Number = g => Game.Money(YearOver(g) ? g.S.Years[0].Profit : YearSoFar(g)), Gone = g => YearOver(g) && g.S.Years[0].Profit <= 0 },
                new Goal { Id = "g_camera", Words = "Put a camera in", Picture = "icons/line_camera", Screen = ScreenId.Bench, Ring = "part-camera|bench-tab-parts", Later = true,
                    Progress = g => First(g, TestPhoto.HasCamera), Number = g => First(g, TestPhoto.HasCamera) >= 1 ? "3/3" : g.BestGen(LineId.Camera) > 0 ? "2/3" : "1/3", Open = g => g.S.Week >= Lines.Gen(LineId.Camera, 1).Week },
                new Goal { Id = "g_touch", Words = "First touch phone", Picture = "parts/input_touch", Screen = ScreenId.Bench, Ring = "shape-3|shape-open|bench-tab-body", Later = true,
                    Progress = g => First(g, d => d.Input >= (int)InputKind.Touch), Number = g => First(g, d => d.Input >= (int)InputKind.Touch) >= 1 ? "3/3" : Math.Min(2, (g.BestGen(LineId.Body) >= 6 ? 1 : 0) + (g.BestGen(LineId.Screen) >= 6 ? 1 : 0)) + "/3", Open = g => g.S.Week >= Lines.Gen(LineId.Body, 6).Week },
            };
        }

        /// <summary>1 when a phone like this has been launched, two thirds while one is being built.</summary>
        private static float First(Game g, Func<Design, bool> f)
        {
            if (Own(g, p => p.LaunchWeek >= 0 && f(p.Design)) > 0) return 1;
            return Own(g, p => f(p.Design)) > 0 ? 0.66f : 0.2f;
        }

        // bulk orders and cards are inside Revenue already (the same sum as in the year report)
        private static double YearSoFar(Game g) { return g.S.Year0.Revenue - g.S.Year0.Expenses; }

        private static bool Dealt(Game g)
        {
            foreach (var d in g.S.Deals) if (d.AgreedPrice > 0) return true;
            foreach (var o in g.S.Offers) if (o.Accepted) return true;
            return false;
        }

        private static int SecondPhone(Game g)
        {
            int designs = 0;
            foreach (var d in g.S.Designs) if (d.Owner < 0) designs++;
            int built = Own(g, p => true), launched = Own(g, p => p.LaunchWeek >= 0);
            return launched >= 2 ? 3 : built >= 2 ? 2 : designs >= 2 ? 1 : 0;
        }

        private static float Better(Game g)
        {
            double first, best;
            Scores(g, out first, out best);
            if (first <= 0 || best <= 0) return 0;
            return best > first ? 1 : Mathf.Min(0.99f, (float)(best / first));
        }

        // ---------------------------------------------------------------- which one is on the card

        private static bool Stamped(Goal g) { return LessonStore.Has(g.Id); }

        private static bool Reached(Goal goal, Game g)
        {
            try { return goal.Progress(g) >= 1; } catch (Exception e) { Debug.LogException(e); return false; }
        }

        private static List<Goal> Waiting(Game g)
        {
            var list = new List<Goal>();
            if (g.S.Bankrupt) return list;
            foreach (var goal in FirstYear)
                {
                    // a company that began later in the story has these behind it
                    if (!goal.Later && g.S.StartYear > Defs.StartYear) continue;
                    if (Stamped(goal) || LessonStore.Has("later." + goal.Id) || (goal.Gone != null && goal.Gone(g)) || (goal.Open != null && !goal.Open(g))) continue;
                    if (!goal.Later && YearOver(g) && !Reached(goal, g)) continue;   // the first year is over: only what was reached counts
                    list.Add(goal);
                }
            if (list.Count > 0 || !YearOver(g) || g.S.EraEnd != EraEndState.NotYet) return list;
            int chapter = g.Chapter, by = Game.ChapterEnds[chapter - 1];
            foreach (var m in g.Summary().Marks)
            {
                Goal goal;
                string id = (chapter > 1 ? "e" + chapter + "_" : "e_") + m.Key;   // the first chapter's marks keep the name they have in saves
                if (!Marks.TryGetValue(id, out goal))
                {
                    string key = m.Key;
                    goal = Marks[id] = new Goal
                    {
                        Id = id, Words = Short(key, m.Title), Picture = key == "loved" ? "icons/stat_appeal" : key == "profit" ? "icons/stat_profit" : "icons/nav_market",
                        Screen = key == "profit" ? ScreenId.Finance : key == "loved" ? ScreenId.Bench : ScreenId.Market,
                        Progress = x => { foreach (var y in x.Summary().Marks) if (y.Key == key) return y.Done ? 1 : 0; return 0; },
                        Number = x => "by " + by,
                    };
                }
                // "profit" is about the last year: it can only be told at the end
                if (!Stamped(goal) && !LessonStore.Has("later." + goal.Id) && m.Key != "profit") list.Add(goal);
            }
            return list;
        }

        private static string Short(string key, string title)
        {
            return key == "loved" ? "Make a 7+ phone" : key == "outsold" ? "Outsell a rival" : title;
        }

        [AppInit(85)]
        private static void Init(Shell shell)
        {
            _shell = shell;
            Session.OnChanged += () => _lookedAt = -10;
            Session.OnWeek += Week;
            shell.Root.schedule.Execute(Frame).Every(100);
        }

        private static void Week(List<GameEvent> events)
        {
            var g = Session.G;
            if (g == null || _off || YearOver(g)) return;
            bool stocked = false, empty = false;
            foreach (var p in g.S.Products)
                if (p.Owner < 0 && p.Stage == (int)ProductStage.OnSale) { if (p.Stock > 0) stocked = true; else empty = true; }
            if (empty) LessonStore.SetNumber("n.stocked", 0);
            else if (stocked) LessonStore.SetNumber("n.stocked", LessonStore.Number("n.stocked") + 1);
            if (g.S.ExpoStand >= 0) LessonStore.Mark("n.expo");
        }

        private static void Enter(Game g)
        {
            _game = g;
            _current = null;
            _row = 0;
            _off = false;
            if (g == null) return;
            // a company from before the goals existed, already past its first year: the card stays away
            if (!LessonStore.Has("goals"))
            {
                int age = g.S.Week - (g.S.StartYear - Defs.StartYear) * Defs.WeeksPerYear;
                LessonStore.Set("goals", age >= 52 ? "off" : "on");
                // a company met half way: what it has already done is stamped without a party
                if (g.S.StartYear > Defs.StartYear) foreach (var goal in FirstYear) if (goal.Later && Reached(goal, g)) LessonStore.Mark(goal.Id);   // it began with such a phone on sale
                if (age > 4 && !LessonStore.Has("lesson")) foreach (var goal in FirstYear) if (goal.Id != "g_profit" && Reached(goal, g)) LessonStore.Mark(goal.Id);
            }
            _off = LessonStore.Get("goals") == "off";
        }

        private static void Frame()
        {
            if (_shell == null) return;
            var g = Session.G;
            if (g != _game) { Enter(g); Refresh(); }
            Flag();
            float now = Time.unscaledTime;
            if (g == null || _off || Held) { if (_current != null) { _current = null; Refresh(); } return; }
            if (now < _readyAt || now - _lookedAt < 0.5f) return;
            _lookedAt = now + 1000;   // until something changes
            var list = Waiting(g);
            var cur = list.Count > 0 ? list[0] : null;
            // stay with the goal the player is looking at, unless it is gone
            if (_current != null && list.Contains(_current)) cur = _current;
            if (cur != _current) _row = _current == null ? _row : 0;
            _current = cur;
            _progress = cur != null ? Mathf.Clamp01(cur.Progress(g)) : 0;
            Refresh();
            if (cur == null || _progress < 1) return;
            // reached: celebrate as soon as nothing covers the game
            if (_shell.ModalOpen || SetPiece.IsOpen || Lesson.Active) { _lookedAt = now; return; }
            Stamp(cur, now);
        }

        private static void Stamp(Goal goal, float now)
        {
            LessonStore.Mark(goal.Id);
            _row++;
            bool party = _row <= 3;
            _readyAt = now + (party ? 1.7f : 0.05f);
            _lookedAt = now;
            Changed?.Invoke();
            if (!party) { _current = null; return; }
            foreach (var v in Live())
                if (LessonTargets.Usable(v))
                {
                    // over the room, so the words of the card stay readable
                    var room = _shell.Content.Q("home-lab");
                    if (LessonTargets.Usable(room)) Reward.Pop(room, goal.Picture, goal.Words, Theme.Lime, 56, true);
                    else Reward.Pop(v, goal.Picture, goal.Words, Theme.Lime);
                    var sticker = v.Q("todo-pic");
                    if (sticker != null) Reward.Stamp(sticker);
                }
            if (_row == 1) Reward.Confetti();
            for (int i = 0; i < 4; i++) { int n = i * 2; _shell.Root.schedule.Execute(() => Sfx.Note(n)).StartingIn(90 * i); }
            Kit.Haptic(HapticKind.Stamp);
            _shell.Root.schedule.Execute(() => { if (_current == goal) { _current = null; _lookedAt = -10; } }).StartingIn(1500);
        }

        // ---------------------------------------------------------------- the card and the flag

        private static List<VisualElement> Live()
        {
            var list = new List<VisualElement>();
            for (int i = Views.Count - 1; i >= 0; i--)
            {
                VisualElement v;
                if (!Views[i].TryGetTarget(out v)) { Views.RemoveAt(i); continue; }
                if (v.panel != null) list.Add(v);
            }
            return list;
        }

        /// <summary>
        /// The to-do card for the Lab ("todo-card"). It fills the width it is given, refreshes itself, and hides itself when
        /// there is no goal, so it can be added once and forgotten.
        /// </summary>
        public static VisualElement BuildCard()
        {
            var card = Kit.Card(12);
            card.name = "todo-card";
            card.style.minHeight = 72;
            card.style.flexShrink = 0;
            Kit.Click(card, Go);
            card.userData = "";
            Views.Add(new WeakReference<VisualElement>(card));
            card.RegisterCallback<AttachToPanelEvent>(_ => { card.userData = ""; Fill(card); });
            card.RegisterCallback<GeometryChangedEvent>(e =>
            {
                if (e.newRect.width > 1 && e.newRect.width < 250 && card.Q("todo-words") != null) card.schedule.Execute(() => Narrow(card));
            });
            Fill(card);
            return card;
        }

        private static void Refresh() { foreach (var v in Live()) Fill(v); }

        private static void Fill(VisualElement card)
        {
            bool on = Any && Session.G != null;
            card.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (!on) return;
            bool folded = LessonStore.Has("todo.folded");
            string number = "";
            try { number = _current.Number(Session.G); } catch (Exception e) { Debug.LogException(e); }
            string sig = _current.Id + "|" + number + "|" + _progress.ToString("0.000") + "|" + folded + "|" + Layout.Generation;
            if (sig.Equals(card.userData)) return;
            bool same = card.userData is string && ((string)card.userData).StartsWith(_current.Id + "|", StringComparison.Ordinal);
            card.userData = sig;
            card.Clear();
            card.style.flexDirection = FlexDirection.Row;
            card.style.flexWrap = Wrap.NoWrap;
            card.style.alignItems = Align.Center;

            var pic = Kit.PicTile(_current.Picture, folded ? 40 : 56);
            pic.name = "todo-pic";
            card.Add(pic);
            if (folded)
            {
                card.Add(Kit.Spacer());
                var later = Kit.Button("Later", Later, Kit.BtnKind.Ghost, true);
                later.name = "todo-later";
                later.RegisterCallback<ClickEvent>(e => e.StopPropagation());
                card.Add(later);
            }
            else
            {
                var col = new VisualElement { name = "todo-words", pickingMode = PickingMode.Ignore };
                col.style.flexGrow = 1; col.style.flexShrink = 1; col.style.marginLeft = 10;
                var title = Kit.Display(_current.Words, Theme.Fs, Theme.Text, true);
                title.pickingMode = PickingMode.Ignore;
                col.Add(title);
                var row = Kit.Row(8);
                row.pickingMode = PickingMode.Ignore;
                row.style.marginTop = 4;
                var bar = new Kit.Bar(Theme.Lime, 14, Theme.Well);
                bar.style.flexGrow = 1; bar.style.flexShrink = 1;
                bar.SetValue(_progress);
                row.Add(bar);
                var n = Kit.Display(number, Theme.FsSmall, Theme.Text, true);
                n.style.whiteSpace = WhiteSpace.NoWrap;
                n.pickingMode = PickingMode.Ignore;
                row.Add(n);
                col.Add(row);
                card.Add(col);
            }
            var fold = new VisualElement();
            Kit.Click(fold, () =>
            {
                if (LessonStore.Has("todo.folded")) LessonStore.Forget("todo.folded"); else LessonStore.Mark("todo.folded");
                Refresh();
            });
            fold.style.minWidth = fold.style.minHeight = Theme.T.MinTarget;
            fold.style.alignItems = Align.Center;
            fold.style.justifyContent = Justify.Center;
            fold.style.flexShrink = 0;
            fold.Add(new FoldMark(folded));
            Kit.Tip(fold, () => folded ? "Open the goal" : "Fold the goal");
            fold.name = "todo-fold";
            fold.RegisterCallback<ClickEvent>(e => e.StopPropagation());
            card.Add(fold);
            if (!folded && card.layout.width < 250) Narrow(card);   // not laid out yet: the callback below does it
            if (!same) Tween.PopIn(card, 0.3f);
        }

        /// <summary>A chevron: down on a folded card (it opens), up on an open one (it folds).</summary>
        private sealed class FoldMark : Drawn
        {
            private readonly bool _down;
            public FoldMark(bool down)
            {
                _down = down;
                pickingMode = PickingMode.Ignore;
                style.width = style.height = 20;
                style.flexShrink = 0;
            }

            protected override void Draw(Painter2D p, Rect r)
            {
                float y = _down ? 0.35f : 0.65f;
                p.strokeColor = Theme.TextDim; p.lineWidth = 3; p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;
                p.BeginPath();
                p.MoveTo(new Vector2(r.x + r.width * 0.18f, r.y + r.height * y));
                p.LineTo(new Vector2(r.center.x, r.y + r.height * (1 - y)));
                p.LineTo(new Vector2(r.x + r.width * 0.82f, r.y + r.height * y));
                p.Stroke();
            }
        }

        /// <summary>A narrow card (big text): the picture and the fold button on one line, the words under them on the whole width.</summary>
        private static void Narrow(VisualElement card)
        {
            var words = card.Q("todo-words");
            if (words == null || card.style.flexWrap == Wrap.Wrap) return;
            card.style.flexWrap = Wrap.Wrap;
            words.style.width = Length.Percent(100);
            words.style.flexShrink = 0;
            words.style.marginLeft = 0;
            words.style.marginTop = 4;
            words.BringToFront();
            var fold = card.Q("todo-fold");
            if (fold != null) fold.style.marginLeft = StyleKeyword.Auto;
        }

        /// <summary>Tapped: to the place where the goal is reached, with a ring round it.</summary>
        private static void Go()
        {
            if (_current == null) return;
            if (_shell.Current != _current.Screen) _shell.Show(_current.Screen);
            if (_current.Ring != null) LessonUi.RingOnce(_shell, _current.Ring);
        }

        private static void Later()
        {
            if (_current == null) return;
            LessonStore.Mark("later." + _current.Id);
            _current = null;
            _lookedAt = -10;
            Changed?.Invoke();
        }

        // the 44 u flag beside the cash, on every screen but the Lab
        private static void Flag()
        {
            var slot = _shell.TodoSlot;
            if (slot == null) return;
            if (_flag == null || _flag.parent != slot)
            {
                _flag = new VisualElement { name = "todo-flag" };
                _flag.style.width = _flag.style.height = 44;
                _flag.style.alignItems = Align.Center; _flag.style.justifyContent = Justify.Center;
                Kit.Click(_flag, () => { if (_current == null) return; if (_shell.Current == _current.Screen && _current.Ring != null) Go(); else _shell.Show(ScreenId.Home); });
                Kit.Tip(_flag, () => _current == null ? "" : _current.Words + ": " + _current.Number(Session.G));
                slot.Clear();
                slot.Add(_flag);
            }
            bool on = Any && _shell.Current != ScreenId.Home;
            _flag.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (!on || Equals(_flag.userData, _current.Id)) return;
            _flag.userData = _current.Id;
            _flag.Clear();
            _flag.Add(Kit.Pic(_current.Picture, 32));
        }
    }
}
