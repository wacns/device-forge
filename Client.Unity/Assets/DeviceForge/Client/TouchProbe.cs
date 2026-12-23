using System;
using System.Globalization;
using System.IO;
using System.Text;
using DeviceForge.Client.App;
using DeviceForge.Client.Tutorial;
using DeviceForge.Client.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client
{
    /// <summary>
    /// Test hook for the iPhone simulator (tools/iossim): with the environment variable DEVICEFORGE_PROBE set, a normal run writes
    /// persistentDataPath/probe.json five times a second: the screen, the lesson step, where its lit controls are and which
    /// touches arrived. The UI test outside the app reads it and touches those places through iOS. It sends no input itself
    /// and does nothing without the variable.
    /// </summary>
    public sealed class TouchProbe : MonoBehaviour
    {
        private int _downs, _ups, _cancels, _clicks;
        private string _last = "";
        private VisualElement _hooked;
        private float _next;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Attach()
        {
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DEVICEFORGE_PROBE"))) return;
            var go = new GameObject("TouchProbe");
            DontDestroyOnLoad(go);
            go.AddComponent<TouchProbe>();
        }

        private static string F(float v) { return v.ToString("0.####", CultureInfo.InvariantCulture); }
        private static string Q(string s) { return "\"" + (s ?? "").Replace("\\", "/").Replace("\"", "'").Replace("\n", " ") + "\""; }

        private void Note(string what, Vector2 at, int id, object target)
        {
            var e = target as VisualElement;
            string path = "";
            for (int i = 0; e != null && i < 6; e = e.hierarchy.parent, i++) path += (path.Length > 0 ? " < " : "") + (string.IsNullOrEmpty(e.name) ? e.GetType().Name : e.name);
            _last = what + " " + F(at.x / Layout.Canvas.x) + "," + F(at.y / Layout.Canvas.y) + " id" + id + " " + path;
            Debug.Log("[Probe] " + _last);
        }

        private void Hook(VisualElement root)
        {
            _hooked = root;
            root.RegisterCallback<PointerDownEvent>(e => { _downs++; Note("down", e.position, e.pointerId, e.target); }, TrickleDown.TrickleDown);
            root.RegisterCallback<PointerUpEvent>(e => { _ups++; Note("up", e.position, e.pointerId, e.target); }, TrickleDown.TrickleDown);
            root.RegisterCallback<PointerCancelEvent>(e => { _cancels++; Note("cancel", e.position, e.pointerId, e.target); }, TrickleDown.TrickleDown);
            root.RegisterCallback<ClickEvent>(e => { _clicks++; Note("click", e.position, e.pointerId, e.target); }, TrickleDown.TrickleDown);
        }

        private void Update()
        {
            if (Time.realtimeSinceStartup < _next || GameApp.I == null || GameApp.I.Shell == null) return;
            _next = Time.realtimeSinceStartup + 0.2f;
            var shell = GameApp.I.Shell;
            var root = shell.Root.panel?.visualTree;
            if (root == null) return;
            if (_hooked != root) Hook(root);

            var sb = new StringBuilder("{");
            sb.Append("\"t\":").Append(F(Time.realtimeSinceStartup)).Append(",\"fps\":").Append(F(1f / Mathf.Max(0.001f, Time.smoothDeltaTime)));
            sb.Append(",\"layout\":").Append(Q(Layout.Describe())).Append(",\"orientation\":").Append(Q(Screen.orientation.ToString()));
            sb.Append(",\"screen\":").Append(Q(shell.Current.ToString())).Append(",\"modal\":").Append(shell.ModalOpen ? "true" : "false");
            sb.Append(",\"week\":").Append(Session.G != null ? Session.G.S.Week : -1);
            sb.Append(",\"lesson\":").Append(Lesson.Active ? "true" : "false").Append(",\"step\":").Append(Q(Lesson.StepId));
            sb.Append(",\"showing\":").Append(Lesson.Showing ? "true" : "false").Append(",\"resting\":").Append(Lesson.Resting ? "true" : "false");
            var s = Lesson.Step;
            bool waits = s == null || (s.On != LessonPlace.Card && (s.Targets == null || s.Clock == LessonClock.Runs));
            sb.Append(",\"waits\":").Append(waits ? "true" : "false").Append(",\"drag\":").Append(s != null && s.Gesture == Gesture.Drag ? "true" : "false");
            sb.Append(",\"targets\":[");
            int n = 0;
            if (Lesson.Active && s != null)
            {
                if (s.On == LessonPlace.Card) Put(sb, ref n, "name-ok", shell.Root.Q("name-ok"));
                else if (s.Gesture == Gesture.Drag) foreach (var h in Lesson.Hits) Put(sb, ref n, h.Name, h.World);
                else
                {
                    // where the lesson's hand points, as LessonDriver picks it
                    var c = Lesson.Context;
                    LessonTargets.Hit hit;
                    if (s.Leave.Length > 0) Put(sb, ref n, "lesson-help", shell.Root.Q("lesson-help"));   // a step that asks for nothing more: its own button goes on
                    var hands = s.Hands != null ? s.Hands(c) : s.Targets != null ? s.Targets(c) : new string[0];
                    if (hands.Length > 0 && LessonTargets.Find(shell, hands[Mathf.Min(hands.Length - 1, hands.Length == 3 ? 1 : 0)], out hit)) Put(sb, ref n, hit.Name, hit.World);
                    foreach (var h in Lesson.Hits) Put(sb, ref n, h.Name, h.World);
                }
            }
            sb.Append("],\"named\":[");
            n = 0;
            foreach (var id in (ScreenId[])Enum.GetValues(typeof(ScreenId))) Put(sb, ref n, "rail-" + id, shell.Root.Q("rail-" + id));
            foreach (var id in new[] { "lesson-skip", "lesson-go", "lesson-stay", "intro-ok", "setpiece-skip", "sheet-close" }) Put(sb, ref n, id, shell.Root.Q(id));
            // the main button of the sheet, card or set piece on top
            sb.Append("],\"primary\":[");
            n = 0;
            var top = shell.TopModal;
            if (top != null) top.Query<VisualElement>(className: "df-btn--primary").ForEach(b => { if (b.enabledInHierarchy) Put(sb, ref n, string.IsNullOrEmpty(b.name) ? (b is Button t ? t.text : "button") : b.name, b); });
            sb.Append("],\"scrolls\":[");
            n = 0;
            shell.Root.Query<ScrollView>().ForEach(v =>
            {
                if (!LessonTargets.Usable(v) || !LessonTargets.OnTop(shell, v) || v.contentContainer.layout.height <= v.contentViewport.layout.height + 4) return;
                Put(sb, ref n, (string.IsNullOrEmpty(v.name) ? "scroll" : v.name) + "@" + F(v.scrollOffset.y), v.worldBound);
            });
            sb.Append("],\"downs\":").Append(_downs).Append(",\"ups\":").Append(_ups).Append(",\"cancels\":").Append(_cancels).Append(",\"clicks\":").Append(_clicks);
            sb.Append(",\"last\":").Append(Q(_last)).Append('}');
            string file = Path.Combine(Application.persistentDataPath, "probe.json");
            try
            {
                File.WriteAllText(file + ".tmp", sb.ToString());
                if (File.Exists(file)) File.Delete(file);
                File.Move(file + ".tmp", file);
            }
            catch (IOException) { }   // being read
        }

        private static void Put(StringBuilder sb, ref int n, string name, VisualElement e) { if (LessonTargets.Usable(e)) Put(sb, ref n, name, e.worldBound); }

        /// <summary>Centre and size as fractions of the whole screen, so the test needs no scale.</summary>
        private static void Put(StringBuilder sb, ref int n, string name, Rect r)
        {
            sb.Append(n++ > 0 ? "," : "").Append("{\"n\":").Append(Q(name)).Append(",\"x\":").Append(F(r.center.x / Layout.Canvas.x)).Append(",\"y\":").Append(F(r.center.y / Layout.Canvas.y))
              .Append(",\"w\":").Append(F(r.width / Layout.Canvas.x)).Append(",\"h\":").Append(F(r.height / Layout.Canvas.y)).Append('}');
        }
    }
}
