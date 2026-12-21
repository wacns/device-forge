using UnityEngine;

namespace DeviceForge.Client.UI
{
    /// <summary>Procedural sound bank (GAME_DESIGN §14.6). Renders AudioClips at load; see Sfx.</summary>
    public static partial class Synth
    {
        public static void Attach()
        {
            AttachBank();
        }

        static partial void AttachBank();
    }
}
