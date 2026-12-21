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

            bool extras = only == null || string.Equals(only, "extras", StringComparison.OrdinalIgnoreCase);
            if (only != null && extras) only = "-";   // -only extras: just the modals and set pieces

            if (extras && GameApp.I.Preview != null)
            {
                // the bench with the shell in x-ray (the transparent device materials must survive the player build)
                CloseAll(shell);
                shell.Show(ScreenId.Bench);
                shell.RefreshAll();
                yield return Wait(0.4f);   // let the Bench push its design (and its own x-ray state) first
                GameApp.I.Preview.XRay = true;
                yield return Wait(1.0f);
                yield return Shot("bench_xray");
                GameApp.I.Preview.XRay = false;
                yield return Wait(0.4f);
            }

            // the guided opening (§12.2), played through the session
            string err;
            g.StartResearch(TrackId.Cells, out err);
            var p = g.StartPrototype(g.S.Designs[0].Id, out err);
            Session.Changed();
            if (extras)
            {
                yield return Modal(shell, "modal_launch", Flows.OpenLaunch, p.Id);
                yield return Modal(shell, "modal_order", Flows.OpenOrder, p.Id);
            }
            for (int w = 0; w < 30; w++)
            {
                if (w == 4) g.OrderBatch(p.Id, 10000, false, out err);
                if (p.Stage == (int)ProductStage.Ready && !p.LaunchCommitted)
                {
                    if (extras && !_done.Contains("poweron"))
                        yield return Piece(shell, "poweron", "setpiece_poweron", () => SetPieces.PowerOn.Play(shell, p.Id), 2.8f, false);
                    g.CommitLaunch(p.Id, 149, 1, 4000, out err);
                }
                if (g.OnSale(p) && p.Batches.Count == 0 && g.WeeksOfStock(p) < 5) g.OrderBatch(p.Id, 10000, false, out err);
                Session.Step();
                CloseAll(shell);
                if (extras) yield return Moments(shell, g, p);
                if (w % 5 == 0) yield return null;
            }
            yield return AllScreens(shell, "wk30", only);

            // a year later
            for (int w = 0; w < 30; w++)
            {
                if (g.OnSale(p) && p.Batches.Count == 0 && g.WeeksOfStock(p) < 5) g.OrderBatch(p.Id, 10000, false, out err);
                Session.Step();
                CloseAll(shell);
                if (extras) yield return Moments(shell, g, p);
                if (w % 5 == 0) yield return null;
            }
            yield return AllScreens(shell, "wk60", only);

            if (extras)
            {
                if (g.S.Years.Count > 0)
                {
                    // the report is paged by clicks: shoot all four pages
                    yield return Piece(shell, "yearend", "setpiece_yearend_p1", () => { if (Flows.OpenYearEnd == null) return false; Flows.OpenYearEnd(shell); return SetPieces.SetPiece.IsOpen; }, 2.5f, false, 3);
                }
                else _checks.Add("FAIL year-end report: no year closed by week 60");
                if (g.LastAwards.Count > 0)
                    yield return Piece(shell, "exponight", "setpiece_exponight", () => SetPieces.ExpoNight.Play(shell), 5f, false);
                yield return Piece(shell, "tierup", "setpiece_tierup", () => { SetPieces.TierUp.Play(shell, 1, 2, null); return SetPieces.SetPiece.IsOpen; }, 2.6f, false);
                foreach (var need in new[] { "modal_launch", "modal_order", "poweron", "launch", "reviewreveal", "reviews", "dilemma", "offer" })
                    if (!_done.Contains(need)) _checks.Add("FAIL never reached: " + need);
            }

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
                CloseAll(shell);
                shell.Show(id);
                shell.RefreshAll();
                yield return Wait(0.75f);
                yield return Shot(tag + "_" + id.ToString().ToLowerInvariant());
            }
        }

        private readonly HashSet<string> _done = new HashSet<string>();

        private static void CloseAll(Shell shell)
        {
            int guard = 0;
            while (shell.ModalOpen && guard++ < 20) shell.CloseTopModal();
        }

        /// <summary>The moments that only happen mid-run: shot the first time each one is reachable.</summary>
        private IEnumerator Moments(Shell shell, Game g, Product p)
        {
            if (!_done.Contains("launch") && p.Review != null && p.LaunchWeek >= 0)
            {
                yield return Piece(shell, "launch", "setpiece_launch", () => SetPieces.LaunchShow.PlayNow(shell, p.Id), 3.6f, false);
                yield return Piece(shell, "reviewreveal", "setpiece_review_reveal", () => SetPieces.ReviewReveal.Play(shell, p.Id), 8.5f, false);
                yield return Modal(shell, "reviews", Flows.OpenReview, p.Id, 1.6f);
            }
            if (!_done.Contains("dilemma") && g.S.Dilemmas.Count > 0)
                yield return Modal(shell, "dilemma", Flows.OpenDilemma, g.S.Dilemmas[0].Id);
            if (!_done.Contains("offer"))
            {
                Offer open = null;
                foreach (var o in g.S.Offers) if (!o.Accepted) { open = o; break; }
                if (open != null)
                {
                    _done.Add("offer");
                    CloseAll(shell);
                    Screens.OffersScreen.Focus(shell, open.Id);
                    shell.RefreshAll();
                    yield return Wait(1.0f);
                    yield return Shot("dealdesk_offer");
                    _checks.Add("PASS deal desk with an offer selected");
                }
            }
            if (!_done.Contains("expoinvite") && g.S.ExpoInviteOpen)
            {
                _done.Add("expoinvite");
                CloseAll(shell);
                Screens.ExpoInvite.Open(shell);
                yield return Wait(1.0f);
                yield return Shot("modal_expo_invite");
                CloseAll(shell);
            }
        }

        /// <summary>Opens a modal through its Flows entry point, screenshots it and closes it.</summary>
        private IEnumerator Modal(Shell shell, string key, Action<Shell, int> open, int id, float wait = 1.0f)
        {
            _done.Add(key);
            CloseAll(shell);
            if (open == null) { _checks.Add("FAIL " + key + ": its Flows entry point is not installed"); yield break; }
            open(shell, id);
            bool shown = shell.ModalOpen;
            yield return Wait(wait);
            yield return Shot(key.StartsWith("modal_") ? key : "modal_" + key);
            _checks.Add((shown ? "PASS " : "FAIL ") + key + (shown ? " opened" : " did not open a modal"));
            CloseAll(shell);
            yield return null;
        }

        /// <summary>
        /// Plays a set piece (they are off in smoke runs unless allowed for this call), waits into it,
        /// optionally skips to its end state, screenshots it and closes it, so nothing waits for a click.
        /// </summary>
        private IEnumerator Piece(Shell shell, string key, string shot, Func<bool> play, float wait, bool skip, int clickPages = 0)
        {
            _done.Add(key);
            CloseAll(shell);
            float until = Time.realtimeSinceStartup + 2f;
            while (SetPieces.SetPiece.IsOpen && Time.realtimeSinceStartup < until) { SetPieces.SetPiece.Current?.Close(); yield return null; }
            SetPieces.SetPiece.SmokeAllow = true;
            bool ran;
            try { ran = play(); }
            catch (Exception e) { Debug.LogException(e); ran = false; }
            finally { SetPieces.SetPiece.SmokeAllow = false; }
            if (!ran || SetPieces.SetPiece.Current == null) { _checks.Add("FAIL set piece " + key + " did not open a stage"); CloseAll(shell); yield break; }
            yield return Wait(wait);
            if (skip) { var st = SetPieces.SetPiece.Current; if (st != null) st.Skip(); yield return Wait(0.6f); }
            yield return Shot(shot);
            for (int pg = 0; pg < clickPages; pg++)
            {
                var st = SetPieces.SetPiece.Current;
                if (st == null || st.Root.childCount == 0) { _checks.Add("FAIL set piece " + key + " closed before page " + (pg + 2)); break; }
                var target = st.Root[0];
                using (var e = ClickEvent.GetPooled()) { e.target = target; target.SendEvent(e); }
                yield return Wait(1.8f);
                yield return Shot(shot.Replace("_p1", "_p" + (pg + 2)));
            }
            _checks.Add("PASS set piece " + key);
            CloseAll(shell);
            yield return Wait(0.3f);
        }

        private static IEnumerator Wait(float s) { float t = Time.realtimeSinceStartup + s; while (Time.realtimeSinceStartup < t) yield return null; }

        private IEnumerator Shot(string name)
        {
            GameApp.I.Shell.ToastLayer.Clear();   // toasts from the fast-forwarded weeks would cover the bottom right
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
