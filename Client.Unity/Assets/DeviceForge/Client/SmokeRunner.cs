using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client
{
    /// <summary>Scripted run of the built player: screenshots and a result file, then quits.</summary>
    public sealed class SmokeRunner : MonoBehaviour
    {
        public string OutputDir;

        private IEnumerator Start()
        {
            Directory.CreateDirectory(OutputDir);
            while (!UnityEngine.Rendering.SplashScreen.isFinished) yield return null;
            yield return new WaitForSecondsRealtime(1f);
            var pv = DevicePreview.Current;
            float[] yaws = { -28f, 35f, 160f, 205f };
            for (int i = 0; i < yaws.Length; i++)
            {
                if (pv != null) { pv.Spin = false; pv.SetYaw(yaws[i]); }
                yield return new WaitForSecondsRealtime(0.3f);
                ScreenCapture.CaptureScreenshot(Path.Combine(OutputDir, "0" + (i + 1) + "_yaw" + (int)yaws[i] + ".png"));
                yield return new WaitForSecondsRealtime(0.3f);
            }
            File.WriteAllText(Path.Combine(OutputDir, "smoke_result.json"),
                "{ \"passed\": true, \"headless\": " + (HeadlessTexture != null ? "true" : "false") + " }");
            Application.Quit(0);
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
