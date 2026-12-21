using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client
{
    /// <summary>Entry point. Builds the UI from code and starts the scripted run when asked (-smoke &lt;dir&gt;).</summary>
    public sealed class GameApp : MonoBehaviour
    {
        public UIDocument Document;
        public StyleSheet Style;
        public Material BodyMaterial, GlassMaterial, ScreenMaterial;

        private void Start()
        {
            string smokeDir = Arg("-smoke");
            if (smokeDir != null) SmokeRunner.EnableHeadlessHudIfNoDisplay(Document.panelSettings);
            var root = Document.rootVisualElement;
            root.styleSheets.Add(Style);

            ScreenMaterial.SetTexture("_BaseMap", DevicePreview.Wallpaper(256, 512, new Color(0.10f, 0.12f, 0.35f), new Color(0.02f, 0.02f, 0.06f)));
            var preview = DevicePreview.Create(BodyMaterial, ScreenMaterial, GlassMaterial, 1000, 1000);

            var screen = new VisualElement();
            screen.AddToClassList("screen");
            screen.style.flexDirection = FlexDirection.Row;
            var stage = DevicePreview.View(preview.Target);
            stage.AddToClassList("stage");
            var side = new VisualElement();
            side.AddToClassList("side");
            var title = new Label("NOVA ONE");
            title.AddToClassList("title");
            Fonts.ApplyDisplayBold(title);
            var sub = new Label("Mainstream smartphone  ·  Spike: procedural device");
            sub.AddToClassList("sub");
            Fonts.ApplyBody(sub);
            side.Add(title);
            side.Add(sub);
            screen.Add(stage);
            screen.Add(side);
            root.Add(screen);
            if (smokeDir != null)
            {
                var runner = gameObject.AddComponent<SmokeRunner>();
                runner.OutputDir = smokeDir;
            }
        }

        public static string Arg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
            return null;
        }
    }
}
