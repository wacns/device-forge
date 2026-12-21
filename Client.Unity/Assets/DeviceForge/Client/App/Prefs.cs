using DeviceForge.Client.UI;
using UnityEngine;

namespace DeviceForge.Client.App
{
    /// <summary>
    /// The Settings that outlive a session (PlayerPrefs): auto-pause switches, sound and music volume, reduce motion.
    /// UI size, haptics and Pip's tips persist themselves. Phones kill background apps, so every change is stored at once.
    /// </summary>
    public static class Prefs
    {
        /// <summary>Reads the stored settings (once at start; scripted runs keep the defaults).</summary>
        public static void Load()
        {
            Session.PauseOnOffer = Get("df_pause_offer", true);
            Session.PauseOnDilemma = Get("df_pause_dilemma", true);
            Session.PauseOnPrototype = Get("df_pause_prototype", true);
            Session.PauseOnLaunch = Get("df_pause_launch", true);
            Session.PauseOnLowStock = Get("df_pause_lowstock", true);
            Session.PauseOnYearEnd = Get("df_pause_yearend", true);
            Tween.ReduceMotion = Get("df_reduce_motion", false);
            Sfx.Volume = Mathf.Clamp01(PlayerPrefs.GetFloat("df_volume", Sfx.Volume));
            Synth.SetMusicVolume(PlayerPrefs.GetFloat("df_music", Synth.MusicVolume));
        }

        public static void Store()
        {
            if (GameApp.I != null && GameApp.I.SmokeDir != null) return;
            Set("df_pause_offer", Session.PauseOnOffer);
            Set("df_pause_dilemma", Session.PauseOnDilemma);
            Set("df_pause_prototype", Session.PauseOnPrototype);
            Set("df_pause_launch", Session.PauseOnLaunch);
            Set("df_pause_lowstock", Session.PauseOnLowStock);
            Set("df_pause_yearend", Session.PauseOnYearEnd);
            Set("df_reduce_motion", Tween.ReduceMotion);
            PlayerPrefs.SetFloat("df_volume", Sfx.Volume);
            PlayerPrefs.SetFloat("df_music", Synth.MusicVolume);
        }

        private static bool Get(string key, bool fallback) { return PlayerPrefs.GetInt(key, fallback ? 1 : 0) != 0; }
        private static void Set(string key, bool v) { PlayerPrefs.SetInt(key, v ? 1 : 0); }
    }
}
