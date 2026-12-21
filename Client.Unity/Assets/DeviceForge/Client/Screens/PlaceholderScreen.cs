using DeviceForge.Client.App;
using DeviceForge.Client.UI;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>Shown for a screen that is not built yet.</summary>
    public sealed class PlaceholderScreen : Instrument
    {
        private readonly string _name;
        public PlaceholderScreen(string name) { _name = name; }
        public override string Title { get { return _name; } }
        public override void Build(VisualElement root)
        {
            root.Add(Kit.Title(_name));
            root.Add(Kit.Dim("This instrument is being built."));
        }
    }
}
