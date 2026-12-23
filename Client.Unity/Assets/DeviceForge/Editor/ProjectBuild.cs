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

        /// <summary>One 1024 px icon; Unity scales it for every platform.</summary>
        public static void SetAppIcon()
        {
            const string path = Root + "/Art/Icon/AppIcon.png";
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) throw new Exception("App icon missing: " + path);
            if (imp.textureCompression != TextureImporterCompression.Uncompressed || imp.mipmapEnabled)
            {
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.mipmapEnabled = false;
                imp.npotScale = TextureImporterNPOTScale.None;
                imp.maxTextureSize = 1024;
                imp.SaveAndReimport();
            }
            PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown,
                new[] { AssetDatabase.LoadAssetAtPath<Texture2D>(path) }, IconKind.Any);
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
            // docs/LAYOUT.md §1.1: a constant pixel size whose scale is set at runtime by Client/UI/Layout.cs
            // (1 u is about 1 pt on phones and tablets, one logical pixel on desktops), not a 1920 x 1080 reference.
            panel.scaleMode = PanelScaleMode.ConstantPixelSize;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = 0.5f;
            panel.scale = 1f;
            panel.referenceDpi = 96;
            panel.fallbackDpi = 96;
            panel.forceGammaRendering = false;
            EditorUtility.SetDirty(panel);

            var style = AssetDatabase.LoadAssetAtPath<StyleSheet>(Root + "/UI/Main.uss");
            if (style == null) throw new Exception("Main.uss did not import.");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();   // the code-built scene needs one, or the game is silent
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.09f, 0.071f, 0.18f);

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
            // the phones on screen are drawn into textures that are already sized to the pixel: at 0.8 they came out soft
            ((UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)pipeline).renderScale = 1f;
            EditorUtility.SetDirty(pipeline);
            GraphicsSettings.defaultRenderPipeline = pipeline;
            int currentLevel = QualitySettings.GetQualityLevel();
            for (int level = 0; level < QualitySettings.names.Length; level++)
            {
                QualitySettings.SetQualityLevel(level, false);
                QualitySettings.renderPipeline = pipeline;
            }
            QualitySettings.SetQualityLevel(currentLevel, false);

            PlayerSettings.companyName = "DeviceForge";
            PlayerSettings.productName = "Solderline";   // the name under the icon
            SetAppIcon();
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            // UI Toolkit blends in the project colour space. In Linear, a 4% glow over near-black UI
            // reads as ~20% (measured): the whole UI is authored for gamma blending, like CSS.
            PlayerSettings.colorSpace = ColorSpace.Gamma;
            // Landscape only, both ways round (phones and tablets turn over); never portrait.
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.useAnimatedAutorotation = true;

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

        // ---------------------------------------------------------------- Android

        /// <summary>
        /// Android player settings: IL2CPP, ARM64, API 26+, landscape only. (Unity 6.7 removed x86_64 for Android:
        /// emulators need an arm64 image, or an x86_64 image of API 30+ with ARM translation.)
        /// Stripping is Low; Assets/link.xml keeps the client and core assemblies whole, because screens
        /// are found by name and [AppInit] methods by reflection, and saves go through JsonUtility fields.
        /// </summary>
        public static void ConfigureAndroid()
        {
            var android = UnityEditor.Build.NamedBuildTarget.Android;
            PlayerSettings.SetApplicationIdentifier(android, "com.wacns.deviceforge");
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetManagedStrippingLevel(android, ManagedStrippingLevel.Low);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.renderOutsideSafeArea = true;   // the UI reads Screen.safeArea itself
            PlayerSettings.Android.startInFullscreen = true;
            EditorUserBuildSettings.buildAppBundle = false;         // an APK for adb install; an .aab is a store step
        }

        [MenuItem("DeviceForge/Build Android (APK)")]
        public static void BuildAndroid()
        {
            ApplyVersion();
            ConfigureAndroid();
            string output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Build/Android/DeviceForge.apk"));
            Directory.CreateDirectory(Path.GetDirectoryName(output));

            // Sign with the local Android debug keystore. The path and passwords are set for this build only and
            // cleared afterwards, so ProjectSettings.asset never records a user path (the passwords are never saved).
            string keystore = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".android", "debug.keystore");
            bool custom = File.Exists(keystore);
            if (custom)
            {
                PlayerSettings.Android.useCustomKeystore = true;
                PlayerSettings.Android.keystoreName = keystore;
                PlayerSettings.Android.keystorePass = "android";
                PlayerSettings.Android.keyaliasName = "androiddebugkey";
                PlayerSettings.Android.keyaliasPass = "android";
            }
            else Debug.LogWarning("[DeviceForge] No debug keystore at ~/.android; Unity signs with its own debug key.");
            try
            {
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath },
                    locationPathName = output,
                    target = BuildTarget.Android,
                    targetGroup = BuildTargetGroup.Android,
                    options = BuildOptions.None,
                });
                if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                    throw new Exception("Android build failed: " + report.summary.result + ", errors: " + report.summary.totalErrors);
                long bytes = File.Exists(output) ? new FileInfo(output).Length : 0;
                Debug.Log("[DeviceForge] Android build succeeded: " + output + " (" + (bytes / (1024.0 * 1024.0)).ToString("0.0") + " MB, signed with "
                    + (custom ? "~/.android/debug.keystore" : "Unity's debug key") + ")");
            }
            finally
            {
                PlayerSettings.Android.useCustomKeystore = false;
                PlayerSettings.Android.keystoreName = "";
                PlayerSettings.Android.keystorePass = "";
                PlayerSettings.Android.keyaliasName = "";
                PlayerSettings.Android.keyaliasPass = "";
                AssetDatabase.SaveAssets();
            }
        }

        /// <summary>Unity -batchmode -quit -buildTarget Android -executeMethod DeviceForge.EditorTools.ProjectBuild.SetupAndBuildAndroid</summary>
        public static void SetupAndBuildAndroid()
        {
            Setup();
            BuildAndroid();
        }
    }
}
