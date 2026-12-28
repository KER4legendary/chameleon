using UnityEngine;

namespace Chameleon.Core
{
    // Local to this installation. No network state or changes to shared character configs.
    public static class MenuPreferences
    {
        private const string Prefix = "Chameleon.Menu.";
        public static float HudSize { get; private set; } = 1;
        public static bool Clicks { get; private set; } = true;
        internal static void SetHudSize(int value) => HudSize = Mathf.Clamp(value, 80, 110) * .01f;
        internal static void ToggleClicks() => Clicks = !Clicks;
        public static float Sensitivity { get; private set; } = 1f;
        public static bool AnimateMap { get; private set; } = true;
        public static bool Fullscreen { get; private set; }
        public static int Volume => Mathf.RoundToInt(AudioListener.volume * 100f);
        public static int MusicVolume { get; private set; } = 60;

        internal static void Load()
        {
            SetHudSize(PlayerPrefs.GetInt(Prefix + "HudSize", 100));
            Clicks = PlayerPrefs.GetInt(Prefix + "Clicks", 1) != 0;
            SetVolume(PlayerPrefs.GetInt(Prefix + "Volume", 100));
            SetMusicVolume(PlayerPrefs.GetInt(Prefix + "Music", 60));
            SetSensitivity(PlayerPrefs.GetInt(Prefix + "Look", 100));
            AnimateMap = PlayerPrefs.GetInt(Prefix + "Map", 1) != 0;
            SetFullscreen(PlayerPrefs.GetInt(Prefix + "Fullscreen", Screen.fullScreen ? 1 : 0) != 0);
        }

        internal static void SetVolume(int percent) => AudioListener.volume = Mathf.Clamp01(percent * .01f);
        internal static void SetMusicVolume(int percent) => MusicVolume = Mathf.Clamp(percent, 0, 100);
        internal static void SetSensitivity(int percent) => Sensitivity = Mathf.Clamp(percent * .01f, .5f, 2f);
        internal static void ToggleMap() => AnimateMap = !AnimateMap;

        internal static void SetFullscreen(bool value)
        {
            Fullscreen = value;
            if (!Application.isEditor && Screen.fullScreen != value) Screen.fullScreen = value;
        }

        internal static void Save()
        {
            PlayerPrefs.SetInt(Prefix + "Volume", Volume);
            PlayerPrefs.SetInt(Prefix + "Music", MusicVolume);
            PlayerPrefs.SetInt(Prefix + "Look", Mathf.RoundToInt(Sensitivity * 100));
            PlayerPrefs.SetInt(Prefix + "Map", AnimateMap ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "Fullscreen", Fullscreen ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "HudSize", Mathf.RoundToInt(HudSize*100));
            PlayerPrefs.SetInt(Prefix + "Clicks", Clicks ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}
