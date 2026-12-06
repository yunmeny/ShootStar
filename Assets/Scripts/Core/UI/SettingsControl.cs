using System;
using Core.SystemModules;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Core.UI
{
    /// <summary>Binds a prefab control to a saved setting; layout stays in the prefab.</summary>
    public sealed class SettingsControl : MonoBehaviour
    {
        [SerializeField] string key;
        [SerializeField] Slider slider;
        [SerializeField] TMP_Text valueLabel;
        [SerializeField] Button button;
        int[] values;
        string[] names;
        float fallback;
        void Awake()
        {
            fallback = key == "Fullscreen" ? (Screen.fullScreen ? 1 : 0) : key == "FPS" ? 0 : key == "FrameRate" ? 120 : key == "Quality" ? QualitySettings.GetQualityLevel() : key == "Music" || key == "Effects" ? .8f : 1;
            if (key == "FrameRate") { values = new[] { 30, 60, 120, 144, -1 }; names = new[] { "30 FPS", "60 FPS", "120 FPS", "144 FPS", "无限制" }; }
            if (key == "Quality") { names = QualitySettings.names; values = new int[names.Length]; for (int i = 0; i < values.Length; i++) values[i] = i; }
            if (slider) slider.onValueChanged.AddListener(v => { GameSettings.Set(key, v); Refresh(); });
            if (button) button.onClick.AddListener(Change);
            Refresh();
        }
        void OnEnable() { if (Application.isPlaying) Refresh(); }
        void Change()
        {
            float current = GameSettings.Get(key, fallback);
            float next = values == null ? (current > .5f ? 0 : 1) : values[(Array.IndexOf(values, (int)current) + 1) % values.Length];
            GameSettings.Set(key, next); Refresh();
        }
        public void Refresh()
        {
            // Inactive pages have not received Awake yet; initialization happens on their first activation.
            float value = GameSettings.Get(key, fallback);
            if (slider) { slider.SetValueWithoutNotify(value); valueLabel.text = Mathf.RoundToInt(value * 100) + "%"; }
            else if (values != null) { int i = Mathf.Max(0, Array.IndexOf(values, (int)value)); valueLabel.text = names[i] + "  ›"; }
            else if (valueLabel) valueLabel.text = value > .5f ? "开启  ●" : "关闭  ○";
        }
#if UNITY_EDITOR
        public void Configure(string settingKey, Slider volumeSlider, TMP_Text label, Button cycleButton = null)
        { key = settingKey; slider = volumeSlider; valueLabel = label; button = cycleButton; }
#endif
    }
}
