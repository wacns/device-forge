using System;
using System.IO;
using DeviceForge.Client;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace DeviceForge.EditorTools
{
    /// <summary>
    /// Creates every asset the game needs (UI panel, the one scene) from code and builds the player,
    /// so the project can be rebuilt from source without hand-editing in the editor:
    ///   Unity -batchmode -quit -projectPath Client.Unity -executeMethod DeviceForge.EditorTools.ProjectBuild.SetupAndBuildWindows
    /// </summary>
    public static class ProjectBuild
    {
        private const string Root = "Assets/DeviceForge";
        private const string ScenePath = Root + "/Scenes/Main.unity";

        public static string ApplyVersion()
        {
            string file = Path.GetFullPath(Path.Combine(Application.dataPath, "../../VERSION"));
            if (!File.Exists(file)) throw new Exception("VERSION file not found at " + file);
            string version = File.ReadAllText(file).Trim();
            string[] parts = version.Split('.');
            int major, minor, patch;
            if (parts.Length != 3 || !int.TryParse(parts[0], out major) || !int.TryParse(parts[1], out minor) || !int.TryParse(parts[2], out patch)
                || minor > 99 || patch > 99)
                throw new Exception("VERSION must look like 1.2.3 with minor and patch below 100, got '" + version + "'.");
            int code = major * 10000 + minor * 100 + patch;
            PlayerSettings.bundleVersion = version;
            PlayerSettings.Android.bundleVersionCode = code;
            PlayerSettings.iOS.buildNumber = code.ToString();
            return version;
        }

        [MenuItem("DeviceForge/Setup Project")]
        public static void Setup()
        {
            Directory.CreateDirectory(Root + "/Scenes");
            AssetDatabase.Refresh();

            const string panelPath = Root + "/UI/Panel.asset";
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(panelPath);
            if (panel == null)
            {
                panel = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(panel, panelPath);
            }
            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(Root + "/UI/Theme.tss");
            if (panel.themeStyleSheet == null) throw new Exception("Theme.tss did not import as a theme.");
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1080, 1920);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = 0f;
            panel.scale = 1f;
            EditorUtility.SetDirty(panel);

            var style = AssetDatabase.LoadAssetAtPath<StyleSheet>(Root + "/UI/Main.uss");
            if (style == null) throw new Exception("Main.uss did not import.");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.055f, 0.067f, 0.11f);

            var uiGo = new GameObject("UI");
            var document = uiGo.AddComponent<UIDocument>();
            document.panelSettings = panel;

            var eventGo = new GameObject("EventSystem");
            eventGo.AddComponent<EventSystem>();
            eventGo.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();

            var app = new GameObject("Game").AddComponent<GameApp>();
            app.Document = document;
            app.Style = style;

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            var pipeline = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
            if (pipeline == null) throw new Exception("Mobile_RPAsset.asset not found.");
            GraphicsSettings.defaultRenderPipeline = pipeline;
            int currentLevel = QualitySettings.GetQualityLevel();
            for (int level = 0; level < QualitySettings.names.Length; level++)
            {
                QualitySettings.SetQualityLevel(level, false);
                QualitySettings.renderPipeline = pipeline;
            }
            QualitySettings.SetQualityLevel(currentLevel, false);

            PlayerSettings.companyName = "DeviceForge";
            PlayerSettings.productName = "DeviceForge";
            PlayerSettings.defaultScreenWidth = 540;
            PlayerSettings.defaultScreenHeight = 960;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;

            AssetDatabase.SaveAssets();
            Debug.Log("[DeviceForge] Setup complete: " + ScenePath);
        }

        [MenuItem("DeviceForge/Build Windows")]
        public static void BuildWindows()
        {
            ApplyVersion();
            string output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Build/Windows/DeviceForge.exe"));
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                throw new Exception("Build failed: " + report.summary.result + ", errors: " + report.summary.totalErrors);
            Debug.Log("[DeviceForge] Build succeeded: " + output + " (" + (report.summary.totalSize / (1024 * 1024)) + " MB)");
        }

        public static void SetupAndBuildWindows()
        {
            Setup();
            BuildWindows();
        }
    }
}
