using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace DeviceForge.EditorTools
{
    /// <summary>
    /// Exports the iOS Xcode project on Windows and zips it for the "iOS unsigned IPA" GitHub workflow,
    /// which compiles it on a GitHub-hosted Mac (see docs/IOS.md). Nothing here signs anything: the .ipa
    /// is signed by the sideloading tool that installs it on the iPhone.
    ///
    ///   Unity -batchmode -quit -projectPath Client.Unity -buildTarget iOS
    ///         -executeMethod DeviceForge.EditorTools.IosExport.ExportXcode
    ///
    /// writes Build/iOS/Xcode (the Xcode project) and Build/iOS/DeviceForgeXcode.zip (what the workflow
    /// builds). tools/ios.ps1 runs it, uploads the zip and starts the workflow.
    /// </summary>
    public static class IosExport
    {
        public const string BundleId = "com.wacns.deviceforge";
        public const string AppName = "DeviceForge";
        /// <summary>Minimum iOS version (Unity 6 needs at least 15; 16 keeps the Metal feature set modern).</summary>
        public const string MinimumIos = "16.0";
        public const string ZipName = "DeviceForgeXcode.zip";
        internal const string ScenePath = "Assets/DeviceForge/Scenes/Main.unity";

        private static string BuildRoot { get { return Path.GetFullPath(Path.Combine(Application.dataPath, "../../Build/iOS")); } }
        public static string XcodeDir { get { return Path.Combine(BuildRoot, "Xcode"); } }
        public static string ZipPath { get { return Path.Combine(BuildRoot, ZipName); } }

        [MenuItem("DeviceForge/Export iOS Xcode Project")]
        public static void ExportMenu()
        {
            Export(true);
            EditorUtility.RevealInFinder(ZipPath);
        }

        /// <summary>Batch entry point: scene setup (as the Windows build does), export, zip. Exits 0 or 1.</summary>
        public static void ExportXcode()
        {
            Batch(() =>
            {
                ProjectBuild.Setup();
                Export(true);
            });
        }

        /// <summary>Batch entry point: export and zip from the committed scene, without running Setup.</summary>
        public static void ExportXcodeNoSetup()
        {
            Batch(() => Export(true));
        }

        /// <summary>
        /// The iOS player settings. iOS-only values stay in ProjectSettings; the orientation settings are
        /// shared with Android and match ProjectBuild.Setup (landscape only, both ways round).
        /// </summary>
        public static void ConfigureIos()
        {
            var ios = NamedBuildTarget.iOS;
            PlayerSettings.productName = "Solderline";   // the name under the icon on the home screen
            PlayerSettings.SetApplicationIdentifier(ios, BundleId);
            PlayerSettings.SetScriptingBackend(ios, ScriptingImplementation.IL2CPP);
            // Screens are found by name and [AppInit] methods by reflection (see Assets/link.xml): strip lightly.
            PlayerSettings.SetManagedStrippingLevel(ios, ManagedStrippingLevel.Low);
            PlayerSettings.iOS.targetOSVersionString = MinimumIos;
            PlayerSettings.iOS.sdkVersion = iOSSdkVersion.DeviceSDK;
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneAndiPad;
            PlayerSettings.iOS.appleEnableAutomaticSigning = false;   // the sideloading tool signs the app
            PlayerSettings.iOS.requiresFullScreen = true;
            PlayerSettings.statusBarHidden = true;
            // A swipe from a screen edge first goes to the game; a second swipe opens Control Centre or goes home.
            PlayerSettings.iOS.deferSystemGesturesMode = UnityEngine.iOS.SystemGestureDeferMode.All;

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.useAnimatedAutorotation = true;
        }

        /// <summary>Exports Build/iOS/Xcode and, when <paramref name="zip"/> is set, zips it to Build/iOS/DeviceForgeXcode.zip.</summary>
        public static void Export(bool zip)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.iOS, BuildTarget.iOS))
                throw new Exception("iOS Build Support is not installed for this editor (Unity Hub > Installs > Add modules).");
            if (!File.Exists(ScenePath))
                throw new Exception(ScenePath + " does not exist: run DeviceForge > Setup Project first.");

            string version = ProjectBuild.ApplyVersion();
            ConfigureIos();

            string output = XcodeDir;
            if (Directory.Exists(output)) Directory.Delete(output, true);
            Directory.CreateDirectory(output);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = output,
                target = BuildTarget.iOS,
                targetGroup = BuildTargetGroup.iOS,
                options = BuildOptions.None,
            });
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                throw new Exception("iOS export failed: " + report.summary.result + ", errors: " + report.summary.totalErrors);
            if (!Directory.Exists(Path.Combine(output, "Unity-iPhone.xcodeproj")))
                throw new Exception("iOS export reported success but wrote no Unity-iPhone.xcodeproj in " + output);
            AssetDatabase.SaveAssets();
            Debug.Log("[DeviceForge] iOS Xcode project exported: " + output + " (version " + version + ", " + BundleId + ", iOS " + MinimumIos + "+)");

            if (zip) ZipExport(output, ZipPath);
        }

        /// <summary>
        /// Zips the export with forward-slash paths and Unity-iPhone.xcodeproj at the root. The local Windows
        /// account name, which Unity writes into some build paths, is replaced by a placeholder of the same
        /// length (so offsets inside binaries stay valid) before anything leaves this PC.
        /// </summary>
        public static void ZipExport(string source, string archive)
        {
            if (File.Exists(archive)) File.Delete(archive);
            string name = Environment.UserName ?? "";
            var needles = new List<KeyValuePair<byte[], byte[]>>();
            if (name.Length >= 3)
            {
                string placeholder = "builduserbuilduserbuilduserbuilduserbuilduserbuilduser".Substring(0, Math.Min(name.Length, 54));
                if (placeholder.Length == name.Length)
                {
                    needles.Add(new KeyValuePair<byte[], byte[]>(Encoding.ASCII.GetBytes(name), Encoding.ASCII.GetBytes(placeholder)));
                    needles.Add(new KeyValuePair<byte[], byte[]>(Encoding.Unicode.GetBytes(name), Encoding.Unicode.GetBytes(placeholder)));
                }
                else Debug.LogWarning("[DeviceForge] The account name is too long to scrub from the iOS export.");
            }
            else Debug.LogWarning("[DeviceForge] No account name to scrub from the iOS export.");

            string root = Path.GetFullPath(source).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var files = Directory.GetFiles(root, "*", SearchOption.AllDirectories);
            Array.Sort(files, StringComparer.Ordinal);
            int scrubbed = 0;
            using (var stream = new FileStream(archive, FileMode.CreateNew, FileAccess.ReadWrite))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                foreach (string file in files)
                {
                    string entryName = file.Substring(root.Length).Replace('\\', '/');
                    byte[] data = File.ReadAllBytes(file);
                    foreach (var pair in needles) scrubbed += Replace(data, pair.Key, pair.Value);
                    var entry = zip.CreateEntry(entryName, System.IO.Compression.CompressionLevel.Optimal);
                    using (var output = entry.Open()) output.Write(data, 0, data.Length);
                }
            }
            long bytes = new FileInfo(archive).Length;
            Debug.Log("[DeviceForge] iOS export zipped: " + archive + " (" + files.Length + " files, " + (bytes / (1024.0 * 1024.0)).ToString("0") + " MB, "
                      + scrubbed + " account-name occurrences replaced)");
        }

        /// <summary>Replaces every occurrence of <paramref name="find"/> in place (same length). Returns the count.</summary>
        private static int Replace(byte[] data, byte[] find, byte[] with)
        {
            int count = 0;
            int last = data.Length - find.Length;
            int i = 0;
            while (i <= last)
            {
                int at = Array.IndexOf(data, find[0], i, last - i + 1);
                if (at < 0) break;
                bool match = true;
                for (int k = 1; k < find.Length; k++)
                    if (data[at + k] != find[k]) { match = false; break; }
                if (match)
                {
                    Buffer.BlockCopy(with, 0, data, at, with.Length);
                    count++;
                    i = at + find.Length;
                }
                else i = at + 1;
            }
            return count;
        }

        /// <summary>Runs a build step in batch mode and exits Unity with 0 on success, 1 on any failure.</summary>
        internal static void Batch(Action step)
        {
            try
            {
                step();
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError("[DeviceForge] " + e);
                EditorApplication.Exit(1);
            }
        }
    }
}
