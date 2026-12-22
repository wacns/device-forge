using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using DeviceForge.Client.App;
using DeviceForge.Client.Screens;
using DeviceForge.Client.Tutorial;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client
{
    /// <summary>
    /// Test hook for tools/kill-test.ps1: "-killtest dir" runs the game exactly as a player starts it (load, resume, saves
    /// on suspend), only with its files in dir, and takes commands from dir/cmd.txt so the script can kill the process at a
    /// chosen point and look at what comes back. It does nothing without the argument.
    /// </summary>
    public sealed class KillTest : MonoBehaviour
    {
        private string _dir;

        /// <summary>Points the saves at the test folder. Before the save is loaded.</summary>
        public static string Prepare(PanelSettings panel)
        {
            string dir = GameApp.Arg("-killtest");
            if (dir == null) return null;
            Directory.CreateDirectory(dir);
            Session.OverrideSaveDir = Path.Combine(dir, "saves");
            ResumeState.OverrideDir = dir;
            SmokeRunner.EnableHeadlessHudIfNoDisplay(panel);
            return dir;
        }

        public static void Attach(GameObject host, string dir) { if (dir != null) host.AddComponent<KillTest>()._dir = dir; }

        private IEnumerator Start()
        {
            string cmd = Path.Combine(_dir, "cmd.txt");
            yield return new WaitForSecondsRealtime(1f);
            yield return LessonUp();
            Report("start");
            while (true)
            {
                yield return null;
                if (!File.Exists(cmd)) continue;
                string[] lines;
                try { lines = File.ReadAllLines(cmd); File.Delete(cmd); }
                catch (IOException) { continue; }   // still being written
                foreach (var l in lines)
                {
                    var a = l.Trim().Split(' ');
                    int n = a.Length > 1 && int.TryParse(a[1], out var v) ? v : 0;
                    var shell = GameApp.I.Shell;
                    var bench = shell.CurrentScreen as BenchScreen;
                    switch (a[0])
                    {
                        case "new": shell.CloseTopModal(); Session.NewGame(42, "Pip & Co.", 0); break;
                        case "screen": shell.Show((ScreenId)n); break;
                        case "design": Session.SelectedDesignId = Editable(); break;
                        case "product": Session.SelectedProductId = OnSale(); break;
                        case "tab": if (bench != null) bench.ResumeTab = n; break;
                        case "edit": if (bench != null) bench.DevState("edited"); break;
                        case "price": Session.G.SetPrice(OnSale(), Session.G.ProductById(OnSale()).Price - 1); Session.Changed(); break;
                        case "play": Session.SetSpeed(n); break;
                        case "menu": Flows.OpenMenu(shell); break;
                        case "suspend": SendMessage("OnApplicationPause", true); break;   // what a phone sends before it may kill the app
                        case "touch": using (var e = PointerDownEvent.GetPooled()) { e.target = shell.Content; shell.Content.SendEvent(e); } break;
                        case "shot": ScreenCapture.CaptureScreenshot(Path.Combine(_dir, a[1] + ".png")); break;
                        case "saveloop": yield return SaveLoop(shell); break;
                        case "lesson":   // plays the lesson by taps until a step is up ("lesson done" plays up to the last one)
                            _lesson = "";
                            yield return LessonDriver.Play(LessonDriver.How.Tap, line => _lesson += line + " | ", null, 150, a.Length > 1 ? a[1] : null);
                            break;
                    }
                    yield return new WaitForSecondsRealtime(0.5f);
                }
                Report("done");
            }
        }

        private string _lesson = "";

        /// <summary>After a restart in the middle of a lesson: waits for its step to be back on screen.</summary>
        private static IEnumerator LessonUp()
        {
            float until = Time.realtimeSinceStartup + 8f;
            while (Session.G != null && Session.G.TutorialOn && Lesson.StepId.Length == 0 && Time.realtimeSinceStartup < until) yield return null;
        }

        private static int Editable()
        {
            foreach (var d in Session.G.S.Designs) if (d.Owner < 0 && !d.Locked) return d.Id;
            foreach (var d in Session.G.S.Designs) if (d.Owner < 0) return Session.G.Duplicate(d.Id).Id;
            return -1;
        }

        private static int OnSale()
        {
            foreach (var p in Session.G.S.Products) if (p.Owner < 0 && p.Stage == (int)ProductStage.OnSale) return p.Id;
            return -1;
        }

        /// <summary>Saves over and over until the process is killed: progress.txt holds the last save known to be complete.</summary>
        private IEnumerator SaveLoop(Shell shell)
        {
            var g = Session.G;
            while (true)
            {
                for (int i = 0; i < 10; i++)
                {
                    g.S.Cash += 1;
                    if (Session.Save("auto_latest")) { ResumeState.Write(shell); File.WriteAllText(Path.Combine(_dir, "progress.txt"), g.S.Cash.ToString("R", CultureInfo.InvariantCulture)); }
                }
                yield return null;
            }
        }

        private void Report(string what)
        {
            var g = Session.G;
            var shell = GameApp.I.Shell;
            var sb = new StringBuilder("event=" + what);
            sb.Append("\nscreen=").Append(shell.Current).Append("\nmodal=").Append(shell.ModalOpen).Append("\nspeed=").Append(Session.Speed);
            sb.Append("\nfallback=").Append(Session.LoadedFallback);
            var line = shell.Root.Q("resume-line");
            sb.Append("\nline=").Append(line != null ? line.Q<Label>().text : "");
            sb.Append("\ntoast=");
            shell.ToastLayer.Query<Label>().ForEach(l => sb.Append(l.text));
            sb.Append("\nstep=").Append(Lesson.StepId).Append("\nlesson=").Append(_lesson.Replace("\n", " ")).Append("\ntutorial=").Append(g != null && g.TutorialOn);
            if (g != null)
            {
                var d = g.DesignById(Session.SelectedDesignId);
                var bench = shell.CurrentScreen as BenchScreen;
                sb.Append("\nweek=").Append(g.S.Week).Append("\ncash=").Append(g.S.Cash.ToString("R", CultureInfo.InvariantCulture));
                sb.Append("\ndesign=").Append(Session.SelectedDesignId).Append("\nproduct=").Append(Session.SelectedProductId);
                sb.Append("\ntab=").Append(bench != null ? bench.ResumeTab : -1);
                sb.Append("\nthickness=").Append(d != null ? d.T.ToString("0.##", CultureInfo.InvariantCulture) : "");
            }
            string file = Path.Combine(_dir, "state.txt");
            File.WriteAllText(file + ".tmp", sb.ToString());
            if (File.Exists(file)) File.Delete(file);
            File.Move(file + ".tmp", file);
        }

        private void OnGUI()
        {
            var t = SmokeRunner.HeadlessTexture;
            if (t != null && Event.current.type == EventType.Repaint) GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), t, ScaleMode.StretchToFill, true);
        }
    }
}
