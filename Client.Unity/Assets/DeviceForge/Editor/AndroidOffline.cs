#if UNITY_ANDROID
using System.IO;
using System.Xml;
using UnityEditor.Android;

namespace DeviceForge.EditorTools
{
    /// <summary>
    /// The game is local-only, but Unity adds the INTERNET permission by itself. This takes it out of the
    /// generated Android project and tells the manifest merger to drop it from libraries too.
    /// </summary>
    public sealed class AndroidOffline : IPostGenerateGradleAndroidProject
    {
        private const string Android = "http://schemas.android.com/apk/res/android";
        private const string Tools = "http://schemas.android.com/tools";

        public int callbackOrder { get { return 1000; } }

        public void OnPostGenerateGradleAndroidProject(string unityLibraryPath)
        {
            Strip(Path.Combine(unityLibraryPath, "src/main/AndroidManifest.xml"));
            Strip(Path.Combine(unityLibraryPath, "../launcher/src/main/AndroidManifest.xml"));
        }

        private static void Strip(string path)
        {
            if (!File.Exists(path)) return;
            var doc = new XmlDocument();
            doc.Load(path);
            var root = doc.DocumentElement;
            foreach (string name in new[] { "android.permission.INTERNET", "android.permission.ACCESS_NETWORK_STATE" })
            {
                var old = root.GetElementsByTagName("uses-permission");
                for (int i = old.Count - 1; i >= 0; i--)
                {
                    var e = (XmlElement)old[i];
                    if (e.GetAttribute("name", Android) == name) e.ParentNode.RemoveChild(e);
                }
                root.SetAttribute("xmlns:tools", Tools);
                var remove = doc.CreateElement("uses-permission");
                remove.SetAttribute("name", Android, name);
                remove.SetAttribute("node", Tools, "remove");
                root.AppendChild(remove);
            }
            doc.Save(path);
        }
    }
}
#endif
