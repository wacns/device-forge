using UnityEngine;

namespace DeviceForge.Client.UI
{
    /// <summary>
    /// UI sounds. Placeholder entry points: the synth (GAME_DESIGN §14.6) renders the clips at load
    /// in <see cref="Synth"/>; until it is attached these calls are silent.
    /// </summary>
    public static class Sfx
    {
        public static AudioSource Source;
        public static float Volume = 0.6f;
        public static System.Func<string, AudioClip> Clip;
        private static AudioSource _pitched;

        private static void Play(string name, float vol = 1f, float pitch = 1f)
        {
            if (Source == null || Clip == null) return;
            var c = Clip(name);
            if (c == null) return;
            var src = Source;
            if (!Mathf.Approximately(pitch, 1f))
            {
                // pitch is per source: a pitched tick on the shared source would bend a fanfare still ringing
                if (_pitched == null)
                {
                    _pitched = Source.gameObject.AddComponent<AudioSource>();
                    _pitched.playOnAwake = false;
                    _pitched.spatialBlend = Source.spatialBlend;
                    _pitched.outputAudioMixerGroup = Source.outputAudioMixerGroup;
                }
                src = _pitched;
            }
            else Source.pitch = 1f;
            src.pitch = pitch;
            src.PlayOneShot(c, vol * Volume);
        }

        public static void Click() { Play("click", 0.5f); }
        public static void Tick(float pitch = 1f) { Play("tick", 0.35f, pitch); }
        public static void Place() { Play("solder", 0.7f); }
        public static void Stamp() { Play("stamp", 0.9f); }
        public static void Thump() { Play("thump", 0.9f); }
        public static void Coin() { Play("coin", 0.6f); }
        public static void Fanfare() { Play("fanfare", 0.8f); }
        public static void Chime() { Play("chime", 0.8f); }
        /// <summary>One key of the boot chime (0..7).</summary>
        public static void Note(int step) { Play(Synth.Note(step), 0.7f); }
        public static void Error() { Play("error", 0.6f); }
        public static void Whoosh() { Play("whoosh", 0.4f); }
        public static void Toast() { Play("toast", 0.4f); }
    }
}
