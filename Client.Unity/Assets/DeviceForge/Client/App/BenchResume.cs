namespace DeviceForge.Client.Screens
{
    public sealed partial class BenchScreen
    {
        /// <summary>
        /// The open panel tab, for reopening the app where it was left (App/ResumeState.cs): parts, shell, specs, issues,
        /// designs. Only phones have the tabs; elsewhere it reads 0 and setting it does nothing.
        /// </summary>
        public int ResumeTab
        {
            get { return _compactTabs != null ? _compactTabs.Selected : TabParts; }
            set { if (_compactTabs != null && _d != null && value >= TabParts && value <= TabDesigns && value != _compactTabs.Selected) SelectTab(value); }
        }
    }
}
