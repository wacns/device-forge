using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.App
{
    /// <summary>
    /// What a real phone can tell that no test on a desk can: behind five taps on the version line in Settings. It shows the
    /// screen as the game sees it, the frame time, what the finger did last and the last errors; it can check itself and copy
    /// it all as text. Nothing is sent anywhere, and no folder or device name is in it.
    /// </summary>
    public static class Diagnostics
    {
        private static readonly List<string> Errors = new List<string>();
        private static readonly Queue<string> Touches = new Queue<string>();
        private static float _worst, _sum;
        private static int _frames;

        [AppInit(-90)]
        private static void Init(Shell shell)
        {
            Application.logMessageReceived += (text, stack, type) =>
            {
                if (type == LogType.Log) return;
                string line = type + ": " + (text ?? "").Split('\n')[0];
                if (Errors.Count > 0 && Errors[Errors.Count - 1] == line) return;
                Errors.Add(line);
                if (Errors.Count > 20) Errors.RemoveAt(0);
            };
            Finger.WentDown += (id, at) => Note("down " + At(at));
            Finger.Ended += id => { var d = Finger.Offset(id); Note((Finger.Cancelled(id) ? "taken away" : Finger.Moved(id) ? "swipe" : "lifted") + " after " + At(d)); };
            Finger.Pressed += name => Note("pressed " + (name.Length > 0 ? name : "a control without a name"));
            shell.Root.schedule.Execute(() =>
            {
                float dt = Time.unscaledDeltaTime;
                _frames++; _sum += dt;
                if (dt > _worst && dt < 5) _worst = dt;
            }).Every(0);
        }

        private static string At(Vector2 v) { return Mathf.RoundToInt(v.x) + "," + Mathf.RoundToInt(v.y); }

        private static void Note(string s)
        {
            Touches.Enqueue(Time.unscaledTime.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " " + s);
            while (Touches.Count > 24) Touches.Dequeue();
        }

        /// <summary>The version in small letters at the end of the settings.</summary>
        internal static VisualElement VersionLine(Shell shell)
        {
            var l = new VisualElement { name = "version-line" };
            l.style.minHeight = 44;
            l.style.justifyContent = Justify.Center;
            l.Add(Kit.Dim("Solderline " + Application.version, Theme.FsTiny));
            int taps = 0;
            float last = -10;
            Kit.Click(l, () =>
            {
                taps = Time.unscaledTime - last < 1.2f ? taps + 1 : 1;
                last = Time.unscaledTime;
                if (taps >= 5) { taps = 0; Open(shell); }
            });
            return l;
        }

        public static string Report()
        {
            var sb = new StringBuilder();
            var sa = Screen.safeArea;
            sb.Append("Solderline ").Append(Application.version).Append(", ").Append(Application.platform).Append(", Unity ").Append(Application.unityVersion);
            sb.Append("\nLayout: ").Append(Layout.Describe());
            sb.Append("\nScreen: ").Append(Screen.width).Append("x").Append(Screen.height).Append(", dpi ").Append(Screen.dpi.ToString("0")).Append(", safe ").Append(sa.x.ToString("0")).Append(",").Append(sa.y.ToString("0"))
                .Append(" ").Append(sa.width.ToString("0")).Append("x").Append(sa.height.ToString("0")).Append(", ").Append(Screen.orientation);
            if (_frames > 0) sb.Append("\nFrames: ").Append((_sum / _frames * 1000).ToString("0.0")).Append(" ms on average, slowest ").Append((_worst * 1000).ToString("0")).Append(" ms");
            sb.Append("\nMemory: ").Append(UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong() / (1024 * 1024)).Append(" MB");
            var g = Session.G;
            if (g != null) sb.Append("\nGame: week ").Append(g.S.Week).Append(", save version ").Append(g.S.SaveVersion).Append(", lesson ").Append(g.TutorialOn ? Tutorial.Lesson.StepId : "off");
            sb.Append("\nPictures missing: ").Append(Art.MissingCount);
            foreach (var m in Art.Missing) sb.Append("\n  ").Append(m);
            sb.Append("\nErrors: ").Append(Errors.Count == 0 ? "none" : "");
            foreach (var e in Errors) sb.Append("\n  ").Append(e);
            sb.Append("\nLast touches:");
            foreach (var t in Touches) sb.Append("\n  ").Append(t);
            return sb.ToString();
        }

        public static void Open(Shell shell)
        {
            using (Theme.Use(World.Sheet))
            {
                var text = Kit.Text(Report(), Theme.FsTiny);
                text.name = "diag-text";
                string all = text.text;
                VisualElement card = null;
                var test = new SheetAction("Test", () => { text.text = all = SelfTest() + "\n\n" + Report(); });
                var copy = new SheetAction("Copy", () => { GUIUtility.systemCopyBuffer = all; shell.Toast("Copied", Theme.Lime, "icons/state_ok"); }, Kit.BtnKind.Primary);
                card = shell.OpenSheet("Under the hood", text, 760, true, test, copy);
                test.Button.name = "diag-test";
                copy.Button.name = "diag-copy";
            }
        }

        // ---------------------------------------------------------------- the self-test: what can break on a device only

        /// <summary>Checks that need the real device: pictures in the build, the save folder, JSON, number entry, a year of play in every start.</summary>
        public static string SelfTest()
        {
            var sb = new StringBuilder("Self-test");
            int bad = 0;
            Action<string, Func<string>> check = (what, f) =>
            {
                string error;
                try { error = f(); }
                catch (Exception e) { error = e.GetType().Name + ": " + e.Message; }
                if (error != null) bad++;
                sb.Append("\n  ").Append(error == null ? "ok    " : "BAD   ").Append(what).Append(error == null ? "" : ": " + error);
            };
            check("typed numbers", () =>
            {
                string[] text = { "2,1", "2.1", "1,000", "20k", "\u0662\u066B\u0661", "$149" };
                float[] want = { 2.1f, 2.1f, 1000, 20000, 2.1f, 149 };
                for (int i = 0; i < text.Length; i++)
                {
                    float v;
                    if (!Kit.ParseNumber(text[i], i < 2 || i == 4, out v) || !Mathf.Approximately(v, want[i])) return "\"" + text[i] + "\" was read as " + v;
                }
                return null;
            });
            check("pictures of all parts", () =>
            {
                int n = 0;
                string first = null;
                Action<string> look = key => { if (!string.IsNullOrEmpty(key) && !Art.Has(key)) { n++; first = first ?? key; } };
                for (int l = 0; l < Lines.Count; l++)
                    for (int k = 1; ; k++) { var gen = Lines.Gen((LineId)l, k); if (gen == null) break; look(gen.Picture); }
                foreach (var x in Lines.Extras) look(x.Picture);
                foreach (var c in Defs.Chapters) look(c.Picture);
                return n == 0 ? null : n + " missing, first " + first;
            });
            check("saves", () =>
            {
                string dir = Session.Dir, file = Path.Combine(dir, "selftest.tmp");
                Directory.CreateDirectory(dir);
                var g = Game.NewGame(new NewGameOptions { Seed = 7, StartYear = 2016 });
                for (int i = 0; i < 26; i++) g.Tick();
                File.WriteAllText(file, JsonUtility.ToJson(g.S));
                var back = Game.FromState(JsonUtility.FromJson<GameState>(File.ReadAllText(file)));
                File.Delete(file);
                if (back.S.Week != g.S.Week || Math.Abs(back.Rp - g.Rp) > 1e-6 || back.Team().Count != g.Team().Count) return "a saved game came back different";
                back.Tick(); g.Tick();
                return Math.Abs(back.S.Cash - g.S.Cash) > 0.01 ? "the loaded game plays on differently" : null;
            });
            foreach (int year in new[] { 2000, 2007, 2016 })
            {
                int y = year;
                check("a year from " + y, () => { var g = Game.NewGame(new NewGameOptions { Seed = 11, StartYear = y }); for (int i = 0; i < 52; i++) g.Tick(); return null; });
            }
            sb.Append(bad == 0 ? "\nAll good." : "\n" + bad + " bad.");
            return sb.ToString();
        }
    }
}
