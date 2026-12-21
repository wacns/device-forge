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
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = 0.5f;
            panel.scale = 1f;
            panel.forceGammaRendering = false;
            EditorUtility.SetDirty(panel);

            var style = AssetDatabase.LoadAssetAtPath<StyleSheet>(Root + "/UI/Main.uss");
            if (style == null) throw new Exception("Main.uss did not import.");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();   // the code-built scene needs one, or the game is silent
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.055f, 0.067f, 0.11f);

            var uiGo = new GameObject("UI");
            var document = uiGo.AddComponent<UIDocument>();
            document.panelSettings = panel;

            var eventGo = new GameObject("EventSystem");
            eventGo.AddComponent<EventSystem>();
            eventGo.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();

            cam.cullingMask = ~(1 << DevicePreview.StageLayer);
            Directory.CreateDirectory(Root + "/Materials");
            AssetDatabase.Refresh();
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (lit == null || unlit == null) throw new Exception("URP Lit/Unlit shaders not found.");
            var body = MaterialAsset("DeviceBody", lit);
            body.SetColor("_BaseColor", new Color(0.16f, 0.2f, 0.27f));
            body.SetFloat("_Metallic", 0.08f);
            body.SetFloat("_Smoothness", 0.78f);
            var glass = MaterialAsset("DeviceGlass", lit);
            glass.SetColor("_BaseColor", new Color(0.012f, 0.013f, 0.016f));
            glass.SetFloat("_Metallic", 0.05f);
            glass.SetFloat("_Smoothness", 0.92f);
            var screen = MaterialAsset("DeviceScreen", unlit);
            screen.SetColor("_BaseColor", Color.white);
            // Device rendering templates, loaded by DeviceLook from Resources so their shader variants
            // (emissive keys, premultiplied clear shell, alpha-blended contact shadow) ship in the player.
            Directory.CreateDirectory(Root + "/Resources/Device");
            AssetDatabase.Refresh();
            Material DeviceTemplate(string name, Shader shader)
            {
                string path = Root + "/Resources/Device/" + name + ".mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
                else m.shader = shader;
                return m;
            }
            var deviceKey = DeviceTemplate("DeviceKey", lit);
            deviceKey.SetColor("_BaseColor", new Color(0.66f, 0.68f, 0.72f));
            deviceKey.SetFloat("_Metallic", 0f);
            deviceKey.SetFloat("_Smoothness", 0.42f);
            deviceKey.EnableKeyword("_EMISSION");
            deviceKey.SetColor("_EmissionColor", new Color(0.3f, 0.5f, 0.2f));
            deviceKey.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            var deviceClear = DeviceTemplate("DeviceClear", lit);
            deviceClear.SetColor("_BaseColor", new Color(0.16f, 0.2f, 0.27f, 0.15f));
            deviceClear.SetFloat("_Metallic", 0.08f);
            deviceClear.SetFloat("_Smoothness", 0.78f);
            DeviceLook.MakeTransparent(deviceClear, true);
            var deviceShadow = DeviceTemplate("DeviceShadow", unlit);
            deviceShadow.SetColor("_BaseColor", new Color(0, 0, 0, 0.62f));
            DeviceLook.MakeTransparent(deviceShadow, false);
            EditorUtility.SetDirty(deviceKey);
            EditorUtility.SetDirty(deviceClear);
            EditorUtility.SetDirty(deviceShadow);

            var app = new GameObject("Game").AddComponent<GameApp>();
            app.Document = document;
            app.Style = style;
            app.BodyMaterial = body;
            app.GlassMaterial = glass;
            app.ScreenMaterial = screen;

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
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            // UI Toolkit blends in the project colour space. In Linear, a 4% glow over near-black UI
            // reads as ~20% (measured): the whole UI is authored for gamma blending, like CSS.
            PlayerSettings.colorSpace = ColorSpace.Gamma;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;

            AssetDatabase.SaveAssets();
            Debug.Log("[DeviceForge] Setup complete: " + ScenePath);
        }

        private static Material MaterialAsset(string name, Shader shader)
        {
            string path = Root + "/Materials/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else mat.shader = shader;
            EditorUtility.SetDirty(mat);
            return mat;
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
