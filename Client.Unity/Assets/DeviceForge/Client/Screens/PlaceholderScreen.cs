using DeviceForge.Client.App;
using DeviceForge.Client.UI;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>Shown for a screen that is not in this build.</summary>
    public sealed class PlaceholderScreen : Instrument
    {
        private readonly string _name;
        public PlaceholderScreen(string name) { _name = name; }
        public override string Title { get { return _name; } }
        public override void Build(VisualElement root) { root.Add(Kit.Empty("people/pip_work", "Still building this room", "Back to the Lab", () => Shell.Show(ScreenId.Home), "icons/nav_home")); }
    }
}
