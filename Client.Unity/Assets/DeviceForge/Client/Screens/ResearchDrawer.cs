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
    /// The drawer of one line (docs/DEPTH.md 3.4 and 7.2): the number of the player's own phone large on top, and under it the
    /// three things points can buy: Stronger, Leaner (Refine when both are full) and the next breakthrough, each with its
    /// number before and after. A tap on a price buys; a breakthrough asks "Who leads?". Opens as a sheet over any screen.
    /// </summary>
    public sealed class SpecDrawer
    {
        private readonly Shell _shell;
        private readonly LineId _line;
        private readonly bool _extras;
        private readonly Design _on;
        private readonly Action _changed;
        private readonly World _world;
        private VisualElement _sheet, _body;
        private Label _now, _bank;
        private VisualElement _bankPill;
        private string _shownNow = "";
        private double _shownRp = -1;
        private Vector2 _builtFor;
        private static float _lastBuy = -10;

        private static Game G { get { return Session.G; } }

        private SpecDrawer(Shell shell, LineId line, bool extras, Design on, Action changed)
        {
            _shell = shell; _line = line; _extras = extras; _on = on; _changed = changed;
            _world = World.Research;
        }

        // ---------------------------------------------------------------- the ways in

        [AppInit]
        private static void Init(Shell shell)
        {
            Flows.OpenLine = (s, line) => Open(s, line);
            Flows.OpenExtras = s => OpenExtras(s);
        }

        /// <summary>Opens the drawer of a line. on: the phone whose numbers are shown (null: the newest open one). changed runs after every purchase.</summary>
        public static void Open(Shell shell, LineId line, Design on = null, Action changed = null)
        {
            if (shell == null || G == null) return;
            new SpecDrawer(shell, line, false, on, changed).OpenSheet();
        }

        public static void OpenExtras(Shell shell, Design on = null, Action changed = null)
        {
            if (shell == null || G == null) return;
            new SpecDrawer(shell, LineId.Software, true, on, changed).OpenSheet();
        }

        /// <summary>The drawer that sells an Upgrade.Key: "step:Battery:0", "big:Chip", "extra:7".</summary>
        public static void OpenKey(Shell shell, string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            var parts = key.Split(':');
            LineId line;
            if (parts[0] == "extra") OpenExtras(shell);
            else if (parts.Length > 1 && Enum.TryParse(parts[1], out line)) Open(shell, line);
        }

        // ---------------------------------------------------------------- the sheet

        private Design Phone { get { return _on != null && !_on.Locked ? _on : ResearchModel.Phone(G); } }

        private void OpenSheet()
        {
            using (Theme.Use(_world))
            {
                _body = new VisualElement();
                _body.name = "drawer-" + (_extras ? "Extras" : _line.ToString());
                Fill();
                _sheet = _shell.OpenSheet(_extras ? "Extras" : Lines.Line(_line).Name, _body, 980);
                // built again when the sheet gets another size (the UI size, a turned phone)
                _body.RegisterCallback<GeometryChangedEvent>(e =>
                {
                    if (_builtFor == Vector2.zero) { _builtFor = Layout.Safe.size; return; }
                    if ((Layout.Safe.size - _builtFor).sqrMagnitude < 1) return;
                    _builtFor = Layout.Safe.size;
                    _body.schedule.Execute(Refresh);
                });
            }
            Sfx.Whoosh();
            if (!Lesson.Active) Intro.Show("i_lean");
        }

        private void Close() { if (_sheet != null) _shell.CloseModal(_sheet); _sheet = null; }

        private void Refresh()
        {
            if (_body == null || _body.panel == null || G == null) return;
            using (Theme.Use(_world)) Fill();
        }

        private void Fill()
        {
            _body.Clear();
            var on = Phone;
            _body.Add(Head(on));
            if (_extras) FillExtras(on); else FillLine(on);
        }

        private VisualElement Head(Design on)
        {
            var t = Theme.T;
            float pic = Layout.Compact ? (Layout.Safe.height < 370 ? 48 : 64) : 112;
            var row = TeamKit.Row();
            row.style.height = pic;
            row.style.flexShrink = 0;
            string key = _extras ? "icons/line_extras" : ResearchModel.LinePicture(G, _line);
            row.Add(Kit.PicTile(key, pic, _extras ? ArtKeys.Extras : ResearchModel.LineColor(_line)));
            var words = new VisualElement();
            words.style.marginLeft = t.Gap + 2;
            words.style.flexShrink = 1;
            words.style.minWidth = 0;
            string now, small;
            if (_extras) { now = 3 + G.S.Tech.Extras.Count + " of " + (3 + Lines.Extras.Length); small = "small things that add up"; }
            else
            {
                int best = G.BestGen(_line);
                var g = Lines.Gen(_line, best);
                now = NowOf(on, best);
                small = g == null ? "Not invented yet" : g.Name + (on != null ? " in " + on.Name : "");
            }
            _now = Kit.Display(now, Theme.FsHuge, Theme.Text, true);
            _now.style.fontSize = Layout.Compact ? 28 : 44;
            _now.style.whiteSpace = WhiteSpace.NoWrap;
            words.Add(_now);
            var sub = Kit.Dim(small, Theme.FsSmall);
            sub.style.whiteSpace = WhiteSpace.NoWrap;
            words.Add(sub);
            row.Add(words);
            if (_shownNow.Length > 0 && _shownNow != now) { ResearchModel.Roll(_now, _shownNow, now); Tween.Pulse(_now, 0.12f, 0.4f); }
            _shownNow = now;
            row.Add(Kit.Spacer());

            if (!_extras)
            {
                int stars = G.MasteryLevel(_line);
                if (stars > 0)
                {
                    var m = new Kit.StatPill("icons/fx_skill", stars + "/5", () => "Practice: you have built many of these. " + 2 * stars + "% cheaper and " + 15 * stars + "% fewer faults.", true);
                    m.style.minHeight = t.MinTarget;
                    m.style.marginRight = t.Gap;
                    row.Add(m);
                }
            }
            _bankPill = TeamKit.Row();
            _bankPill.name = "drawer-rp";
            _bankPill.style.backgroundColor = Theme.Well;
            Kit.Radius(_bankPill, 12);
            _bankPill.style.minHeight = t.MinTarget;
            _bankPill.style.paddingLeft = 8; _bankPill.style.paddingRight = 12;
            _bankPill.Add(Kit.Pic("icons/rp", 28));
            var two = new VisualElement();
            two.style.marginLeft = 6;
            _bank = Kit.Display(Math.Floor(G.Rp + 1e-9).ToString("0"), Theme.FsBig, Theme.Text, true);
            two.Add(_bank);
            two.Add(Kit.Dim(TeamKit.Signed(G.RpPerWeek()) + " / wk", Theme.FsTiny));
            _bankPill.Add(two);
            if (_shownRp >= 0 && Math.Abs(_shownRp - G.Rp) > 0.5) Tween.Count(_bank, _shownRp, Math.Floor(G.Rp + 1e-9), v => v.ToString("0"), _bank);
            _shownRp = Math.Floor(G.Rp + 1e-9);
            row.Add(_bankPill);
            return row;
        }

        /// <summary>The number on the phone when it carries the newest generation, else the line's own.</summary>
        private string NowOf(Design on, int best)
        {
            if (best < 1) return ResearchModel.Month(Lines.Gen(_line, 1).Week);
            if (on != null)
            {
                string s = G.SpecSheet(on, null)[(int)_line].Now;
                if (s.Length > 0) return s;
            }
            return Lines.Number(_line, best, G.S.Tech.Strong[Game.TechKey(_line, best)]);
        }

        // ---------------------------------------------------------------- Stronger, Leaner, Refine, Breakthrough

        private void FillLine(Design on)
        {
            var t = Theme.T;
            int best = G.BestGen(_line);
            int key = Game.TechKey(_line, Math.Max(1, best));
            Upgrade strong = null, lean = null, refine = null, big = null;
            foreach (var u in G.Upgrades(_line, on))
            {
                if (u.Big) big = u;
                else if (u.Kind == StepKind.Stronger) strong = u;
                else if (u.Kind == StepKind.Leaner) lean = u;
                else refine = u;
            }
            var row = TeamKit.Row();
            row.style.alignItems = Align.Stretch;
            row.style.marginTop = t.Gap;
            float room = Layout.Compact ? Layout.Safe.height - t.SheetHeader - 2 * t.Pad - (Layout.Safe.height < 370 ? 48 : 64) - t.Gap - 2 : 260;
            row.style.minHeight = Mathf.Clamp(room, 150, 300);

            // one amber button: the breakthrough when it can start, else the cheapest that can be bought
            bool bigFirst = big != null && big.CanBuy;
            Upgrade amber = bigFirst ? big : null;
            if (amber == null) foreach (var u in new[] { strong, lean, refine }) if (u != null && u.CanBuy && (amber == null || u.Rp < amber.Rp)) amber = u;

            int sOwn = best > 0 ? G.S.Tech.Strong[key] : 0, lOwn = best > 0 ? G.S.Tech.Lean[key] : 0, rOwn = best > 0 ? G.S.Tech.Refine[key] : 0;
            if (best > 0)
            {
                if (strong == null && lean == null) Add(row, DoneCard(), 0.55f);
                else
                {
                    Add(row, strong != null ? StepCard(strong, sOwn, 2, strong == amber) : FullCard("icons/step_strong", "Stronger"), 1);
                    Add(row, lean != null ? StepCard(lean, lOwn, 2, lean == amber) : FullCard("icons/step_lean", "Leaner"), 1);
                }
                if (refine != null) Add(row, StepCard(refine, rOwn, 4, refine == amber), 1);
            }
            var work = ResearchModel.ProjectOn(G, _line);
            Add(row, work != null ? WorkCard(work) : big != null ? BigCard(big, big == amber) : LastCard(), best > 0 ? 1.35f : 1);
            _body.Add(row);
        }

        private static void Add(VisualElement row, VisualElement card, float grow)
        {
            card.style.flexGrow = grow; card.style.flexShrink = 1; card.style.flexBasis = 0;
            card.style.minWidth = 0;
            card.style.marginLeft = row.childCount == 0 ? 0 : Theme.T.Gap;
            row.Add(card);
        }

        private static VisualElement Card()
        {
            var c = Kit.Card();
            Kit.Pad(c, Mathf.Max(6, Theme.T.CardPad - 5));
            Kit.Radius(c, Theme.T.Radius);
            return c;
        }

        private static readonly string[] StepNames = { "strong", "lean", "refine" };

        private VisualElement StepCard(Upgrade u, int owned, int most, bool amber)
        {
            string kind = StepNames[(int)u.Kind];
            var c = Card();
            c.name = "card-" + kind;
            c.Add(Title("icons/step_" + kind, u.Title, owned, most, u.Kind == StepKind.Stronger ? Theme.Lime : u.Kind == StepKind.Leaner ? Theme.Blue : Theme.Violet, u.CanBuy ? null : u));
            string before = u.Before, after = u.After;
            if (after.Length == 0 || before == after) { var own = G.Small(u.Line, u.Kind, null); if (own != null) { before = own.Before; after = own.After; } }
            c.Add(Change(before, after, 1));
            if (u.Kind == StepKind.Leaner)
            {
                var say = Kit.Dim(Lines.Line(_line).LeanerText, Theme.FsTiny);
                say.style.unityTextAlign = TextAnchor.MiddleCenter;
                c.Add(say);
            }
            c.Add(Chips(u));
            c.Add(Kit.Spacer());
            c.Add(Buy(u, "step-" + kind, amber, 0, v => BuyStep(u, v)));
            return c;
        }

        private VisualElement BigCard(Upgrade u, bool amber)
        {
            var g = Lines.Gen(_line, G.BestGen(_line) + 1);
            bool ahead = u.OpensWeek > G.S.Week;
            var c = Card();
            c.name = "card-big";
            if (u.CanBuy) Kit.Border(c, Theme.Amber, 3);
            var top = TeamKit.Row();
            float pic = Layout.Compact ? 56 : 88;
            var tile = Kit.PicTile(g.Picture, pic, ResearchModel.LineColor(_line));
            if (ahead) tile.style.opacity = 0.45f;
            top.Add(tile);
            var words = new VisualElement();
            words.style.marginLeft = 8;
            words.style.flexShrink = 1; words.style.flexGrow = 1; words.style.minWidth = 0;
            var line = TeamKit.Row();
            var n = Kit.Display(g.Name, Theme.Fs, Theme.Text, true);
            n.style.flexShrink = 1;
            line.Add(n);
            line.Add(Kit.Spacer());
            if (!u.CanBuy) line.Add(Pin(u, "drawer-pin"));
            else line.Add(Kit.Pic("icons/state_new", 26));
            words.Add(line);
            string news = g.News.Length > 0 ? g.News : G.BestGen(_line) == 0 ? "" : "The next step";
            if (news.Length > 0) words.Add(Kit.Dim(char.ToUpperInvariant(news[0]) + news.Substring(1), Theme.FsTiny));
            top.Add(words);
            c.Add(top);
            c.Add(Change(u.Before, u.After.Length > 0 ? u.After : g.Number, 1.15f));
            var chips = Chips(u);
            if (u.Replaces > 0)
            {
                var r = Kit.Chip("icons/step_strong", "replaces " + u.Replaces + " small", Theme.Warn);
                r.style.marginRight = 4; r.style.marginTop = 3;
                chips.Insert(0, r);
            }
            c.Add(chips);
            c.Add(Kit.Spacer());
            if (ahead)
            {
                var gate = Kit.Chip("icons/calendar", ResearchModel.Month(u.OpensWeek) + "  ·  " + ResearchModel.Weeks(u.OpensWeek - G.S.Week));
                gate.name = "big-gate";
                gate.style.alignSelf = Align.Center;
                gate.style.height = 34;
                c.Add(gate);
                return c;
            }
            c.Add(Buy(u, "big-start", amber, u.Cash, v =>
            {
                if (!u.CanBuy) { Refuse(u, v); return; }
                LeadSheet.Open(_shell, _line, () => { _changed?.Invoke(); Close(); });
            }));
            return c;
        }

        /// <summary>The line's breakthrough is being invented: who works on it and how long.</summary>
        private VisualElement WorkCard(Project p)
        {
            var g = Lines.Gen((LineId)p.Line, p.Gen);
            var c = Card();
            c.name = "card-big";
            var top = TeamKit.Row();
            top.Add(Kit.PicTile(g.Picture, Layout.Compact ? 56 : 88, ResearchModel.LineColor(_line)));
            var n = Kit.Display(g.Name, Theme.Fs, Theme.Text, true);
            n.style.marginLeft = 8; n.style.flexShrink = 1;
            top.Add(n);
            c.Add(top);
            var faces = TeamKit.Row(Justify.Center);
            faces.style.marginTop = 6;
            foreach (int id in p.People) { var who = G.PersonById(id); if (who != null) { var f = TeamKit.Face(who, 44); f.style.marginRight = 6; faces.Add(f); } }
            c.Add(faces);
            var bar = new Kit.PicProgress("icons/job_big", Theme.Violet, ResearchModel.Weeks(G.WeeksLeft(p)));
            bar.Set(ResearchModel.Share(p));
            bar.style.marginTop = 6;
            c.Add(bar);
            c.Add(Kit.Spacer());
            int id2 = p.Id;
            var b = Kit.ActionButton("Team", "icons/nav_company", () => ProjectSheet.Open(_shell, id2, Refresh));
            b.name = "project-open";
            c.Add(b);
            return c;
        }

        private VisualElement LastCard()
        {
            var c = Card();
            c.style.alignItems = Align.Center;
            c.style.justifyContent = Justify.Center;
            c.Add(Kit.Pic("icons/state_ok", 40));
            c.Add(Centre("Nothing newer exists"));
            return c;
        }

        private static VisualElement FullCard(string icon, string words)
        {
            var c = Card();
            c.style.alignItems = Align.Center;
            c.Add(Title(icon, words, 2, 2, words == "Stronger" ? Theme.Lime : Theme.Blue, null));
            c.Add(Kit.Spacer());
            c.Add(Kit.Pic("icons/state_ok", 40));
            c.Add(Centre("Both bought"));
            c.Add(Kit.Spacer());
            return c;
        }

        /// <summary>All four small ones are bought: one narrow card for both kinds.</summary>
        private static VisualElement DoneCard()
        {
            var c = Card();
            c.style.alignItems = Align.Center;
            c.style.justifyContent = Justify.Center;
            c.Add(Kit.Pic("icons/step_strong", 34));
            c.Add(Kit.Pic("icons/step_lean", 34));
            c.Add(Kit.Pic("icons/state_ok", 34));
            c.Add(Centre("All four"));
            return c;
        }

        private static Label Centre(string s)
        {
            var l = Kit.Display(s, Theme.FsSmall, Theme.Text, true);
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
            l.style.marginTop = 4;
            return l;
        }

        private static VisualElement Title(string icon, string words, int owned, int most, Color color, Upgrade pin)
        {
            var row = TeamKit.Row();
            row.style.alignSelf = Align.Stretch;
            row.style.minHeight = 30;
            row.Add(Kit.Pic(icon, 28));
            var l = Kit.Display(words, Theme.Fs, Theme.Text, true);
            l.style.marginLeft = 5;
            l.style.flexShrink = 1;
            row.Add(l);
            row.Add(Kit.Spacer());
            var well = TeamKit.Row();
            well.style.backgroundColor = Theme.Well;
            Kit.Radius(well, 9);
            well.style.paddingLeft = 5; well.style.paddingRight = 2;
            well.style.height = 20;
            for (int i = 0; i < most; i++)
            {
                var p = new VisualElement();
                p.style.width = p.style.height = 11;
                p.style.marginRight = 3;
                Kit.Radius(p, 6);
                Kit.Border(p, i < owned ? color : Theme.TextDim, 1.5f);
                if (i < owned) p.style.backgroundColor = color;
                well.Add(p);
            }
            row.Add(well);
            if (pin != null) row.Add(Pin(pin, "pin-" + StepNames[(int)pin.Kind]));
            return row;
        }

        /// <summary>Keeps a goal in the ring of the point tile; a second tap lets it go.</summary>
        private static VisualElement Pin(Upgrade u, string name)
        {
            bool on = G.S.People.Pin == u.Key;
            var hit = Kit.MinHit(new VisualElement());
            hit.name = name;
            hit.style.alignItems = Align.Center;
            hit.style.justifyContent = Justify.Center;
            hit.style.flexShrink = 0;
            hit.style.marginTop = hit.style.marginBottom = -8;
            hit.style.marginRight = -6;
            Kit.Radius(hit, 12);
            var p = Kit.Pic("icons/pin", 26);
            p.style.opacity = on ? 1 : 0.45f;
            if (on) hit.style.backgroundColor = Theme.Well;
            hit.Add(p);
            string key = u.Key;
            Kit.Click(hit, () =>
            {
                bool now = G.S.People.Pin == key;
                G.PinGoal(now ? "" : key);
                p.style.opacity = now ? 0.45f : 1;
                hit.style.backgroundColor = now ? Color.clear : Theme.Well;
                Tween.Pulse(p, 0.3f, 0.3f);
                Session.Changed();
            });
            return hit;
        }

        /// <summary>"8.6 h → 9.0 h" on a dark well.</summary>
        private static VisualElement Change(string before, string after, float scale)
        {
            var well = TeamKit.Row(Justify.Center);
            well.style.backgroundColor = Theme.Well;
            Kit.Radius(well, 10);
            well.style.marginTop = 5;
            well.style.paddingLeft = well.style.paddingRight = 6;
            well.style.minHeight = 30;
            well.style.flexWrap = Wrap.Wrap;
            bool two = !string.IsNullOrEmpty(before) && before != after;
            int size = Mathf.RoundToInt((Layout.Compact ? 15 : 22) * scale);
            if (two)
            {
                var a = Kit.Display(before, Theme.Fs, Theme.TextDim);
                a.style.fontSize = size - 1;
                a.style.whiteSpace = WhiteSpace.NoWrap;
                well.Add(a);
                var arrow = new Icon(IconKind.Arrow, 18, Theme.Lime);
                arrow.style.marginLeft = arrow.style.marginRight = 5;
                well.Add(arrow);
            }
            var b = Kit.Display(after, Theme.Fs, two ? Theme.Lime : Theme.Text, true);
            b.style.fontSize = size;
            b.style.whiteSpace = two ? WhiteSpace.NoWrap : WhiteSpace.Normal;
            b.style.unityTextAlign = TextAnchor.MiddleCenter;
            well.Add(b);
            return well;
        }

        /// <summary>What else it does to the phone: cost, heat, hours, stars. Only what really moves, at most three.</summary>
        private static VisualElement Chips(Upgrade u)
        {
            var row = TeamKit.Row(Justify.Center);
            row.style.flexWrap = Wrap.Wrap;
            int n = 0;
            Action<string, string, bool> add = (pic, text, good) =>
            {
                if (n++ >= 3) return;
                var c = Kit.Chip(pic, text, good ? Theme.Lime : Theme.Warn);
                c.style.marginRight = 4; c.style.marginTop = 3;
                row.Add(c);
            };
            bool hours = u.Line == LineId.Battery || u.Extra >= 0 ? u.Extra >= 0 : true;
            if (Math.Abs(u.DStars) >= 0.05) add("icons/star", Kit.Signed(u.DStars, "0.0"), u.DStars > 0);
            if (Math.Abs(u.DCost) >= 0.005) add("icons/stat_cost", (u.DCost > 0 ? "+$" : "−$") + Math.Abs(u.DCost).ToString(Math.Abs(u.DCost) < 5 ? "0.00" : "0.0", System.Globalization.CultureInfo.InvariantCulture), u.DCost < 0);
            if (hours && Math.Abs(u.DHours) >= 0.05) add("icons/axis_stamina", Kit.Signed(u.DHours, "0.0") + " h", u.DHours > 0);
            if (Math.Abs(u.DHeat) >= 0.005) add("icons/stat_heat", Kit.Signed(u.DHeat, "0.00") + " W", u.DHeat < 0);
            return row;
        }

        /// <summary>
        /// The price as a button. When it cannot be bought yet it stays a button that says why, and shows how long the points
        /// still take, so nothing on the card is dead.
        /// </summary>
        private VisualElement Buy(Upgrade u, string name, bool amber, double cash, Action<VisualElement> act)
        {
            var box = new VisualElement();
            box.style.flexShrink = 0;
            box.style.marginTop = 6;
            Button b = null;
            b = Kit.Button("", () => act(b), amber ? Kit.BtnKind.Primary : Kit.BtnKind.Normal);
            b.name = name;
            b.style.flexGrow = 1;
            b.Add(Kit.Pic("icons/rp", 24));
            b.Add(PriceText(ResearchModel.Points(u.Rp)));
            if (cash > 0)
            {
                var coin = Kit.Pic("icons/cash", 22);
                coin.style.marginLeft = 12;
                b.Add(coin);
                b.Add(PriceText(ResearchModel.CompactMoney(cash)));
            }
            if (!u.CanBuy)
            {
                b.style.opacity = 0.6f;
                string wait = G.Rp + 1e-9 < u.Rp ? (u.WeeksAway >= 999 ? "" : Math.Ceiling(u.WeeksAway).ToString("0") + " wk") : null;
                if (wait != null)
                {
                    var w = Kit.Pic("icons/stat_time", 20);
                    w.style.marginLeft = 12;
                    b.Add(w);
                    b.Add(PriceText(wait));
                }
                else { var w = Kit.Pic("icons/state_lock", 20); w.style.marginLeft = 12; b.Add(w); }
            }
            box.Add(b);
            return box;
        }

        private static Label PriceText(string s)
        {
            var l = Kit.Display(s, Theme.Fs, null, true);
            l.style.color = StyleKeyword.Null;   // the button's own
            l.style.fontSize = Layout.Compact ? 16 : 18;
            l.style.marginLeft = 4;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.pickingMode = PickingMode.Ignore;
            return l;
        }

        private void Refuse(Upgrade u, VisualElement at)
        {
            Sfx.Error();
            Kit.Haptic(HapticKind.Refuse);
            Tween.Shake(at);
            string why = u.Why;
            if (u.Big && why == "Your team is busy inventing") why = "Only " + G.ProjectCap + " at once in your " + G.Facility.Name.ToLowerInvariant();
            Reward.Pop(at, G.Rp + 1e-9 < u.Rp ? "icons/rp" : "icons/state_lock", why, Theme.Warn, 28);
        }

        private void BuyStep(Upgrade u, VisualElement at)
        {
            // the second half of a double tap must not buy the next one
            if (Time.unscaledTime - _lastBuy < 0.3f) return;
            string err;
            if (!u.CanBuy || !G.BuyStep(u.Line, u.Kind, out err)) { Refuse(u, at); return; }
            Bought(u, u.Kind == StepKind.Stronger ? "Stronger!" : u.Kind == StepKind.Leaner ? "Leaner!" : "Finer!", "icons/step_" + StepNames[(int)u.Kind]);
        }

        private void Bought(Upgrade u, string words, string icon)
        {
            _lastBuy = Time.unscaledTime;
            Refresh();
            // the price flies out of the bank into the number it changes
            var to = _now;
            Reward.Fly("icons/rp", _bankPill, to, Mathf.Clamp((int)(u.Rp / 8), 3, 8));
            _body.schedule.Execute(() => { if (to.panel != null) Reward.Pop(to, icon, words, Theme.Lime, 32, true); }).StartingIn(420);
            Kit.Haptic(HapticKind.Stamp);
            Session.Changed();
            _changed?.Invoke();
        }

        // ---------------------------------------------------------------- extras

        private void FillExtras(Design on)
        {
            var t = Theme.T;
            var own = G.S.Tech.Extras;
            var have = TeamKit.Row();
            have.style.flexWrap = Wrap.Wrap;
            have.style.marginTop = t.Gap;
            foreach (var k in new[] { "parts/audio", "parts/vibration", "parts/ir" }) have.Add(Owned(k));
            foreach (int id in own) have.Add(Owned(ResearchModel.ExtraPicture(id)));
            _body.Add(have);

            var offers = G.ExtraOffers(on);
            Upgrade amber = null;
            foreach (var u in offers) if (u.CanBuy && (amber == null || u.Rp < amber.Rp)) amber = u;
            var grid = TeamKit.Row();
            grid.style.alignItems = Align.Stretch;
            grid.style.flexWrap = Wrap.Wrap;
            grid.style.marginTop = t.GapS;
            int ahead = 0;
            foreach (var u in offers)
            {
                if (u.OpensWeek > G.S.Week && ++ahead > 3) break;   // the map shows the rest
                var c = ExtraCard(u, u == amber);
                c.style.width = Length.Percent(Layout.Compact || Layout.Regular ? 32 : 24);
                c.style.marginRight = Length.Percent(1);
                c.style.marginTop = t.GapS + 2;
                grid.Add(c);
            }
            if (offers.Count == 0) grid.Add(LastCard());
            _body.Add(grid);
        }

        private static VisualElement Owned(string key)
        {
            var p = Kit.PicTile(key, 40, ArtKeys.Extras);
            p.style.marginRight = 6; p.style.marginBottom = 4;
            return p;
        }

        private VisualElement ExtraCard(Upgrade u, bool amber)
        {
            var x = Lines.Extra(u.Extra);
            bool ahead = u.OpensWeek > G.S.Week;
            var c = Card();
            var top = TeamKit.Row();
            var tile = Kit.PicTile(ResearchModel.ExtraPicture(u.Extra), 52, ArtKeys.Extras);
            if (ahead) tile.style.opacity = 0.45f;
            top.Add(tile);
            var words = new VisualElement();
            words.style.marginLeft = 7;
            words.style.flexShrink = 1; words.style.minWidth = 0; words.style.flexGrow = 1;
            var n = Kit.Display(x.Name, Theme.Fs, Theme.Text, true);
            words.Add(n);
            var chips = TeamKit.Row();
            chips.Add(Kit.Chip("icons/stat_space", x.Cells.ToString()));
            var cost = Kit.Chip("icons/stat_cost", "$" + x.Cost.ToString("0"));
            cost.style.marginLeft = 4;
            chips.Add(cost);
            words.Add(chips);
            top.Add(words);
            if (!u.CanBuy && !ahead) top.Add(Pin(u, "pin-extra-" + u.Extra));
            c.Add(top);
            var say = Kit.Dim(x.Effect, Theme.FsTiny);
            say.style.marginTop = 4;
            c.Add(say);
            c.Add(Kit.Spacer());
            if (ahead)
            {
                var gate = Kit.Chip("icons/calendar", ResearchModel.Month(u.OpensWeek));
                gate.style.alignSelf = Align.Center;
                gate.style.marginTop = 6;
                c.Add(gate);
                return c;
            }
            c.Add(Buy(u, "extra-" + u.Extra, amber, 0, v =>
            {
                if (Time.unscaledTime - _lastBuy < 0.3f) return;
                string err;
                if (!u.CanBuy || !G.BuyExtra(u.Extra, out err)) { Refuse(u, v); return; }
                Bought(u, x.Name + "!", ResearchModel.ExtraPicture(u.Extra));
            }));
            return c;
        }
    }
}
