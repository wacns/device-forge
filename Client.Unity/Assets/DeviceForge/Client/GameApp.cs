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

        private void Start()
        {
            string smokeDir = Arg("-smoke");
            if (smokeDir != null) SmokeRunner.EnableHeadlessHudIfNoDisplay(Document.panelSettings);
            var root = Document.rootVisualElement;
            root.styleSheets.Add(Style);
            var screen = new VisualElement();
            screen.AddToClassList("screen");
            screen.style.flexGrow = 1;
            var title = new Label("DeviceForge");
            title.AddToClassList("title");
            var sub = new Label("pipeline check: " + DeviceForge.Core.CoreInfo.Name);
            sub.AddToClassList("sub");
            screen.Add(title);
            screen.Add(sub);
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
