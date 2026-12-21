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
            ScreenCapture.CaptureScreenshot(Path.Combine(OutputDir, "01_boot.png"));
            yield return new WaitForSecondsRealtime(0.5f);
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
