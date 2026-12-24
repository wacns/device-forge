using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using DeviceForge.Client.App;
using DeviceForge.Client.SetPieces;
using DeviceForge.Client.Tutorial;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace DeviceForge.Client
{
    /// <summary>
    /// A finger for tests (tools/shot.ps1 -Touch, tools/touch/*.txt): "-touchrun dir" starts the game exactly as a player
    /// does, with its files in dir, and adds a virtual touch screen to the Input System. Every gesture is a row of touch
    /// states at screen positions, so it takes the same way as on a phone: Input System, EventSystem, hit testing, scroll
    /// views. This class only looks at the game; it never calls a game method that changes something and never sends an
    /// event to an element. What was hit is read from the events that arrive, not from what should have been hit.
    ///
    /// Commands come from "-touchscript file" or, one batch at a time, from dir/cmd.txt; the log is dir/touch.log. See Do().
    /// Two things are simulated and marked so in the log: pause and resume (the messages Unity sends), and window size.
    /// "prepare ..." sets up a state no finger could reach in a short run (a year, money) and says PREPARED in the log.
    /// Other files: Play (lesson, sheets, random touches), Long (whole years, event cards, a killed app), Cover (what was
    /// touched). It does nothing without the argument.
    /// </summary>
    public sealed partial class TouchDriver : MonoBehaviour
    {
        private string _dir;
        private int _shot, _fails, _nextId = 1;
        private bool _quiet;
        private Touchscreen _screen;
        private float _maxFrame;
        private readonly List<string> _errors = new List<string>();

        // ---------------------------------------------------------------- start

        /// <summary>Points the saves at the test folder, before the save is loaded. Null without the argument.</summary>
        public static string Prepare(PanelSettings panel)
        {
            string dir = GameApp.Arg("-touchrun");
            if (dir == null) return null;
            Directory.CreateDirectory(dir);
            Session.OverrideSaveDir = Path.Combine(dir, "saves");
            ResumeState.OverrideDir = dir;
            SmokeRunner.EnableHeadlessHudIfNoDisplay(panel);   // a locked or sleeping desktop draws nothing otherwise
            return dir;
        }

        public static void Attach(GameObject host, string dir) { if (dir != null) host.AddComponent<TouchDriver>()._dir = dir; }

        private IEnumerator Start()
        {
            Application.logMessageReceived += OnLog;
            // a window in the background still gets the finger; the real mouse of the desk must not interfere
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            foreach (var d in InputSystem.devices) if (d is Mouse || d is Pen || d is Touchscreen) InputSystem.DisableDevice(d);
            _screen = InputSystem.AddDevice<Touchscreen>("TestFinger");
            yield return null;
            Watch();
            yield return Wait(1.2f);
            Log("start " + State() + (SmokeRunner.HeadlessTexture != null ? " (no display: drawn through a texture)" : ""));
            if (Look("rail|title", false) == null && !GameApp.I.Shell.ModalOpen) Fail("nothing of the game is on the screen");
            string script = GameApp.Arg("-touchscript");
            if (script != null)
            {
                var all = File.ReadAllLines(script);
                // the app was killed on purpose: go on where the script was
                string resume = File_("resume.txt");
                if (File.Exists(resume)) { int.TryParse(File.ReadAllText(resume), out _firstLine); File.Delete(resume); Log("started again at line " + (_firstLine + 1)); }
                _shot = Directory.GetFiles(_dir, "*.png").Length;
                for (int i = 0; i < _firstLine && i < all.Length; i++) { string l = all[i].Trim(); if (l == "quiet") _quiet = true; else if (l.StartsWith("fps ", StringComparison.Ordinal) || l.StartsWith("prepare clock", StringComparison.Ordinal)) yield return Guarded(l); }
                for (_line = _firstLine; _line < all.Length; _line++) yield return Guarded(all[_line]);
                Quit();
                yield break;
            }
            string cmd = Path.Combine(_dir, "cmd.txt");
            while (true)
            {
                yield return null;
                if (!File.Exists(cmd)) continue;
                string[] lines;
                try { lines = File.ReadAllLines(cmd); File.Delete(cmd); }
                catch (IOException) { continue; }   // still being written
                foreach (var l in lines) yield return Guarded(l);
                Log("== done " + State());
            }
        }

        private void Quit()
        {
            SaveCover();
            Log((_fails == 0 && _errors.Count == 0 ? "PASS" : "FAIL") + " run: " + _fails + " failed checks, " + _errors.Count + " errors");
            Application.Quit(_fails == 0 && _errors.Count == 0 ? 0 : 1);
        }

        /// <summary>A fault in the test must not end the run without a word.</summary>
        private IEnumerator Guarded(string line)
        {
            line = line.Trim();
            if (line.Length == 0 || line[0] == '#') yield break;
            Log("> " + line);
            var stack = new Stack<IEnumerator>();
            stack.Push(Do(line));
            while (stack.Count > 0)
            {
                bool more;
                try { more = stack.Peek().MoveNext(); }
                catch (Exception e) { Fail("the test itself broke: " + e.Message + " " + e.StackTrace.Replace("\n", " | ")); yield break; }
                if (!more) { stack.Pop(); continue; }
                var inner = stack.Peek().Current as IEnumerator;
                if (inner != null) stack.Push(inner); else yield return stack.Peek().Current;
            }
        }

        // ---------------------------------------------------------------- log

        private void Log(string s) { File.AppendAllText(Path.Combine(_dir, "touch.log"), Time.unscaledTime.ToString("0.00", CultureInfo.InvariantCulture) + " " + s + "\n"); }
        private void Fail(string s) { _fails++; Log("FAIL " + s); }
        private void Check(bool ok, string s) { if (ok) Log("PASS " + s); else Fail(s); }

        private void OnLog(string text, string stack, LogType type)
        {
            if (type == LogType.Log) return;
            if (type == LogType.Warning) { if (text.StartsWith("[Lesson]", StringComparison.Ordinal)) Log("WARNING " + text); return; }
            _errors.Add(text);
            Log("ERROR " + text + " | " + (stack ?? "").Replace("\n", " | "));
        }

        private string State()
        {
            var s = GameApp.I.Shell;
            var g = Session.G;
            var top = s.TopModal;
            string title = "";
            if (top != null) { var l = top.Q<Label>(); if (l != null) title = l.text; }
            var focus = Panel.focusController?.focusedElement as VisualElement;
            return "screen=" + s.Current + " modal=" + (top == null ? "-" : (string.IsNullOrEmpty(top.name) ? top.GetType().Name : top.name) + "(" + title + ")")
                + " piece=" + (SetPiece.IsOpen ? SetPiece.Current.Finished ? "finished" : "playing" : "-") + " title=" + TitleScreen.IsOpen
                + " step=" + (Lesson.Active ? Lesson.StepId + (Lesson.Resting ? "(resting)" : "") : "-") + " week=" + (g != null ? g.S.Week.ToString() : "-")
                + " cash=" + (g != null ? g.S.Cash.ToString("0") : "-") + " speed=" + Session.Speed + " tip=" + Kit.TipOpen
                + " focus=" + (focus != null ? LayoutAudit.Path(focus) : "-") + " captured=" + Captured() + " maxframe=" + (_maxFrame * 1000).ToString("0") + "ms";
        }

        private string Captured()
        {
            string s = "";
            for (int i = 0; i < PointerId.maxPointers; i++)
            {
                var c = Panel.GetCapturingElement(i) as VisualElement;
                if (c != null) s += i + ":" + Name(c) + " ";
            }
            return s.Length > 0 ? s.Trim() : "-";
        }

        private void OnGUI()
        {
            var t = SmokeRunner.HeadlessTexture;
            if (t != null && Event.current.type == EventType.Repaint) GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), t, ScaleMode.StretchToFill, true);
        }

        private void Update() { if (Time.unscaledDeltaTime > _maxFrame) _maxFrame = Time.unscaledDeltaTime; }

        // ---------------------------------------------------------------- what arrives

        private struct Seen { public string Type; public int Id; public string Pointer; public VisualElement Target; }
        private readonly List<Seen> _seen = new List<Seen>();

        private static IPanel Panel { get { return GameApp.I.Shell.Root.panel; } }

        /// <summary>Listens at the very top of the panel (tips live there too), before any control.</summary>
        private void Watch()
        {
            var top = Panel.visualTree;
            top.RegisterCallback<PointerDownEvent>(e => Note("down", e.pointerId, e.pointerType, e.target), TrickleDown.TrickleDown);
            top.RegisterCallback<PointerUpEvent>(e => Note("up", e.pointerId, e.pointerType, e.target), TrickleDown.TrickleDown);
            top.RegisterCallback<PointerCancelEvent>(e => Note("cancel", e.pointerId, e.pointerType, e.target), TrickleDown.TrickleDown);
            top.RegisterCallback<ClickEvent>(e => Note("click", e.pointerId, e.pointerType, e.target), TrickleDown.TrickleDown);
            top.RegisterCallback<NavigationSubmitEvent>(e => Note("submit", -1, "", e.target), TrickleDown.TrickleDown);
        }

        private void Note(string type, int id, string pointer, IEventHandler target)
        {
            var e = target as VisualElement;
            _seen.Add(new Seen { Type = type, Id = id, Pointer = pointer, Target = e });
            if (!_quiet) Log("   " + type + " " + pointer + "#" + id + " " + (e != null ? LayoutAudit.Path(e) : "-"));
        }

        private bool Find(string type, out Seen seen)
        {
            foreach (var s in _seen) if (s.Type == type) { seen = s; return true; }
            seen = default(Seen);
            return false;
        }

        // ---------------------------------------------------------------- the finger

        private static Vector2 ToScreen(Vector2 u) { return new Vector2(u.x * Layout.Scale, Screen.height - u.y * Layout.Scale); }

        private readonly Dictionary<int, Vector2> _at = new Dictionary<int, Vector2>();

        private void Touch(int id, TouchPhase phase, Vector2 u)
        {
            Vector2 last;
            var p = ToScreen(u);
            if (!_at.TryGetValue(id, out last)) last = p;
            InputSystem.QueueStateEvent(_screen, new TouchState { touchId = id, phase = phase, position = p, delta = p - last, pressure = 1 });
            if (phase == TouchPhase.Ended || phase == TouchPhase.Canceled) _at.Remove(id); else _at[id] = p;
        }

        private IEnumerator Wait(float s) { float t = Time.unscaledTime + s; while (Time.unscaledTime < t) yield return null; }

        /// <summary>Down, a hold with a small tremble, a drift, up. drift: how far a sloppy thumb slides.</summary>
        private IEnumerator Tap(Vector2 at, float hold = 0.08f, float drift = 0, bool cancel = false)
        {
            _seen.Clear();
            int id = _nextId++;
            var d = (Vector2)(Quaternion.Euler(0, 0, id * 77) * Vector2.right) * drift;
            Touch(id, TouchPhase.Began, at);
            yield return null;
            float from = Time.unscaledTime;
            while (Time.unscaledTime - from < hold)
            {
                float k = Mathf.Clamp01((Time.unscaledTime - from) / hold);
                Touch(id, TouchPhase.Moved, at + d * k + new Vector2(Mathf.Sin(k * 9), Mathf.Cos(k * 7)) * 0.6f);
                yield return null;
            }
            Touch(id, cancel ? TouchPhase.Canceled : TouchPhase.Ended, at + d);
            yield return null; yield return null; yield return null;
            // with many players on one computer the game hears a touch some frames late: only one that never comes is lost
            Seen heard;
            float sent = Time.unscaledTime;
            if (!Find("down", out heard))
            {
                while (!Find("down", out heard) && Time.unscaledTime - sent < 0.5f) yield return null;
                if (Find("down", out heard)) { Log("(the touch was heard " + ((Time.unscaledTime - sent) * 1000).ToString("0") + " ms late)"); yield return null; yield return null; yield return null; }
            }
            Touched();
            if (_shotDue != null) { string s = _shotDue; _shotDue = null; yield return Shot(s); }
        }

        /// <summary>Down, a move over a number of frames, a rest, up.</summary>
        private IEnumerator Drag(Vector2 a, Vector2 b, int frames, float rest = 0.05f, float before = 0, bool cancel = false)
        {
            _seen.Clear();
            int id = _nextId++;
            Touch(id, TouchPhase.Began, a);
            yield return null;
            if (before > 0) yield return Wait(before);
            for (int i = 1; i <= frames; i++) { Touch(id, TouchPhase.Moved, Vector2.Lerp(a, b, i / (float)frames)); yield return null; }
            if (rest > 0) yield return Wait(rest);
            Touch(id, cancel ? TouchPhase.Canceled : TouchPhase.Ended, b);
            yield return null; yield return null; yield return null;
            Touched();
        }

        // ---------------------------------------------------------------- finding things on the screen

        private static string Name(VisualElement e)
        {
            for (var p = e; p != null; p = p.hierarchy.parent) if (!string.IsNullOrEmpty(p.name) && !p.name.StartsWith("unity-", StringComparison.Ordinal)) return p == e ? p.name : p.name + ">" + e.GetType().Name;
            return e != null ? e.GetType().Name : "nothing";
        }

        /// <summary>The part of an element that can be seen, or an empty rect.</summary>
        private static Rect Visible(VisualElement e)
        {
            if (e == null || e.panel == null) return Rect.zero;
            var r = e.worldBound;
            if (float.IsNaN(r.width)) return Rect.zero;
            float opacity = 1;
            for (var p = e; p != null; p = p.hierarchy.parent)
            {
                var s = p.resolvedStyle;
                opacity *= s.opacity;
                if (s.display == DisplayStyle.None || (p == e && s.visibility == Visibility.Hidden) || opacity < 0.05f) return Rect.zero;
                if (p != e && (s.overflow == Overflow.Hidden || p.ClassListContains("unity-scroll-view__content-viewport") || p.hierarchy.parent == null)) r = Cut(r, p.worldBound);
            }
            return r.width > 1 && r.height > 1 ? r : Rect.zero;
        }

        private static Rect Cut(Rect a, Rect b)
        {
            float x0 = Mathf.Max(a.xMin, b.xMin), y0 = Mathf.Max(a.yMin, b.yMin), x1 = Mathf.Min(a.xMax, b.xMax), y1 = Mathf.Min(a.yMax, b.yMax);
            return x1 > x0 && y1 > y0 ? Rect.MinMaxRect(x0, y0, x1, y1) : Rect.zero;
        }

        private static VisualElement Control(VisualElement e)
        {
            for (var p = e; p != null; p = p.hierarchy.parent) if (LayoutAudit.IsHit(p)) return p;
            return e;
        }

        private static bool Same(VisualElement want, VisualElement got) { return want != null && got != null && (want == got || want.Contains(got)); }

        /// <summary>"name", "a|b" (the first one there), "text:Some_words" (the control with these words), each with an optional "#n" (n-th, from 0).</summary>
        private VisualElement Look(string what, bool complain = true)
        {
            foreach (var one0 in what.Split('|'))
            {
                string one = one0;
                int n = -1, hash = one.LastIndexOf('#');
                if (hash > 0 && int.TryParse(one.Substring(hash + 1), out n)) one = one.Substring(0, hash); else n = -1;
                var all = new List<VisualElement>();
                if (one.StartsWith("text:", StringComparison.Ordinal))
                {
                    string words = one.Substring(5).Replace('_', ' ');
                    Panel.visualTree.Query<TextElement>().ForEach(t => { if (t.text != null && t.text.IndexOf(words, StringComparison.OrdinalIgnoreCase) >= 0 && Visible(t).width > 0) { var c = Control(t); if (!all.Contains(c)) all.Add(c); } });
                }
                else if (one.StartsWith("class:", StringComparison.Ordinal)) Panel.visualTree.Query(className: one.Substring(6)).ForEach(e => { if (Visible(e).width > 0) all.Add(e); });
                else Panel.visualTree.Query(one).ForEach(e => { if (Visible(e).width > 0) all.Add(e); });
                if (all.Count == 0) continue;
                if (n >= 0) { if (n < all.Count) return all[n]; continue; }
                for (int i = all.Count - 1; i >= 0; i--) if (Same(all[i], Panel.Pick(Visible(all[i]).center))) return all[i];
                return all[all.Count - 1];
            }
            if (complain) Fail("not on screen: " + what);
            return null;
        }

        private string Verdict(VisualElement want)
        {
            Seen s;
            if (!Find("down", out s)) return "nothing received the touch";
            if (s.Pointer != "touch") return "it arrived as " + s.Pointer + ", not as a touch";
            return Same(want, s.Target) ? null : "it landed on " + (s.Target != null ? LayoutAudit.Path(s.Target) : "nothing");
        }

        /// <summary>A tap on a control, judged by what really received it.</summary>
        private IEnumerator TapOn(string what, float hold = 0.08f, float drift = 0, float fx = 0.5f, float fy = 0.5f)
        {
            var e = Look(what);
            if (e == null) yield break;
            var r = Visible(e);
            yield return Tap(new Vector2(r.x + r.width * fx, r.y + r.height * fy), hold, drift);
            string bad = Verdict(e);
            Seen c;
            bool click = Find("click", out c);
            if (bad != null) Fail("tap " + what + ": " + bad);
            else Log("PASS tap " + what + (click ? Same(e, c.Target) ? "" : " (the click went to " + LayoutAudit.Path(c.Target) + ")" : " (no click)"));
        }

        private static ScrollView ScrollOf(VisualElement e)
        {
            for (var p = e; p != null; p = p.hierarchy.parent) { var s = p as ScrollView; if (s != null) return s; }
            return null;
        }

        private static Vector2 Room(ScrollView s)
        {
            var c = s.contentContainer.layout.size; var v = s.contentViewport.layout.size;
            return new Vector2(s.mode == ScrollViewMode.Vertical ? 0 : Mathf.Max(0, c.x - v.x), s.mode == ScrollViewMode.Horizontal ? 0 : Mathf.Max(0, c.y - v.y));
        }

        /// <summary>Every list on the screen that has more than it shows: a swipe that starts on each kind of control in it must scroll, and press nothing.</summary>
        private IEnumerator SwipeLists()
        {
            var lists = new List<ScrollView>();
            Panel.visualTree.Query<ScrollView>().ForEach(s => { var r = Visible(s); var room = Room(s); if (r.width > 40 && r.height > 40 && (room.x > 4 || room.y > 4) && Same(s, Panel.Pick(r.center))) lists.Add(s); });
            if (lists.Count == 0) { Log("no list to scroll here"); yield break; }
            foreach (var s in lists)
            {
                var room = Room(s);
                bool up = room.y > 4;
                string name = LayoutAudit.Path(s) + (up ? " (down " + room.y.ToString("0") + ")" : " (across " + room.x.ToString("0") + ")");
                var kinds = new HashSet<string>();
                var starts = new List<VisualElement> { null };
                s.contentContainer.Query<VisualElement>().ForEach(e => { if (LayoutAudit.IsHit(e) && Visible(e).width > 20 && Visible(e).height > 20 && kinds.Add(Kind(e)) && starts.Count < 6) starts.Add(e); });
                foreach (var e in starts)
                {
                    if (s.panel == null) break;
                    if (e != null && (e.panel == null || Visible(e).width < 10)) continue;
                    var at = Visible(e ?? s).center;
                    var view = Visible(s);
                    var before = s.scrollOffset;
                    room = Room(s);
                    if (room.x <= 4 && room.y <= 4) break;
                    float len = Mathf.Min(110, (up ? view.height : view.width) * 0.6f);
                    bool end = up ? before.y > room.y / 2 : before.x > room.x / 2;
                    var to = at + (up ? new Vector2(0, end ? len : -len) : new Vector2(end ? len : -len, 0));
                    string was = State0();
                    _expectNothing = true;
                    yield return Drag(at, to, 10, 0);
                    _expectNothing = false;
                    Seen c;
                    bool click = Find("click", out c);
                    yield return Wait(0.5f);
                    bool moved = s.panel != null && (s.scrollOffset - before).magnitude > 4;
                    string on = e == null ? "its middle" : LayoutAudit.Path(e);
                    if (was != State0()) Fail("swipe " + name + " from " + on + ": it changed the game: " + was + " -> " + State0());
                    else Check(moved, "swipe " + name + " from " + on + ": " + (moved ? "scrolls " + (s.scrollOffset - before).ToString("0") : "does not scroll") + (click ? ", click sent to " + LayoutAudit.Path(c.Target) : ""));
                }
            }
        }

        private static string Kind(VisualElement e)
        {
            foreach (var c in e.GetClasses()) if (c.StartsWith("df-", StringComparison.Ordinal) && c != "df-hit" && c != "df-has-tip") return c;
            return e.GetType().Name;
        }

        private static string State0()
        {
            var s = GameApp.I.Shell;
            return s.Current + "," + (s.TopModal != null ? s.TopModal.GetHashCode() : 0) + "," + Session.G.S.Week + "," + Session.G.S.Cash.ToString("0") + "," + Session.SelectedDesignId + "," + Session.SelectedProductId
                + ",ui " + Layout.UserScale + ",game " + JsonUtility.ToJson(Session.G.S).GetHashCode() + ",values " + Values(s.Root);
        }

        /// <summary>What the steppers, switches and sliders say now.</summary>
        private static string Values(VisualElement root)
        {
            var sb = new StringBuilder();
            root.Query<Kit.Stepper>().ForEach(e => sb.Append(e.Value.ToString("0.##", CultureInfo.InvariantCulture)).Append(' '));
            root.Query<Kit.Switch>().ForEach(e => sb.Append(e.Value ? "on " : "off "));
            root.Query<Slider>().ForEach(e => { if (e.GetFirstAncestorOfType<Scroller>() == null) sb.Append(e.value.ToString("0.##", CultureInfo.InvariantCulture)).Append(' '); });
            root.Query<SliderInt>().ForEach(e => sb.Append(e.value).Append(' '));
            return sb.ToString();
        }

        /// <summary>Which controls on screen a finger can not hit: their middle, and a thumb's error of 12 u round it, belongs to something else.</summary>
        private void Sweep()
        {
            int n = 0;
            Panel.visualTree.Query<VisualElement>().ForEach(e =>
            {
                if (!LayoutAudit.IsHit(e)) return;
                var r = Visible(e);
                if (r.width < 6 || r.height < 6) return;
                n++;
                var got = Panel.Pick(r.center);
                for (var p = got; p != null; p = p.hierarchy.parent) if (p.name == "modal-overlay" && !p.Contains(e) || p.name == "lesson-spotlight" || p.name == "tip-catcher") return;   // shut on purpose
                if (!Same(e, got)) { Log("COVERED " + LayoutAudit.Path(e) + " " + LayoutAudit.RectStr(r) + " by " + (got != null ? LayoutAudit.Path(got) : "nothing")); return; }
                int off = 0; string by = "";
                foreach (var d in new[] { new Vector2(12, 0), new Vector2(-12, 0), new Vector2(0, 12), new Vector2(0, -12) })
                {
                    var g = Panel.Pick(r.center + d);
                    if (!Same(e, g)) { off++; by = g != null ? LayoutAudit.Path(g) : "nothing"; }
                }
                if (off > 1) Log("SMALL " + LayoutAudit.Path(e) + " " + LayoutAudit.RectStr(r) + " next to " + by);
            });
            Log("swept " + n + " controls");
        }

        private void List()
        {
            Panel.visualTree.Query<VisualElement>().ForEach(e =>
            {
                if (!LayoutAudit.IsHit(e)) return;
                var r = Visible(e);
                if (r.width < 6 || r.height < 6) return;
                string words = "";
                var self = e as TextElement;
                if (self != null) words = self.text;
                e.Query<TextElement>().ForEach(t => { if (t != self && words.Length < 50 && !string.IsNullOrEmpty(t.text)) words += (words.Length > 0 ? " / " : "") + t.text; });
                Log("   " + (string.IsNullOrEmpty(e.name) ? Kind(e) : e.name) + " [" + LayoutAudit.RectStr(r) + "] " + words.Replace("\n", " ") + (Same(e, Panel.Pick(r.center)) ? "" : "  (covered)") + (e.enabledInHierarchy ? "" : " (off)"));
            });
        }

        private IEnumerator Shot(string name)
        {
            yield return null;
            string file = Path.Combine(_dir, (++_shot).ToString("000") + "_" + name + ".png");
            ScreenCapture.CaptureScreenshot(file);
            yield return null; yield return null;
            Log("shot " + Path.GetFileName(file));
        }

        private static float F(string s) { return float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture); }

        private static string Count(string what)
        {
            var g = Session.G;
            int n = 0;
            switch (what)
            {
                case "projects": n = g.S.Tech.Projects.Count; break;
                case "team": n = g.TeamSize; break;
                case "phones": foreach (var p in g.S.Products) if (p.Owner < 0) n++; break;
                case "steps": for (int i = 0; i < g.S.Tech.Strong.Length; i++) n += g.S.Tech.Strong[i] + g.S.Tech.Lean[i] + g.S.Tech.Refine[i]; break;
                case "resting": foreach (var p in g.Team()) if (p.Job == (int)Job.Rest) n++; break;
                case "courses": foreach (var p in g.Team()) if (p.Job == (int)Job.Course) n++; break;
                case "badges": foreach (var p in g.Team()) if (p.Badge >= 0) n++; break;
                case "chapters": n = g.S.ChaptersEnded; break;
                case "verdicts": n = g.S.EraResults.Count; break;
                default: return "unknown: " + what;
            }
            return n.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>What must be the same after the app was killed and started again.</summary>
        private static string Remembered()
        {
            var g = Session.G;
            return "company=" + g.S.CompanyName + " week=" + g.S.Week + " cash=" + g.S.Cash.ToString("0", CultureInfo.InvariantCulture) + " points=" + g.Rp.ToString("0.0", CultureInfo.InvariantCulture)
                + " team=" + g.TeamSize + " phones=" + g.S.Products.Count + " screen=" + GameApp.I.Shell.Current;
        }

        // ---------------------------------------------------------------- commands

        private IEnumerator Do(string line)
        {
            var a = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            Func<int, float, float> num = (i, other) => a.Length > i ? F(a[i]) : other;
            switch (a[0])
            {
                // positions are in u from the top left; what = see Look()
                case "tap": yield return TapOn(a[1], num(2, 0.08f), num(3, 0), num(4, 0.5f), num(5, 0.5f)); break;           // what, hold s, drift u, place in it
                case "trytap": if (Look(a[1], false) != null) yield return TapOn(a[1]); break;
                case "press": yield return PressIt(a[1]); if (!_ok) Fail("press " + a[1] + ": it can not be reached. " + State()); yield return Wait(num(2, 0.5f)); break;   // scrolls to it first
                case "trypress": yield return PressIt(a[1]); yield return Wait(num(2, 0.4f)); break;
                case "tapat": yield return Tap(new Vector2(F(a[1]), F(a[2])), num(3, 0.08f)); break;
                case "double":
                {
                    var e = Look(a[1]);
                    if (e == null) break;
                    var c = Visible(e).center;
                    yield return Tap(c, 0.04f); yield return Tap(c, 0.04f);
                    break;
                }
                case "fast":   // a tap shorter than a frame: down and up arrive together
                {
                    var e = Look(a[1]);
                    if (e == null) break;
                    _seen.Clear();
                    int id = _nextId++;
                    Touch(id, TouchPhase.Began, Visible(e).center); Touch(id, TouchPhase.Ended, Visible(e).center);
                    for (int i = 0; i < 5; i++) yield return null;
                    Seen s;
                    Check(Verdict(e) == null && Find("click", out s), "fast tap " + a[1] + ": " + (Verdict(e) ?? "received"));
                    break;
                }
                case "canceltap": { var e = Look(a[1]); if (e != null) { yield return Tap(Visible(e).center, 0.1f, 0, true); Seen s; Check(!Find("click", out s), "a cancelled touch on " + a[1] + " presses nothing"); } break; }
                case "drag":   // from, to, frames, wait before moving
                {
                    var e = Look(a[1]); var f = Look(a[2]);
                    if (e != null && f != null) { yield return Drag(Visible(e).center, Visible(f).center, (int)num(3, 20), 0.1f, num(4, 0)); string bad = Verdict(e); if (bad != null) Fail("drag " + a[1] + ": " + bad); }
                    break;
                }
                case "dragat": yield return Drag(new Vector2(F(a[1]), F(a[2])), new Vector2(F(a[3]), F(a[4])), (int)num(5, 15), num(6, 0.05f), num(7, 0)); break;
                case "dragfrom": { var e = Look(a[1]); if (e != null) { var c = Visible(e).center; yield return Drag(c, c + new Vector2(F(a[2]), F(a[3])), (int)num(4, 15), 0.1f, num(5, 0)); } break; }
                case "canceldrag": { var e = Look(a[1]); if (e != null) { var c = Visible(e).center; yield return Drag(c, c + new Vector2(F(a[2]), F(a[3])), 15, 0.1f, 0, true); } break; }
                case "down": Touch(100 + int.Parse(a[1]), TouchPhase.Began, new Vector2(F(a[2]), F(a[3]))); yield return null; break;
                case "move":
                {
                    int id = 100 + int.Parse(a[1]);
                    var from = _at.ContainsKey(id) ? new Vector2(_at[id].x / Layout.Scale, (Screen.height - _at[id].y) / Layout.Scale) : Vector2.zero;
                    for (int i = 1; i <= 12; i++) { Touch(id, TouchPhase.Moved, Vector2.Lerp(from, new Vector2(F(a[2]), F(a[3])), i / 12f)); yield return null; }
                    break;
                }
                case "up": Touch(100 + int.Parse(a[1]), TouchPhase.Ended, new Vector2(F(a[2]), F(a[3]))); yield return null; yield return null; break;
                case "pinch":   // what, from, to (half the distance between the fingers)
                {
                    var e = Look(a[1]);
                    if (e == null) break;
                    var c = a.Length > 5 ? new Vector2(F(a[4]), F(a[5])) : Visible(e).center;
                    int i1 = _nextId++, i2 = _nextId++;
                    Touch(i1, TouchPhase.Began, c - new Vector2(F(a[2]), 0)); yield return null;
                    Touch(i2, TouchPhase.Began, c + new Vector2(F(a[2]), 0)); yield return null;
                    for (int i = 1; i <= 20; i++) { float d = Mathf.Lerp(F(a[2]), F(a[3]), i / 20f); Touch(i1, TouchPhase.Moved, c - new Vector2(d, 0)); Touch(i2, TouchPhase.Moved, c + new Vector2(d, 0)); yield return null; }
                    Touch(i1, TouchPhase.Ended, c - new Vector2(F(a[3]), 0)); Touch(i2, TouchPhase.Ended, c + new Vector2(F(a[3]), 0));
                    yield return null; yield return null;
                    break;
                }
                case "two":   // both at once
                {
                    var e = Look(a[1]); var f = Look(a[2]);
                    if (e == null || f == null) break;
                    int i1 = _nextId++, i2 = _nextId++;
                    var p = Visible(e).center; var q = Visible(f).center;
                    Touch(i1, TouchPhase.Began, p); Touch(i2, TouchPhase.Began, q);
                    for (int i = 0; i < 5; i++) yield return null;
                    Touch(i1, TouchPhase.Ended, p); Touch(i2, TouchPhase.Ended, q);
                    for (int i = 0; i < 3; i++) yield return null;
                    break;
                }
                case "swipes": yield return SwipeLists(); break;
                case "each": yield return Each(line.Substring(line.IndexOf("each", StringComparison.Ordinal) + 5)); break;   // see TouchDriver.Each.cs
                case "steppers": yield return Steppers(); break;
                case "switches": yield return Switches(); break;
                case "sweep": Sweep(); break;
                case "list": List(); break;
                case "state": Log(State()); _maxFrame = 0; break;
                case "wait": yield return Wait(num(1, 0.5f)); break;
                case "shot": yield return Shot(a[1]); break;
                case "quiet": _quiet = a.Length < 2 || a[1] == "on"; break;
                case "fps": Application.targetFrameRate = int.Parse(a[1]); QualitySettings.vSyncCount = 0; break;
                case "expect":   // a word of the state line
                {
                    string s = State();
                    Check(s.IndexOf(line.Substring(7).Trim(), StringComparison.Ordinal) >= 0, "expect " + line.Substring(7).Trim() + ": " + s);
                    break;
                }
                case "is":   // a number of the game: is projects 1
                {
                    string now = Count(a[1]);
                    Check(now == a[2], a[1] + " is " + now + ", expected " + a[2]);
                    break;
                }
                case "seen": { var e = Look(a[1], false); Check(e != null, "seen " + a[1]); break; }
                case "gone": { var e = Look(a[1], false); Check(e == null, "gone " + a[1]); break; }
                case "simpause":   // simulated: the messages a phone sends when the player leaves the app and comes back
                    Log("simulated pause");
                    foreach (var id in new List<int>(_at.Keys)) Touch(id, TouchPhase.Canceled, new Vector2(_at[id].x / Layout.Scale, (Screen.height - _at[id].y) / Layout.Scale));
                    yield return null;
                    SendMessage("OnApplicationFocus", false); SendMessage("OnApplicationPause", true);
                    yield return Wait(num(1, 0.5f));
                    SendMessage("OnApplicationPause", false); SendMessage("OnApplicationFocus", true);
                    yield return Wait(0.3f);
                    break;
                case "size": Log("simulated window size"); Screen.SetResolution(int.Parse(a[1]), int.Parse(a[2]), FullScreenMode.Windowed); yield return Wait(1); break;
                case "lesson": yield return PlayLesson(a); break;   // how, then to=step body=1 price=2 batch=0 hire=later spend=lean deal=ask
                case "prepare": yield return Prepare(a); break;
                case "years": yield return Years((int)F(a[1]), a.Length > 2 && a[2] == "rich"); break;   // until January of that year
                case "chores": CheckChores(line.Substring(7)); break;
                case "cards": yield return EveryCard(a.Length > 1 ? a[1] : null); break;
                case "walk": yield return Walk(num(1, 240)); break;
                case "die": yield return Die(_line + 1, true); break;      // left the app, then killed; the script goes on in a new start
                case "crash": yield return Die(_line + 1, false); break;   // killed while playing
                case "leave":   // closes the game as a player does; the next start shows the title
                    File.WriteAllText(File_("resume.txt"), (_line + 1).ToString());
                    SaveCover();
                    Log("closed by the player " + State());
                    Application.Quit(0);
                    yield return Wait(8);
                    Fail("the game did not close");
                    break;
                case "quitby":   // presses the button that saves and closes the game; the next start goes on here
                    File.WriteAllText(File_("resume.txt"), (_line + 1).ToString());
                    yield return TapOn(a[1]);
                    SaveCover();
                    yield return Wait(8);
                    Fail("the game did not close by " + a[1]);
                    break;
                case "speedup": yield return SpeedUp(); break;   // these: TouchDriver.Flaws.cs
                case "banner": yield return Banner(); break;
                case "skipstop": yield return SkipStop(); break;
                case "flying": yield return Flying(); break;
                case "switchis": SwitchIs(a[1], a[2] == "on"); break;
                case "weekpress": yield return WeekPress(a[1], a[2], a.Length > 3 && a[3] == "thumb"); break;   // see TouchDriver.Each.cs
                case "remember": File.WriteAllText(File_("remember.txt"), Remembered()); break;
                case "same": { string was = File.Exists(File_("remember.txt")) ? File.ReadAllText(File_("remember.txt")) : "", now = Remembered(); Check(was == now, "as it was: " + was + (was == now ? "" : ", now " + now)); break; }
                case "clear": yield return ClearStage(num(1, 20)); break;
                case "weeks": yield return Weeks((int)F(a[1]), a.Length > 2 ? a[2] : "speed-play"); break;   // number, the button that starts time
                case "monkey": yield return Monkey(F(a[1]), (int)num(2, 1)); break;
                case "quit": Quit(); break;
                default: Fail("unknown command " + a[0]); break;
            }
        }
    }
}
