using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using DeviceForge.Client.App;
using DeviceForge.Client.SetPieces;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace DeviceForge.Client
{
    /// <summary>
    /// Test finger: "each a; b; c" gets to a place by the commands a, b and c and touches one control there that this player has
    /// not touched yet. Then the company is put back as it was and the next one follows, until none is left. So no press can
    /// spoil the next, and a button that does nothing is told by name.
    /// </summary>
    public sealed partial class TouchDriver
    {
        private readonly List<string> _silent = new List<string>();

        private IEnumerator Each(string way)
        {
            var shell = GameApp.I.Shell;
            string keep = JsonUtility.ToJson(Session.G.S);
            int design = Session.SelectedDesignId, product = Session.SelectedProductId, done = 0;
            var tried = new HashSet<string>();
            string place = "";
            int fresh = 0;
            bool pip = Tutorial.Pip.Enabled;
            Tutorial.Pip.Enabled = false;   // his first-time cards have their own tests; here they would lie over the buttons
            var hidden = new HashSet<string>();
            for (int n = 0; n < 90; n++)
            {
                if (TitleScreen.IsOpen) { yield return PressIt("title-continue"); yield return Wait(0.8f); }
                yield return ClearStage(12);
                Session.G = Game.FromState(JsonUtility.FromJson<GameState>(keep));
                Session.SelectedDesignId = design; Session.SelectedProductId = product;
                Flows.ClearCards();
                Session.SetSpeed(0);
                Session.Changed();
                yield return null;
                foreach (string step in (way + "; wait 1.6").Split(';'))   // the last wait: screens draw themselves again after the reset
                {
                    if (step.Trim().Length == 0) continue;
                    yield return Do(step.Trim());
                    for (int i = 0; i < 4 && shell.ModalOpen && Title(shell.TopModal) == "intro-card"; i++) { yield return PressIt("intro-ok"); yield return Wait(0.6f); }   // Pip's first-time cards
                }
                place = shell.Current + (shell.TopModal != null ? ">" + Title(shell.TopModal) : "");

                VisualElement next = null;
                bool stale = false;
                var root = shell.ModalOpen ? shell.TopModal : shell.Root;
                var all = new List<VisualElement>();
                root.Query<VisualElement>().ForEach(e => { if (LayoutAudit.IsHit(e) && Laid(e) && e.enabledInHierarchy && e.GetFirstAncestorOfType<Scroller>() == null) all.Add(e); });
                foreach (var e in all)
                {
                    string s = Stem(e);
                    if (tried.Contains(s) || Never.Contains(s) || s == "sheet-close" || s.StartsWith("rail-", StringComparison.Ordinal) || Quits(e)) continue;
                    if (Entry(s).Touched > 0) continue;
                    yield return Bring(e);
                    if (!_ok && e.panel == null) { stale = true; Log("DRAWN AGAIN " + s + " in " + place); break; }   // drawn again meanwhile: look afresh
                    if (!_ok) { if (hidden.Add(s)) { var top = Panel.Pick(Visible(e).center); Log("COVERED " + s + " " + Visible(e) + " by " + (top == null ? "nothing" : LayoutAudit.Path(top))); } continue; }   // under something: another way in may reach it
                    next = e;
                    break;
                }
                if (stale && fresh++ < 12) continue;
                if (next == null) break;
                string stem = Stem(next), path = LayoutAudit.Path(next);
                tried.Add(stem);
                string was = Looks();
                yield return Tap(Visible(next).center);
                string bad = next.panel == null ? null : Verdict(next);
                Check(bad == null, "each, " + stem + " in " + place + (bad != null ? ": " + bad : ""));
                yield return Wait(0.55f);
                // a button that goes or greys out with its own press has no click event left to count
                if (bad == null && Entry(stem).Touched == 0 && was != Looks()) Entry(stem).Touched++;
                if (bad == null && was == Looks()) { _silent.Add(stem + " in " + place); Log("NOTHING CHANGED " + stem + "  " + path); yield return Shot("nothing_" + done); }
                done++;
            }
            yield return ClearStage(12);
            Session.G = Game.FromState(JsonUtility.FromJson<GameState>(keep));
            Session.SelectedDesignId = design; Session.SelectedProductId = product;
            Session.Changed();
            Tutorial.Pip.Enabled = pip;
            Log("each: " + done + " controls touched in " + place + " (" + way + ")");
        }

        /// <summary>
        /// Holds a button while a new week begins: the press must still count. Each week is tried twice from the very same company,
        /// first without the wait (only told, it shows what the wait is for), then with it.
        /// </summary>
        private IEnumerator WeekPress(string screen, string what, bool thumb = false)
        {
            var acc = typeof(Session).GetField("_acc", BindingFlags.Static | BindingFlags.NonPublic);
            string keep = JsonUtility.ToJson(Session.G.S);
            bool pip = Tutorial.Pip.Enabled;
            Tutorial.Pip.Enabled = false;
            int tested = 0;
            if (thumb) yield return RestThumb();
            for (int i = 0; i < 6; i++)
            {
                foreach (bool wait in new[] { false, true })
                {
                    yield return ClearStage(12);
                    Session.SetSpeed(0);
                    Session.G = Game.FromState(JsonUtility.FromJson<GameState>(keep));
                    for (int k = 0; k < i; k++) Session.G.Tick();
                    Flows.ClearCards();
                    Session.Changed();
                    yield return PressIt("rail-" + screen);
                    yield return Wait(1.2f);
                    yield return ClearStage(12);
                    var e = Look(what, false);
                    if (e == null) { Log("weekpress " + what + ": not on this screen in week " + Session.G.S.Week); break; }   // a deal runs out after some weeks
                    yield return Bring(e);
                    // whatever covers it is named and has to go by itself
                    float covered = Time.unscaledTime;
                    if (!_ok) { var over = Panel.Pick(Visible(e).center); Log("weekpress " + what + ": covered by " + (over == null ? "nothing, " + Visible(e) : LayoutAudit.Path(over))); yield return Shot("covered"); }
                    while (!_ok && Time.unscaledTime - covered < 8) { yield return Wait(0.4f); e = Look(what, false); if (e == null) break; yield return Bring(e); }
                    if (!_ok || e == null) { Log("weekpress " + what + ": covered for 8 s"); break; }
                    if (Time.unscaledTime - covered > 0.3f) Log("weekpress " + what + ": free again after " + (Time.unscaledTime - covered).ToString("0.0") + " s");
                    bool got = false;
                    Action<string> heard = n => got = true;
                    int week = Session.G.S.Week, during = 0;
                    var at = Visible(e).center;
                    Session.WaitsForFinger = wait;
                    Finger.Pressed += heard;
                    int id = _nextId++;
                    _seen.Clear();
                    Touch(id, TouchPhase.Began, at);
                    yield return null; yield return null;
                    acc.SetValue(null, 0f);
                    Session.SetSpeed(3);
                    float until = Time.unscaledTime + 0.6f;
                    while (Time.unscaledTime < until) yield return null;
                    during = Session.G.S.Week - week;
                    bool gone = e.panel == null;
                    Touch(id, TouchPhase.Ended, at);
                    for (int k = 0; k < 4; k++) yield return null;
                    Finger.Pressed -= heard;
                    Session.SetSpeed(0);
                    Session.WaitsForFinger = true;
                    Seen s;
                    got |= Find("click", out s);
                    string line = what + " on " + screen + ": " + (got ? "counted" : "LOST") + ", " + during + " weeks under the finger" + (gone ? ", the button was built anew" : "");
                    if (wait) tested++;
                    if (wait) Check(got && during == 0, "weekpress " + line); else Log("WITHOUT the wait, " + line);
                    yield return Wait(0.3f);
                }
            }
            if (thumb) LiftThumb();
            Check(tested >= 3, "weekpress " + what + ": tried in " + tested + " weeks");
            yield return ClearStage(12);
            Session.G = Game.FromState(JsonUtility.FromJson<GameState>(keep));
            Session.Changed();
            Tutorial.Pip.Enabled = pip;
        }

        /// <summary>What a player would notice: every word, picture state and place on the screen, and what the game counts.</summary>
        private string Looks()
        {
            var sb = new StringBuilder();
            sb.Append(GameApp.I.Shell.Current).Append(GameApp.I.Shell.ModalOpen).Append(Kit.TipOpen).Append(Session.Speed).Append(Session.G != null ? Mark(Session.G) : "").Append(Session.SelectedDesignId).Append(Session.SelectedProductId);
            Panel.visualTree.Query<VisualElement>().ForEach(e =>
            {
                if (!Laid(e)) return;
                var t = e as TextElement;
                if (t != null) sb.Append(t.text);
                var b = e.resolvedStyle.borderTopColor; var g = e.resolvedStyle.backgroundColor;
                var w = e.worldBound; sb.Append((int)w.x).Append(',').Append((int)w.y).Append(',').Append((int)w.width).Append(' ');
                sb.Append((int)(b.r * 99 + b.g * 9999 + b.a * 7)).Append((int)(g.r * 99 + g.g * 9999 + g.a * 7)).Append(e.childCount);
                var sv = e as ScrollView; if (sv != null) sb.Append((int)sv.scrollOffset.x).Append((int)sv.scrollOffset.y);
            });
            return Hash128.Compute(sb.ToString()).ToString();
        }

        /// <summary>Brings the company into a rare situation (the rules' own verbs where there are any). True when it could.</summary>
        private bool Situation(string what, string more)
        {
            var g = Session.G; var shell = GameApp.I.Shell;
            Product mine = null; Design last = null;
            foreach (var p in g.S.Products) if (p.Owner < 0 && p.Stage == (int)ProductStage.OnSale) mine = p;
            foreach (var d in g.S.Designs) if (d.Owner < 0) last = d;
            switch (what)
            {
                case "offer":
                {
                    var m = typeof(Game).GetMethod("SpawnBulk", BindingFlags.Instance | BindingFlags.NonPublic);
                    if (mine == null || m == null) return false;
                    mine.Stock = more == "short" ? 0 : Math.Max(mine.Stock, 60000);   // short: boxes have to be ordered for it
                    m.Invoke(g, new object[] { mine, 2000.0 });
                    Session.Changed(); shell.Show(ScreenId.Offers); return g.OpenOffers() > 0;
                }
                case "clone":
                {
                    Product copy = null;
                    foreach (var q in g.S.Products) if (q.Owner >= 0 && q.Design != null && q.Stage == (int)ProductStage.OnSale) copy = q;
                    if (mine == null || copy == null) return false;
                    copy.CloneOf = mine.Id; Flows.OpenClone?.Invoke(shell, copy.Id); return true;
                }
                case "draft":
                case "broken":
                {
                    var d = last != null ? g.Duplicate(last.Id) : null;
                    if (d == null) return false;
                    if (what == "broken") d.Parts.RemoveAll(x => x.Kind == (int)PartKind.Radio);
                    Session.SelectedDesignId = d.Id; Session.Changed(); shell.Show(ScreenId.Bench); shell.RefreshAll(); return true;
                }
                case "talent":
                {
                    foreach (var p in g.Team())
                    {
                        p.Talent = p.Talent2 = -1;
                        for (int i = 0; i < p.Skill.Length; i++) p.Skill[i] = Math.Max(p.Skill[i], Defs.SecondTalentSkill);
                        if (g.TalentChoices(p.Id).Length == 0) continue;
                        Session.Changed(); Flows.OpenPerson?.Invoke(shell, p.Id); return true;
                    }
                    return false;
                }
                case "review":
                {
                    if (more == "old") foreach (var p in g.S.Products) if (p.Owner < 0 && p.Design != null) { mine = p; break; }
                    if (mine == null) return false;
                    Flows.OpenReview?.Invoke(shell, mine.Id); return true;
                }
                case "person": { int nth = more != null ? int.Parse(more) : 0; foreach (var p in g.Team()) if (nth-- == 0) { Flows.OpenPerson?.Invoke(shell, p.Id); return true; } return false; }
                case "rest":     // the one question about rest
                {
                    g.S.People.RestAsked = false; g.S.People.AskedWeek = g.S.Week;
                    foreach (var p in g.Team()) { p.Job = (int)Job.Ideas; p.Energy = Math.Min(p.Energy, 10); }
                    Session.Changed(); DeviceForge.Client.Screens.TeamRest.Open(shell); return g.RestQuestion != null;
                }
                case "invent":   // the reviews of a phone that a part nobody has invented yet would have lifted
                    foreach (var p in g.S.Products)
                    {
                        if (p.Owner >= 0 || p.Design == null || p.Review == null) continue;
                        // what the bench could still mend comes first on that page: mend it, and leave only what has to be invented
                        var d = p.Design;
                        d.Clock = Defs.MaxClock;
                        d.Diagonal = Math.Max(d.Diagonal, Math.Floor(DeviceForge.Core.Bench.MaxDiagonal(d, d.DisplayTier) * 10) / 10.0);
                        for (int i = 0; i < Lines.Count; i++) g.S.Tech.Gen[i] = Math.Min(g.S.Tech.Gen[i], Math.Max(1, Game.UsedGen(d, (LineId)i)));
                        g.S.Tech.Extras.Clear();
                        double price = p.Price;
                        foreach (double k in new[] { 1, 0.85, 0.7, 0.5, 0.35 })
                        {
                            p.Price = Math.Round(price * k);
                            if (!DeviceForge.Client.Screens.ReviewFacts.For(g, p).Counterfactuals(3).Exists(c => c.NeedsResearch)) continue;
                            Session.Changed(); Flows.OpenReview?.Invoke(shell, p.Id); return true;
                        }
                    }
                    return false;
                case "gone":     // a phone that is not sold any more
                    if (mine == null) return false;
                    mine.Stock = 0; mine.Batches.Clear(); mine.Stage = (int)ProductStage.Discontinued;
                    Session.SelectedProductId = mine.Id; Session.Changed(); shell.Show(ScreenId.Products); shell.RefreshAll(); return true;
                case "nopoints": g.S.People.Rp = 5; Session.Changed(); return true;
                case "refine":   // a line whose newest part has all its small steps
                {
                    var line = (LineId)Enum.Parse(typeof(LineId), more);
                    for (int gen = 0; gen < 16; gen++) { g.S.Tech.Strong[(int)line * 16 + gen] = 2; g.S.Tech.Lean[(int)line * 16 + gen] = 2; }
                    Session.Changed(); Flows.OpenLine?.Invoke(shell, line); return true;
                }
                case "drawer": Flows.OpenLine?.Invoke(shell, (LineId)Enum.Parse(typeof(LineId), more)); return true;
                case "expo": g.S.ExpoInviteOpen = true; Session.Changed(); DeviceForge.Client.Screens.ExpoInvite.Open(shell); return true;
                case "ending": return Ending.Play(shell, null, more != null ? int.Parse(more) : 1);
                case "yearend": Flows.OpenYearEnd?.Invoke(shell); return SetPiece.IsOpen;
                case "card": { var d = Raise((DilemmaType)Enum.Parse(typeof(DilemmaType), more)); if (d == null) return false; Session.Changed(); shell.Show(ScreenId.Home); shell.RefreshAll(); return true; }
                case "building": { if (last == null) return false; var d = g.Duplicate(last.Id); string why; bool ok = g.StartPrototype(d.Id, out why) != null; if (!ok) Log("not built: " + why); Session.Changed(); shell.Show(ScreenId.Home); return ok; }
                case "batch": { string why; bool ok = mine != null && g.OrderBatch(mine.Id, 5000, false, out why); Session.Changed(); shell.Show(ScreenId.Home); return ok; }
            }
            return false;
        }
    }
}
