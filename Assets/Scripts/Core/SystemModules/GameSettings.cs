using UnityEngine;

namespace Core.SystemModules
{
    /// <summary>Player preferences shared by the options screen and runtime systems.</summary>
    public static class GameSettings
    {
        const string Prefix = "ShootStar.Settings.";
        public static float Master => Get("Master", 1f);
        public static float Music => Get("Music", .8f);
        public static float Effects => Get("Effects", .8f);
        public static float Get(string key, float fallback) => PlayerPrefs.GetFloat(Prefix + key, fallback);
        public static void Set(string key, float value) { PlayerPrefs.SetFloat(Prefix + key, value); Apply(); }
        public static void Save() => PlayerPrefs.Save();
        public static void Reset()
        {
            foreach (var key in new[] { "Master", "Music", "Effects", "Fullscreen", "VSync", "FrameRate", "Quality", "Background", "FPS" })
                PlayerPrefs.DeleteKey(Prefix + key);
            Apply(); Save();
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Initialize() => Apply();
        public static void Apply()
        {
            AudioListener.volume = Master;
            Application.runInBackground = Get("Background", 1) > .5f;
            QualitySettings.vSyncCount = Get("VSync", 1) > .5f ? 1 : 0;
            Application.targetFrameRate = (int)Get("FrameRate", 120);
            int quality = Mathf.Clamp((int)Get("Quality", QualitySettings.GetQualityLevel()), 0, QualitySettings.names.Length - 1);
            if (QualitySettings.GetQualityLevel() != quality) QualitySettings.SetQualityLevel(quality);
            // Preserve the platform's default window mode until the player explicitly changes it.
            if (PlayerPrefs.HasKey(Prefix + "Fullscreen")) Screen.fullScreen = Get("Fullscreen", 1) > .5f;
            if (AudioManager.Instance)
            {
                AudioManager.Instance.SetBGMVolume(Music);
                AudioManager.Instance.SetSfxVolume(Effects);
            }
        }
    }
}
