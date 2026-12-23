using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using DeviceForge.Client.App;
using DeviceForge.Client.SetPieces;
using DeviceForge.Client.Tutorial;
using DeviceForge.Client.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client
{
    /// <summary>
    /// What the finger has seen and touched (docs/TESTING.md line 4), a walk that touches everything it has not touched yet,
    /// and the watch for touches that change nothing (line 8). Each player writes dir/coverage_*.tsv; tools/touch/coverage.py
    /// puts them together and lists the controls no player ever touched.
    /// </summary>
    public sealed partial class TouchDriver
    {
        private sealed class Cover { public string Where; public int Seen, Touched; }
        private readonly Dictionary<string, Cover> _cover = new Dictionary<string, Cover>();
        private float _coverSaved;

        private static readonly Regex Number = new Regex(@"-?\d+$");
        private static readonly Regex Digits = new Regex(@"\d+([.,]\d+)*");
        private static readonly HashSet<string> LineNames = new HashSet<string> { "Chip", "Memory", "Storage", "Screen", "Camera", "Battery", "Network", "Software", "Body" };

        /// <summary>The name under which a control is counted: "hire-0" and "hire-1" are both "hire-*", "spec-Chip" is "spec-&lt;line>".</summary>
        private static string Stem(VisualElement e)
        {
            string n = e.name;
            if (string.IsNullOrEmpty(n) || n.StartsWith("unity-", StringComparison.Ordinal))
            {
                string words = "";
                var self = e as TextElement;
                if (self != null) words = self.text ?? "";
                e.Query<TextElement>().ForEach(t => { if (words.Length == 0 && !string.IsNullOrEmpty(t.text)) words = t.text; });
                return "? " + Digits.Replace(words.Replace("\n", " ").Replace("\t", " "), "#") + " @ " + Digits.Replace(LayoutAudit.Path(e.hierarchy.parent ?? e).Split('"')[0].Trim(), "#");
            }
            if (n.StartsWith("start-", StringComparison.Ordinal)) return n;   // each door into the story counts by itself
            if (n.StartsWith("slot-", StringComparison.Ordinal)) return "slot-*";
            if (n.StartsWith("timer-", StringComparison.Ordinal)) return "timer-*";
            int dash = n.LastIndexOf('-');
            if (dash > 0 && LineNames.Contains(n.Substring(dash + 1))) return n.Substring(0, dash) + "-<line>";
            string s = Number.Replace(n, "-*");
            return s;
        }

        private Cover Entry(string stem)
        {
            Cover c;
            if (!_cover.TryGetValue(stem, out c)) { var s = GameApp.I.Shell; _cover[stem] = c = new Cover { Where = s.Current + (s.TopModal != null ? ">" + Title(s.TopModal) : "") }; }
            return c;
        }

        private static string Title(VisualElement top)
        {
            string n = "";
            top.Query<VisualElement>().ForEach(e => { if (n.Length == 0 && !string.IsNullOrEmpty(e.name) && e.name != "sheet-header" && e.name != "sheet-close" && !e.name.StartsWith("unity-", StringComparison.Ordinal) && !LayoutAudit.IsHit(e)) n = e.name; });
            return Digits.Replace(n, "#");
        }

        /// <summary>The controls a finger could hit now.</summary>
        private static List<VisualElement> Reachable()
        {
            var l = new List<VisualElement>();
            Panel.visualTree.Query<VisualElement>().ForEach(e =>
            {
                if (!LayoutAudit.IsHit(e) || e.GetFirstAncestorOfType<Scroller>() != null) return;
                var r = Visible(e);
                if (r.width > 8 && r.height > 8 && Same(e, Panel.Pick(r.center))) l.Add(e);
            });
            return l;
        }

        private void Scan() { foreach (var e in Reachable()) Entry(Stem(e)).Seen++; }

        private void SaveCover()
        {
            _coverSaved = Time.unscaledTime;
            var sb = new StringBuilder();
            foreach (var kv in _cover) sb.Append(kv.Key).Append('\t').Append(kv.Value.Seen).Append('\t').Append(kv.Value.Touched).Append('\t').Append(kv.Value.Where).Append('\n');
            try { File.WriteAllText(Path.Combine(_dir, "coverage_" + System.Diagnostics.Process.GetCurrentProcess().Id + ".tsv"), sb.ToString()); }
            catch (IOException) { }   // being read: the next time does it
        }

        // ---------------------------------------------------------------- touches that change nothing

        private ulong _print;
        private float _changedAt = -1;
        private int _dead;
        private bool _expectNothing;   // touches outside the light, swipes, cancelled touches: nothing should happen
        private const float DeadSeconds = 20;

        /// <summary>A number that changes when anything a player could notice changes: words, names, what is shown, what is chosen.</summary>
        private static ulong Fingerprint()
        {
            ulong h = 14695981039346656037UL;
            Action<int> mix = v => { unchecked { h ^= (uint)v; h *= 1099511628211UL; } };
            var stack = new Stack<VisualElement>();
            stack.Push(Panel.visualTree);
            while (stack.Count > 0)
            {
                var e = stack.Pop();
                if (e.resolvedStyle.display == DisplayStyle.None || e.name == "lesson-hand" || e.name == "fx-layer") continue;
                if (!string.IsNullOrEmpty(e.name)) mix(e.name.GetHashCode());
                var t = e as TextElement;
                if (t != null && t.text != null) mix(t.text.GetHashCode());
                foreach (var c in e.GetClasses()) if (c.EndsWith("selected", StringComparison.Ordinal) || c.EndsWith("active", StringComparison.Ordinal) || c.EndsWith("on", StringComparison.Ordinal)) mix(c.GetHashCode());
                var sv = e as ScrollView;
                if (sv != null) { mix(Mathf.RoundToInt(sv.scrollOffset.x)); mix(Mathf.RoundToInt(sv.scrollOffset.y)); }
                mix(e.hierarchy.childCount);
                for (int i = 0; i < e.hierarchy.childCount; i++) stack.Push(e.hierarchy[i]);
            }
            return h;
        }

        /// <summary>After every touch: count it, and see whether touches still do something.</summary>
        private void Touched()
        {
            Seen down, click;
            bool cancelled = Find("cancel", out click);
            if (!cancelled && Find("down", out down) && down.Target != null)
            {
                var c = Control(down.Target);
                if (c != null && LayoutAudit.IsHit(c)) Entry(Stem(c)).Touched++;
            }
            Scan();
            float now = Time.unscaledTime;
            if (now - _coverSaved > 15) SaveCover();
            var p = Fingerprint();
            if (p != _print || _changedAt < 0) { _print = p; _changedAt = now; _dead = 0; return; }
            if (_expectNothing) return;
            _dead++;
            if (_dead < 4 || now - _changedAt < DeadSeconds) return;
            Fail("for " + (now - _changedAt).ToString("0") + " s, " + _dead + " touches changed nothing: " + State());
            _shotDue = "nothing_happens";
            _changedAt = now; _dead = 0;
        }

        private string _shotDue;

        // ---------------------------------------------------------------- a walk that touches everything

        // these would end the walk: they leave the game, or start another one
        private static readonly HashSet<string> Never = new HashSet<string> { "title-quit", "menu-quit", "lesson-skip" };
        // only at the very end of a walk
        private static readonly HashSet<string> Last = new HashSet<string> { "goodbye-yes", "more-selloff", "ending-new", "ending-close", "menu-new-company", "menu-title", "title-new", "with-lesson", "start-2000", "start-2007", "start-2016" };

        /// <summary>
        /// Goes through every screen and touches every kind of control this player has not touched yet, once; sheets that open are
        /// walked the same way and left again. Lists are scrolled by finger to find what lies below.
        /// </summary>
        private IEnumerator Walk(float seconds)
        {
            float until = Time.unscaledTime + seconds;
            var shell = GameApp.I.Shell;
            foreach (ScreenId id in Enum.GetValues(typeof(ScreenId)))
            {
                if (Time.unscaledTime > until) break;
                yield return ClearStage(30);
                if (shell.Current != id) yield return PressIt("rail-" + id);
                yield return Wait(0.8f);
                var tried = new HashSet<string>();
                int scrolls = 0, idle = 0;
                while (Time.unscaledTime < until && idle < 3)
                {
                    if (Session.G.S.Bankrupt || TitleScreen.IsOpen) { Log("the walk stops here: " + State()); yield break; }
                    VisualElement next = null;
                    foreach (var e in Reachable())
                    {
                        string s = Stem(e);
                        if (Never.Contains(s) || Last.Contains(s) || s == "sheet-close" || s == "piece-close" || s.StartsWith("rail-", StringComparison.Ordinal) || s.StartsWith("toast", StringComparison.Ordinal)) continue;
                        if (Entry(s).Touched > 0 || tried.Contains(s) || Quits(e)) continue;
                        next = e;
                        break;
                    }
                    if (next != null)
                    {
                        string s = Stem(next);
                        tried.Add(s);
                        string path = LayoutAudit.Path(next);
                        var field = next is TextField || next.GetFirstAncestorOfType<TextField>() != null;
                        yield return Tap(Visible(next).center);
                        string bad = next.panel == null ? null : Verdict(next);
                        if (bad != null) Fail("walk, " + path + ": " + bad);
                        yield return Wait(field ? 0.2f : 0.45f);
                        if (Kit.TipOpen) yield return Tap(new Vector2(Layout.Safe.xMin + 4, Layout.Safe.yMax - 4));
                        scrolls = 0; idle = 0;
                        continue;
                    }
                    // nothing new in sight: further down the list, then out of the sheet, then on
                    if (scrolls < 6)
                    {
                        scrolls++;
                        bool moved = false;
                        yield return ScrollOn(ok => moved = ok);
                        if (moved) continue;
                    }
                    scrolls = 0;
                    if (shell.ModalOpen) { yield return LeaveTop(); yield return Wait(0.6f); idle = 0; if (++_leaves > 60) break; continue; }
                    if (shell.Current != id) { yield return PressIt("rail-" + id); yield return Wait(0.6f); }
                    idle++;
                }
                _leaves = 0;
            }
            yield return ClearStage(30);
            SaveCover();
            int left = 0;
            foreach (var kv in _cover) if (kv.Value.Seen > 0 && kv.Value.Touched == 0) { left++; Log("NOT TOUCHED " + kv.Key + "  (" + kv.Value.Where + ")"); }
            Log("walk: " + _cover.Count + " kinds of controls seen, " + left + " not touched by this player");
        }

        private int _leaves;

        private static bool Quits(VisualElement e)
        {
            bool quit = false;
            e.Query<TextElement>().ForEach(t => quit |= t.text != null && t.text.IndexOf("quit", StringComparison.OrdinalIgnoreCase) >= 0);
            var self = e as TextElement;
            return quit || self != null && self.text != null && self.text.IndexOf("quit", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>One swipe further in the list on top that has more to show.</summary>
        private IEnumerator ScrollOn(Action<bool> moved)
        {
            ScrollView list = null;
            Panel.visualTree.Query<ScrollView>().ForEach(s =>
            {
                var r = Visible(s); var room = Room(s);
                if (r.width > 40 && r.height > 40 && (s.scrollOffset.y < room.y - 4 || s.scrollOffset.x < room.x - 4) && Same(s, Panel.Pick(r.center))) list = s;
            });
            if (list == null) { moved(false); yield break; }
            var view = Visible(list);
            var before = list.scrollOffset;
            bool down = Room(list).y - before.y > 4;
            var by = down ? new Vector2(0, -view.height * 0.6f) : new Vector2(-view.width * 0.6f, 0);
            _expectNothing = true;
            yield return Drag(view.center - by / 2, view.center + by / 2, 10, 0.1f);
            _expectNothing = false;
            yield return Wait(0.5f);
            bool ok = list.panel != null && (list.scrollOffset - before).magnitude > 4;
            if (list.panel != null && !ok) Fail("a swipe does not scroll " + LayoutAudit.Path(list) + " on " + State());
            moved(ok);
        }

        // ---------------------------------------------------------------- pressing by name, with scrolling

        private bool _ok;   // whether the last PressIt found and hit its control

        /// <summary>
        /// Like a player who knows what he wants: looks for the control ("a|b": the first one there), scrolls to it when a list
        /// hides it, and taps it. Says so in _ok; a control that is not there is no failure by itself.
        /// </summary>
        private IEnumerator PressIt(string what, float fx = 0.5f, float fy = 0.5f)
        {
            _ok = false;
            foreach (var one in what.Split('|'))
            {
                VisualElement e = null;
                for (int go = 0; go < 9; go++)
                {
                    e = null;
                    VisualElement hidden = null;
                    Panel.visualTree.Query(one).ForEach(x =>
                    {
                        var r = Visible(x);
                        if (r.width > 6 && r.height > 6 && Same(x, Panel.Pick(r.center))) e = x;
                        else if (hidden == null && x.panel != null && Laid(x) && ScrollOf(x.hierarchy.parent) != null) hidden = x;
                    });
                    if (e != null) { var s = ScrollOf(e.hierarchy.parent); if (s == null || Visible(e).height > e.worldBound.height * 0.7f && Visible(e).width > e.worldBound.width * 0.7f) break; hidden = e; }
                    if (hidden == null) break;
                    var list = ScrollOf(hidden.hierarchy.parent);
                    var view = Visible(list);
                    if (view.width < 20 || view.height < 20 || !Same(list, Panel.Pick(view.center))) break;
                    var d = hidden.worldBound.center - view.center;
                    d = new Vector2(Room(list).x > 4 ? Mathf.Clamp(d.x, -view.width * 0.6f, view.width * 0.6f) : 0, Room(list).y > 4 ? Mathf.Clamp(d.y, -view.height * 0.6f, view.height * 0.6f) : 0);
                    if (d.magnitude < 14) break;
                    _expectNothing = true;
                    yield return Drag(view.center + d / 2, view.center - d / 2, 10, 0.12f);
                    _expectNothing = false;
                    yield return Wait(0.35f);
                }
                if (e == null) continue;
                if (!e.enabledInHierarchy) { Log("(off: " + one + ")"); yield break; }
                var at = Visible(e);
                yield return Tap(new Vector2(at.x + at.width * fx, at.y + at.height * fy));
                string bad = Verdict(e);
                if (bad != null && e.panel != null) Fail("press " + one + ": " + bad);
                else { _ok = true; Log("press " + one); }
                yield break;
            }
            Log("(not there: " + what + ")");
        }

        /// <summary>Laid out and meant to be seen, though a list may hide it now.</summary>
        private static bool Laid(VisualElement e)
        {
            if (float.IsNaN(e.worldBound.width) || e.worldBound.width < 6) return false;
            for (var p = e; p != null; p = p.hierarchy.parent) if (p.resolvedStyle.display == DisplayStyle.None) return false;
            return true;
        }

        private static bool Here(string names)
        {
            foreach (var one in names.Split('|'))
            {
                bool on = false;
                Panel.visualTree.Query(one).ForEach(e => { var r = Visible(e); on |= r.width > 6 && r.height > 6 && e.enabledInHierarchy && Same(e, Panel.Pick(r.center)); });
                if (on) return true;
            }
            return false;
        }
    }
}
