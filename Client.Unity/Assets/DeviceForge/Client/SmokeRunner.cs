using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using DeviceForge.Client.App;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client
{
    /// <summary>
    /// Scripted run of the built player (-smoke &lt;dir&gt;): plays the guided opening through the real
    /// session and screenshots every screen at several points, then writes smoke_result.json and quits.
    /// -only &lt;Screen&gt; limits the shots to one screen (faster iteration). Logged errors fail the run.
    /// </summary>
    public sealed class SmokeRunner : MonoBehaviour
    {
        public string OutputDir;
        private readonly List<string> _errors = new List<string>();
        private readonly List<string> _checks = new List<string>();
        private int _shot;

        private void OnEnable() { Application.logMessageReceived += OnLog; }
        private void OnDisable() { Application.logMessageReceived -= OnLog; }

        private void OnLog(string condition, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) _errors.Add(type + ": " + condition + "\n" + stack);
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(OutputDir);
            while (!UnityEngine.Rendering.SplashScreen.isFinished) yield return null;
            yield return Wait(0.8f);
            string only = GameApp.Arg("-only");
            var shell = GameApp.I.Shell;
            var g = Session.G;

            // week 0: every screen
            yield return AllScreens(shell, "start", only);

            // the guided opening (§12.2), played through the session
            string err;
            g.StartResearch(TrackId.Cells, out err);
            var p = g.StartPrototype(g.S.Designs[0].Id, out err);
            Session.Changed();
            for (int w = 0; w < 30; w++)
            {
                if (w == 4) g.OrderBatch(p.Id, 10000, false, out err);
                if (p.Stage == (int)ProductStage.Ready && !p.LaunchCommitted) g.CommitLaunch(p.Id, 149, 1, 4000, out err);
                if (g.OnSale(p) && p.Batches.Count == 0 && g.WeeksOfStock(p) < 5) g.OrderBatch(p.Id, 10000, false, out err);
                Session.Step();
                while (shell.ModalOpen) shell.CloseTopModal();
                if (w % 5 == 0) yield return null;
            }
            yield return AllScreens(shell, "wk30", only);

            // a year later
            for (int w = 0; w < 30; w++)
            {
                if (g.OnSale(p) && p.Batches.Count == 0 && g.WeeksOfStock(p) < 5) g.OrderBatch(p.Id, 10000, false, out err);
                Session.Step();
                while (shell.ModalOpen) shell.CloseTopModal();
                if (w % 5 == 0) yield return null;
            }
            yield return AllScreens(shell, "wk60", only);

            // save and load round trip
            bool saved = Session.Save("smoke");
            int weekBefore = Session.G.S.Week;
            bool loaded = Session.Load("smoke");
            _checks.Add((saved && loaded && Session.G.S.Week == weekBefore ? "PASS" : "FAIL") + " save and load round trip");

            Finish();
        }

        private IEnumerator AllScreens(Shell shell, string tag, string only)
        {
            for (int i = 0; i < Shell.RailNames.Length; i++)
            {
                var id = (ScreenId)i;
                if (only != null && !string.Equals(only, id.ToString(), StringComparison.OrdinalIgnoreCase)) continue;
                shell.Show(id);
                shell.RefreshAll();
                yield return Wait(0.75f);
                yield return Shot(tag + "_" + id.ToString().ToLowerInvariant());
            }
        }

        private static IEnumerator Wait(float s) { float t = Time.realtimeSinceStartup + s; while (Time.realtimeSinceStartup < t) yield return null; }

        private IEnumerator Shot(string name)
        {
            yield return null; yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(OutputDir, (++_shot).ToString("00") + "_" + name + ".png"));
            yield return null; yield return null;
        }

        private void Finish()
        {
            bool passed = _errors.Count == 0;
            foreach (var c in _checks) if (c.StartsWith("FAIL")) passed = false;
            var sb = new StringBuilder();
            sb.Append("{\n  \"passed\": ").Append(passed ? "true" : "false").Append(",\n  \"headless\": ").Append(HeadlessTexture != null ? "true" : "false");
            sb.Append(",\n  \"checks\": [");
            for (int i = 0; i < _checks.Count; i++) sb.Append(i > 0 ? ", " : "").Append('"').Append(_checks[i]).Append('"');
            sb.Append("],\n  \"errors\": [");
            for (int i = 0; i < Math.Min(20, _errors.Count); i++) sb.Append(i > 0 ? ",\n    " : "\n    ").Append('"').Append(_errors[i].Replace("\\", "/").Replace("\"", "'").Replace("\n", " | ").Replace("\r", "")).Append('"');
            sb.Append("]\n}\n");
            File.WriteAllText(Path.Combine(OutputDir, "smoke_result.json"), sb.ToString());
            Application.Quit(passed ? 0 : 1);
        }

        /// <summary>With no display (screen off or locked) the UI panel is drawn through a texture so screenshots still show it.</summary>
        public static void EnableHeadlessHudIfNoDisplay(PanelSettings panel)
        {
            if (HeadlessTexture != null || Display.displays[0].renderingWidth > 0) return;
            HeadlessTexture = new RenderTexture(Mathf.Max(64, Screen.width), Mathf.Max(64, Screen.height), 24, RenderTextureFormat.ARGB32);
            HeadlessTexture.Create();
            panel.targetTexture = HeadlessTexture;
            panel.clearColor = true;
            panel.colorClearValue = new Color(0, 0, 0, 0);
        }

        public static RenderTexture HeadlessTexture { get; private set; }

        private void OnGUI()
        {
            if (HeadlessTexture == null || Event.current.type != EventType.Repaint) return;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), HeadlessTexture, ScaleMode.StretchToFill, true);
        }
    }
}
