using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace DeviceForge.EditorTools
{
    /// <summary>
    /// Exports the Xcode project for the iPhone SIMULATOR, for .github/workflows/ios-sim-test.yml only. Same scene, settings
    /// and build options as the release export (IosExport); only the SDK differs, and the SDK settings are put back
    /// afterwards, so a release build is not affected:
    ///   Unity -batchmode -quit -projectPath Client.Unity -buildTarget iOS -executeMethod DeviceForge.EditorTools.IosSimExport.ExportSimulator
    /// writes Build/iOSSim/Xcode.
    /// </summary>
    public static class IosSimExport
    {
        public static void ExportSimulator() { IosExport.Batch(Export); }

        private static void Export()
        {
            string output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Build/iOSSim/Xcode"));
            string version = ProjectBuild.ApplyVersion();
            IosExport.ConfigureIos();   // sets the device SDK: the simulator SDK comes after it
            var sdk = PlayerSettings.iOS.sdkVersion;
            var arch = PlayerSettings.iOS.simulatorSdkArchitecture;
            try
            {
                PlayerSettings.iOS.sdkVersion = iOSSdkVersion.SimulatorSDK;
                PlayerSettings.iOS.simulatorSdkArchitecture = AppleMobileArchitectureSimulator.Universal;
                if (Directory.Exists(output)) Directory.Delete(output, true);
                Directory.CreateDirectory(output);
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { IosExport.ScenePath },
                    locationPathName = output,
                    target = BuildTarget.iOS,
                    targetGroup = BuildTargetGroup.iOS,
                    options = BuildOptions.None,
                });
                if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                    throw new Exception("iOS simulator export failed: " + report.summary.result + ", errors: " + report.summary.totalErrors);
                Debug.Log("[DeviceForge] iOS simulator project exported: " + output + " (" + version + ")");
            }
            finally
            {
                PlayerSettings.iOS.sdkVersion = sdk;
                PlayerSettings.iOS.simulatorSdkArchitecture = arch;
                AssetDatabase.SaveAssets();
            }
        }
    }
}
