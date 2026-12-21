using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace DeviceForge.EditorTools
{
    /// <summary>
    /// Build entry points for releases (tools/release.py and .github/workflows/release.yml). They build from the
    /// committed scene and assets without running Setup, so a release leaves the working tree as it found it,
    /// and each exits Unity with 0 on success or 1 on failure:
    ///   Unity -batchmode -quit -projectPath Client.Unity -buildTarget Android -executeMethod DeviceForge.EditorTools.ReleaseBuild.ReleaseAndroid
    /// Outputs (relative to the repository root):
    ///   ReleaseWindows  Build/Windows/DeviceForge.exe (ProjectBuild.BuildWindows)
    ///   ReleaseAndroid  Build/Android/DeviceForge.apk (IL2CPP ARM64)
    ///   ReleaseIOS      Build/iOS/Xcode (the Xcode project; the workflow zips it itself)
    /// </summary>
    public static class ReleaseBuild
    {
        public static void ReleaseWindows() { IosExport.Batch(ProjectBuild.BuildWindows); }
        public static void ReleaseAndroid() { IosExport.Batch(BuildAndroidRelease); }
        public static void ReleaseIOS() { IosExport.Batch(() => IosExport.Export(false)); }

        /// <summary>
        /// IL2CPP ARM64 APK at Build/Android/DeviceForge.apk. When ~/.android/debug.keystore exists (on this PC) it is
        /// used for this build only and the previous signing settings are put back afterwards, the passwords blanked,
        /// so ProjectSettings.asset never records a user path. On GitHub the workflow re-signs the APK with the
        /// ANDROID_KEYSTORE_BASE64 secret anyway; both must be the same key for updates to install over each other.
        /// </summary>
        [MenuItem("DeviceForge/Build Android Release (APK)")]
        public static void BuildAndroidRelease()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
                throw new Exception("Android Build Support is not installed for this editor.");
            if (!File.Exists(IosExport.ScenePath))
                throw new Exception(IosExport.ScenePath + " does not exist: run DeviceForge > Setup Project first.");

            string version = ProjectBuild.ApplyVersion();
            ProjectBuild.ConfigureAndroid();   // one source for the Android settings (safe area, fullscreen, IL2CPP, ARM64)
            var android = NamedBuildTarget.Android;
            PlayerSettings.SetApplicationIdentifier(android, IosExport.BundleId);
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetManagedStrippingLevel(android, ManagedStrippingLevel.Low);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;

            bool bundleBefore = EditorUserBuildSettings.buildAppBundle;
            bool customBefore = PlayerSettings.Android.useCustomKeystore;
            string keystoreBefore = PlayerSettings.Android.keystoreName;
            string aliasBefore = PlayerSettings.Android.keyaliasName;
            string keystore = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".android", "debug.keystore");
            bool custom = File.Exists(keystore);
            try
            {
                EditorUserBuildSettings.buildAppBundle = false;
                if (custom)
                {
                    PlayerSettings.Android.useCustomKeystore = true;
                    PlayerSettings.Android.keystoreName = keystore;
                    PlayerSettings.Android.keystorePass = "android";   // the standard debug keystore password, not a secret
                    PlayerSettings.Android.keyaliasName = "androiddebugkey";
                    PlayerSettings.Android.keyaliasPass = "android";
                }

                string output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Build/Android/DeviceForge.apk"));
                Directory.CreateDirectory(Path.GetDirectoryName(output));
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { IosExport.ScenePath },
                    locationPathName = output,
                    target = BuildTarget.Android,
                    targetGroup = BuildTargetGroup.Android,
                    options = BuildOptions.None,
                });
                if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                    throw new Exception("Android build failed: " + report.summary.result + ", errors: " + report.summary.totalErrors);
                long bytes = File.Exists(output) ? new FileInfo(output).Length : 0;
                Debug.Log("[DeviceForge] Android release build succeeded: " + output + " (" + version + ", "
                          + (bytes / (1024.0 * 1024.0)).ToString("0.0") + " MB, signed with " + (custom ? "~/.android/debug.keystore" : "Unity's own debug key") + ")");
            }
            finally
            {
                PlayerSettings.Android.keystorePass = "";
                PlayerSettings.Android.keyaliasPass = "";
                PlayerSettings.Android.keystoreName = keystoreBefore;
                PlayerSettings.Android.keyaliasName = aliasBefore;
                PlayerSettings.Android.useCustomKeystore = customBefore;
                EditorUserBuildSettings.buildAppBundle = bundleBefore;
                AssetDatabase.SaveAssets();
            }
        }
    }
}
