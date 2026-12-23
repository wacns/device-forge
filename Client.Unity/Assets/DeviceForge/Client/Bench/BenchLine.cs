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
    /// One line of the spec sheet (docs/DEPTH.md 3.3, 3.4), opened from its row: the number large, the newest generation one tap
    /// away, every owned generation to choose from (old and cheap, or new and hot), and the small upgrades, bought right here with
    /// their before and after on this very phone. A breakthrough needs people, so it goes on to Research's drawer.
    /// The Extras have a sheet of the same kind: on, off, and learn more.
    /// </summary>
    public sealed partial class BenchScreen
    {
        // ================================================================ on to Research

        /// <summary>Research's drawer of a line, over the bench: a breakthrough needs somebody to lead it.</summary>
        private void OpenDrawer(LineId line) { if (Flows.OpenLine != null) Flows.OpenLine(Shell, line); else Shell.Show(ScreenId.Research); }

        private void LearnExtras() { if (Flows.OpenExtras != null) Flows.OpenExtras(Shell); else Shell.Show(ScreenId.Research); }

        // ================================================================ a line

        private void OpenLineSheet(LineId line)
        {
            if (_d == null || _s == null || _peeking) return;
            var body = new VisualElement { name = "gen-sheet" };
            VisualElement card = null;
            Action fill = null;
            string rolled = null;   // the number before the last purchase: it rolls on from there
            fill = () => { body.Clear(); FillLine(body, line, rolled, was => { rolled = was; fill(); rolled = null; }, () => Shell.CloseModal(card)); };
            fill();
            card = Shell.OpenSheet(Lines.Line(line).Name, body, 760, true);
            Shell.OnResize(card, () => { if (_d != null && _s != null) fill(); });
        }

        private void FillLine(VisualElement body, LineId line, string from, Action<string> again, Action close)
        {
            int cur = Game.UsedGen(_d, line), best = G.BestGen(line);
            string number = cur > 0 ? Game.PhoneNumber(line, _d, _s.B) : "none yet";

            // ---- the number, and what this line costs the phone
            var top = Line();
            var tile = Kit.PicTile(BenchArt.LineKey(line, cur > 0 ? cur : best), Layout.Compact ? 72 : 96, BenchArt.LineAccent(line));
            tile.style.marginRight = 10;
            top.Add(tile);
            var mid = new VisualElement();
            mid.style.flexGrow = 1; mid.style.flexShrink = 1; mid.style.flexBasis = 0; mid.style.minWidth = 0;
            var big = Kit.Display(number, Theme.FsTitle, Theme.Text, true);
            big.name = "gen-number";
            Ellipsis(big);
            mid.Add(big);
            if (from != null && from != number)
            {
                big.style.color = Theme.Lime;
                if (!Tween.ReduceMotion) Tween.To(0.5f, k => big.text = BenchWords.Roll(from, number, k), Tween.OutCubic, () => big.text = number, 0, big);
            }
            var facts = Wrapped();
            facts.style.marginTop = 2;
            var b = _s.B;
            int l = (int)line;
            if (b.LineCost[l] > 0.005) facts.Add(Small("icons/stat_cost", "$" + (b.LineCost[l] * Defs.ContractMarkup).ToString(b.LineCost[l] < 5 ? "0.00" : "0.0")));
            if (b.LineHeat[l] > 0.005) facts.Add(Small("icons/stat_heat", b.LineHeat[l].ToString("0.00") + " W"));
            if (line == LineId.Battery) facts.Add(Small("parts/cell_tile", b.BatteryCells + " cells"));
            else if (b.LineDraw[l] > 0.0005 && _s.B.Draw > 0) facts.Add(Small("icons/axis_stamina", (100 * b.LineDraw[l] / b.Draw).ToString("0") + "%"));
            if (line == LineId.Body || line == LineId.Battery) facts.Add(Small("icons/stat_weight", b.Mass.ToString("0") + " g"));
            mid.Add(facts);
            top.Add(mid);
            if (!_locked)
            {
                var points = new Kit.StatPill("icons/rp", G.Rp.ToString("0"), () => "Your research points.", true) { name = "line-points" };
                points.style.minHeight = 44;
                points.style.flexShrink = 0;
                top.Add(points);
            }
            body.Add(top);

            if (_locked)
            {
                var stay = Kit.Text("A built phone stays as it is. Copy it to make a better one.", Theme.Fs, Theme.TextDim);
                stay.style.marginTop = 12; stay.style.marginBottom = 8;
                body.Add(stay);
                var copy = Kit.ActionButton("Copy it", "icons/act_copy", () => { close(); Duplicate(); }, Kit.BtnKind.Primary);
                copy.name = "gen-copy";
                copy.style.alignSelf = Align.FlexStart;
                body.Add(copy);
                return;
            }

            // ---- the newest one, in one tap
            if (cur < best)
            {
                bool first = line == LineId.Camera && cur == 0;
                var next = _d.Clone();
                string after = "";
                string error;
                if (first) { if (Bench.FitPart(next, G.Tech(), PartKind.Camera)) after = Game.PhoneNumber(line, next, G.Evaluate(next)); else after = Lines.Number(line, best, 0); }
                else if (G.SetGen(next, line, best, out error)) after = line == LineId.Body ? "down to " + Lines.Number(line, best, G.S.Tech.Strong[Game.TechKey(line, best)]) : Game.PhoneNumber(line, next, G.Evaluate(next));
                var go = Line();
                go.style.marginTop = 10;
                go.style.backgroundColor = Theme.Well;
                go.style.paddingLeft = go.style.paddingRight = 8;
                go.style.paddingTop = go.style.paddingBottom = 6;
                Kit.Radius(go, Theme.T.RadiusCtl);
                go.Add(Kit.Pic(BenchArt.LineKey(line, best), 44));
                var words = new VisualElement();
                words.style.flexGrow = 1; words.style.flexShrink = 1; words.style.flexBasis = 0; words.style.minWidth = 0;
                words.style.marginLeft = 8;
                var nm = Kit.Display(Lines.Gen(line, best).Name, Theme.Fs, Theme.Text, true);
                Ellipsis(nm);
                words.Add(nm);
                words.Add(FromTo(first || line == LineId.Body ? "" : number, after, Theme.FsSmall));
                go.Add(words);
                var put = Kit.ActionButton("Put it in", null, () => { close(); if (first) PutIn(PartKind.Camera); else PutBestIn(line, _tab == TabSpecs ? SpecRowOf(line) : _board); }, Kit.BtnKind.Primary);
                put.name = "gen-next";
                put.style.flexShrink = 0;
                go.Add(put);
                body.Add(go);
            }

            // ---- the small upgrades and the breakthrough
            var steps = Line(Align.Stretch);
            steps.name = "gen-steps";
            steps.style.marginTop = 10;
            foreach (var u in G.Upgrades(line, _d))
            {
                var up = u;
                var c = UpgradeCard(up, () =>
                {
                    if (up.Big) { close(); OpenDrawer(line); return; }
                    string error;
                    string was = cur > 0 ? Game.PhoneNumber(line, _d, _s.B) : "";
                    if (!up.CanBuy || !G.BuyStep(line, up.Kind, out error)) { Sfx.Error(); Shell.Toast(Words.Short(up.Why.Length > 0 ? up.Why : "Not possible now", 7), Theme.Warn, "icons/rp"); return; }
                    Sfx.Place();
                    Kit.Haptic();
                    Session.Changed();   // every open phone has it now: the bench reads its numbers again
                    again(was);
                    Shell.SpendRp(body.Q("gen-number") ?? body, up.Rp);
                });
                if (steps.childCount > 0) c.style.marginLeft = 8;
                steps.Add(c);
            }
            if (steps.childCount > 0) body.Add(steps);

            // ---- what belongs to this line only
            var own = Line();
            own.style.flexWrap = Wrap.Wrap;
            own.style.marginTop = 8;
            if (line == LineId.Screen)
            {
                own.Add(Kit.Pic("parts/size_screen", 44));
                var st = new Kit.Stepper((float)_d.Diagonal, (float)Defs.MinDiagonal, (float)Math.Max(Defs.MinDiagonal + 0.1, Math.Max(Bench.MaxDiagonal(_d, _d.DisplayTier), _d.Diagonal)), 0.1f, v => v.ToString("0.0") + "\"",
                    v => { Edit("screen size", () => _d.Diagonal = Math.Round(v * 10) / 10.0); big.text = Game.PhoneNumber(line, _d, _s.B); }) { name = "screen-size" };
                st.style.marginLeft = 6;
                own.Add(st);
                own.Add(Kit.Why(DiagWhy));
            }
            else if (line == LineId.Chip && cur > 0)
            {
                // slow and cool, or fast and hot
                own.Add(Kit.Pic("parts/clock_slow", 44));
                var st = new Kit.Stepper((float)(_d.Clock * 100), (float)(Defs.MinClock * 100), (float)(Defs.MaxClock * 100), 5, v => v.ToString("0") + "%",
                    v => { Edit("chip speed", () => _d.Clock = Math.Round(v) / 100.0); FillHeat(facts, l); }) { name = "chip-speed" };
                st.style.marginLeft = 6; st.style.marginRight = 6;
                own.Add(st);
                own.Add(Kit.Pic("parts/clock_fast", 44));
                own.Add(Kit.Why("How fast the chip runs. Faster scores more, but the heat grows with the square of the speed and it uses more battery."));
            }
            else if (line == LineId.Battery) own.Add(Named("gen-move", Kit.ActionButton("Move it", "parts/cell_tile", () => { close(); if (!_board.BatteryTool) _board.ToggleBatteryTool(); RefreshBinOnly(); })));
            else if ((line == LineId.Memory || line == LineId.Storage) && cur >= 2)
            {
                var k = line == LineId.Memory ? PartKind.Memory : PartKind.Storage;
                bool on = Bench.Has(_d, k);
                own.Add(Named("fit-" + BenchModel.PartId[(int)k], Kit.ActionButton(on ? "Take second chip out" : "Put a second chip in", on ? "icons/act_remove" : BenchArt.LineKey(line, cur), () =>
                {
                    if (on) TakeOut(k); else PutIn(k);
                    again(number);
                })));
            }
            else if (line == LineId.Camera && cur > 0) own.Add(Named("gen-out", Kit.ActionButton("Take out", "icons/act_remove", () => { close(); TakeOut(PartKind.Camera); })));
            else if (line == LineId.Body) own.Add(Named("gen-shape", Kit.ActionButton("Its shape", BenchModel.InputPic[BenchModel.Shape(_d)], () => { close(); OpenShapes(); })));
            if (own.childCount > 0) body.Add(own);

            // ---- every generation that is owned: older ones are cheaper and cooler
            if (best > 1 || cur > 1)
            {
                var gens = new ScrollView(ScrollViewMode.Horizontal);
                gens.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
                gens.verticalScrollerVisibility = ScrollerVisibility.Hidden;
                gens.contentContainer.style.flexDirection = FlexDirection.Row;
                gens.style.marginTop = 10;
                gens.style.flexShrink = 0;
                VisualElement here = null;
                for (int gen = best; gen >= 1; gen--)
                {
                    int g = gen;
                    var def = Lines.Gen(line, g);
                    var c = new Kit.PicCard(def.Picture, def.Name, null, () => { if (g == Game.UsedGen(_d, line)) return; if (line == LineId.Camera && !Bench.Has(_d, PartKind.Camera)) { if (!PutIn(PartKind.Camera)) return; } if (SetGen(line, g)) again(number); }, false, 44)
                    { name = "fit-gen-" + g };
                    c.style.width = 104;
                    c.style.flexShrink = 0;
                    c.style.marginRight = 6;
                    c.Title.style.fontSize = Theme.T.FsTiny;
                    c.Title.style.whiteSpace = WhiteSpace.NoWrap;
                    c.SetLine(BenchWords.Short(line == LineId.Battery ? def.Number : Lines.Number(line, g, G.S.Tech.Strong[Game.TechKey(line, g)])));
                    c.Line.style.fontSize = Theme.T.FsTiny;
                    c.Selected = g == cur;
                    if (g == cur) here = c;
                    gens.Add(c);
                }
                body.Add(gens);
                if (here != null) gens.schedule.Execute(() => { if (here.panel != null) gens.ScrollTo(here); }).StartingIn(60);
            }
        }

        /// <summary>The chip's heat after its speed changed, without building the sheet again under the finger.</summary>
        private void FillHeat(VisualElement facts, int line)
        {
            foreach (var c in facts.Children()) if (c.name == "icons/stat_heat") { var t = c.Q<Label>(); if (t != null) t.text = _s.B.LineHeat[line].ToString("0.00") + " W"; }
        }

        private static VisualElement Named(string name, VisualElement e) { e.name = name; return e; }

        /// <summary>A small figure on a dark well, named after its picture.</summary>
        private static VisualElement Small(string key, string value, Color? c = null)
        {
            var e = new VisualElement { name = key, pickingMode = PickingMode.Ignore };
            e.style.flexDirection = FlexDirection.Row;
            e.style.alignItems = Align.Center;
            e.style.height = 24;
            e.style.backgroundColor = Theme.Well;
            e.style.paddingLeft = 4; e.style.paddingRight = 7;
            e.style.marginRight = 5; e.style.marginTop = 3;
            Kit.Radius(e, 8);
            e.Add(Kit.Pic(key, 18));
            var t = Kit.Display(value, Theme.FsTiny, c ?? Theme.Text, true);
            t.pickingMode = PickingMode.Ignore;
            t.style.marginLeft = 3;
            t.style.whiteSpace = WhiteSpace.NoWrap;
            e.Add(t);
            return e;
        }

        /// <summary>"8.6 h", an arrow, "14.4 h": the new number in lime.</summary>
        private static VisualElement FromTo(string before, string after, int size)
        {
            var row = Line();
            row.pickingMode = PickingMode.Ignore;
            void Num(string text, Color c)
            {
                var t = Kit.Display(BenchWords.Short(text), size, c, true);
                Ellipsis(t);
                row.Add(t);
            }
            if (!string.IsNullOrEmpty(before) && before != after)
            {
                Num(before, Theme.TextDim);
                var caret = new Kit.BenchGlyphIcon(Kit.BenchGlyph.Caret, 16, Theme.TextDim);
                caret.style.rotate = new Rotate(-90);
                row.Add(caret);
            }
            if (!string.IsNullOrEmpty(after)) Num(after, Theme.Lime);
            return row;
        }

        /// <summary>
        /// One thing points can buy: what it is, how many of it are bought, the number before and after on this phone, up to three
        /// side effects, and the price. When it cannot be bought yet the price gives way to the reason.
        /// </summary>
        private VisualElement UpgradeCard(Upgrade u, Action onTap)
        {
            string id = u.Big ? "big" : u.Kind == StepKind.Stronger ? "strong" : u.Kind == StepKind.Leaner ? "lean" : "refine";
            var c = new VisualElement { name = "buy-" + id };
            c.AddToClassList("df-card");
            c.AddToClassList("df-card--hover");
            c.style.flexGrow = 1; c.style.flexShrink = 1; c.style.flexBasis = 0; c.style.minWidth = 0;
            Kit.Pad(c, 8);
            Kit.Radius(c, Theme.T.Radius);
            c.style.backgroundColor = Theme.Raised2;

            var head = Line();
            head.pickingMode = PickingMode.Ignore;
            var pic = Kit.Pic(u.Big ? u.Picture : "icons/step_" + id, 36);
            if (u.OpensWeek > G.S.Week) pic.style.opacity = 0.45f;
            head.Add(pic);
            var title = Kit.Display(u.Title, Theme.FsSmall, Theme.Text, true);
            Ellipsis(title);
            title.style.marginLeft = 6;
            title.style.flexGrow = 1;
            head.Add(title);
            if (!u.Big)
            {
                int key = Game.TechKey(u.Line, G.BestGen(u.Line)), most = u.Kind == StepKind.Refine ? 4 : 2;
                int have = (u.Kind == StepKind.Stronger ? G.S.Tech.Strong : u.Kind == StepKind.Leaner ? G.S.Tech.Lean : G.S.Tech.Refine)[key];
                for (int i = 0; i < most; i++)
                {
                    var pip = new VisualElement { pickingMode = PickingMode.Ignore };
                    pip.style.width = pip.style.height = 10;
                    pip.style.marginLeft = 3;
                    pip.style.flexShrink = 0;
                    Kit.Radius(pip, 5);
                    pip.style.backgroundColor = i < have ? (u.Kind == StepKind.Stronger ? Theme.Lime : u.Kind == StepKind.Leaner ? Theme.Blue : Theme.Amber) : Theme.Well;
                    head.Add(pip);
                }
            }
            else head.Add(Kit.Pic("icons/state_new", 20));
            c.Add(head);

            var change = FromTo(u.Before, u.After, Theme.Fs);
            if (u.Line == LineId.Body && (u.Big || u.Kind == StepKind.Stronger)) change.Insert(0, PriceText("thinnest ", Theme.TextDim));
            change.style.marginTop = 4;
            change.style.minHeight = 20;
            c.Add(change);

            var chips = Wrapped();
            chips.pickingMode = PickingMode.Ignore;
            chips.style.minHeight = 27;
            if (Math.Abs(u.DCost) >= 0.05) chips.Add(Small("icons/stat_cost", BenchWords.Dollars(u.DCost), u.DCost < 0 ? Theme.Lime : Theme.Warn));
            if (Math.Abs(u.DHeat) >= 0.005) chips.Add(Small("icons/stat_heat", BenchWords.Signed(u.DHeat, "0.00", " W"), u.DHeat < 0 ? Theme.Lime : Theme.Warn));
            if (Math.Abs(u.DHours) >= 0.05 && u.Line != LineId.Battery) chips.Add(Small("icons/axis_stamina", BenchWords.Signed(u.DHours, "0.0", " h"), u.DHours > 0 ? Theme.Lime : Theme.Warn));
            if (u.Big && u.Replaces > 0) chips.Add(Small("icons/step_strong", "replaces " + u.Replaces));
            c.Add(chips);

            var price = Line();
            price.pickingMode = PickingMode.Ignore;
            price.style.height = 34;
            price.style.marginTop = 4;
            price.style.justifyContent = Justify.Center;
            price.style.backgroundColor = u.CanBuy ? ArtKeys.Research : Theme.Well;
            Kit.Radius(price, 10);
            bool early = u.OpensWeek > G.S.Week;
            if (early) { price.Add(Kit.Pic("icons/calendar", 20)); price.Add(PriceText(Month(u.OpensWeek), Theme.TextDim)); }
            else
            {
                price.Add(Kit.Pic("icons/rp", 20));
                price.Add(PriceText(u.Rp.ToString("0"), u.Rp > G.Rp ? Theme.Warn : Theme.Text));
                if (u.Cash > 0)
                {
                    var coin = Kit.Pic("icons/cash", 20);
                    coin.style.marginLeft = 8;
                    price.Add(coin);
                    price.Add(PriceText(Game.Money(u.Cash), G.CanSpend(u.Cash) ? Theme.Text : Theme.Warn));
                }
                if (!u.CanBuy && u.Rp > G.Rp && u.WeeksAway > 0 && u.WeeksAway < 999) { var t = Kit.Pic("icons/stat_time", 18); t.style.marginLeft = 8; price.Add(t); price.Add(PriceText(u.WeeksAway.ToString("0") + " wk", Theme.TextDim)); }
            }
            c.Add(price);
            Kit.Click(c, onTap);
            return c;
        }

        private static Label PriceText(string s, Color c)
        {
            var l = Kit.Display(s, Theme.Fs, c, true);
            l.pickingMode = PickingMode.Ignore;
            l.style.marginLeft = 3;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            return l;
        }

        // ================================================================ the extras

        /// <summary>Every small thing the company can build in: a tap puts it in or takes it out, with the hours it costs.</summary>
        private void OpenExtras()
        {
            if (_d == null || _s == null || _peeking) return;
            var body = new VisualElement { name = "extras-sheet" };
            VisualElement card = null;
            Action fill = null;
            fill = () =>
            {
                body.Clear();
                var top = Line();
                top.style.marginBottom = 8;
                top.Add(Small("icons/axis_stamina", _s.B.Hours.ToString("0.0") + " h"));
                top.Add(Small("icons/stat_cost", "$" + _s.B.UnitCost.ToString("0")));
                top.Add(Small("icons/axis_features", _s.B.Axis[4].ToString("0")));
                body.Add(top);
                var grid = Wrapped();
                foreach (var k in new[] { PartKind.Audio, PartKind.Vibration, PartKind.IrPort }) AddExtra(grid, BenchModel.PartName[(int)k], BenchArt.PartKey(k, _d), k, 0, fill);
                foreach (var x in Lines.Extras) if (G.S.Tech.Extras.Contains(x.Id)) AddExtra(grid, x.Name, BenchArt.ExtraKey(x.Id), x.Kind, x.Cells == 0 ? x.Id : 0, fill);
                body.Add(grid);
                if (_locked) return;
                Upgrade next = null;
                foreach (var u in G.ExtraOffers(null)) { next = u; break; }
                if (next == null) return;
                bool early = next.OpensWeek > G.S.Week;
                var more = Kit.ActionButton(early ? next.Title + ": " + Month(next.OpensWeek) : "Learn " + next.Title.ToLowerInvariant(), BenchArt.ExtraKey(next.Extra), () => { Shell.CloseModal(card); LearnExtras(); }, Kit.BtnKind.Normal, early ? "" : next.Rp.ToString("0"), "icons/rp");
                more.name = "extras-more";
                more.style.alignSelf = Align.FlexStart;
                more.style.marginTop = 6;
                body.Add(more);
            };
            fill();
            card = Shell.OpenSheet("Extras", body, 760, true);
            Shell.OnResize(card, () => { if (_d != null && _s != null) fill(); });
        }

        private void AddExtra(VisualElement grid, string title, string key, PartKind kind, int zero, Action again)
        {
            bool on = zero == Lines.FlashId ? _d.Flash : zero == Lines.SealId ? _d.Seal : Bench.Has(_d, kind);
            string rule = on ? null : zero == Lines.FlashId ? (Bench.Has(_d, PartKind.Camera) ? null : "Needs a camera") : zero > 0 ? null : Bench.PartRule(kind, _d);
            var c = new Kit.PicCard(key, title, null, () =>
            {
                if (_locked) return;
                if (zero > 0) FitZero(zero, !on);
                else if (on) TakeOut(kind);
                else PutIn(kind);
                again();
            }, false, 52)
            { name = "fit-" + (zero == Lines.FlashId ? "flash" : zero == Lines.SealId ? "seal" : BenchModel.PartId[(int)kind]) };
            c.style.width = 112;
            c.style.marginRight = 6; c.style.marginBottom = 6;
            c.Title.style.fontSize = Theme.T.FsTiny;
            c.Selected = on;
            c.SetTick(on);
            if (rule != null) c.SetLock("icons/state_warn");
            grid.Add(c);
        }
    }
}
