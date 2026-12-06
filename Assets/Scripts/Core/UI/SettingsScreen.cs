using System;
using Core.SystemModules;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Core.UI
{
    /// <summary>Controls the authored settings prefab without generating or replacing its hierarchy.</summary>
    public sealed class SettingsScreen : MonoBehaviour
    {
        [SerializeField] GameObject[] pages;
        [SerializeField] Button[] tabs;
        [SerializeField] TMP_Text status;
        [SerializeField] Button resetButton;
        [SerializeField] Button backButton;
        Action close;
        int tab;
        bool confirmingReset;
        public static SettingsScreen Create(Scene scene, Action onClose)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var canvas in root.GetComponentsInChildren<Canvas>(true)) canvas.gameObject.SetActive(false);
                foreach (var audio in root.GetComponentsInChildren<AudioSource>(true)) audio.Stop();
            }
            var screen = Instantiate(Resources.Load<SettingsScreen>("UI/Settings/SettingsScreen"));
            SceneManager.MoveGameObjectToScene(screen.gameObject, scene);
            screen.close = onClose;
            if (UIInput.Instance) UIInput.Instance.SelectUI(screen.tabs[0]);
            else screen.tabs[0].Select();
            return screen;
        }
        void Awake()
        {
            for (int i = 0; i < tabs.Length; i++)
            {
                int index = i;
                tabs[i].onClick.AddListener(() => ShowTab(index));
            }
            resetButton.onClick.AddListener(ResetSettings);
            backButton.onClick.AddListener(Exit);
            ShowTab(0);
        }
        public void ShowTab(int index)
        {
            tab = index;
            for (int i = 0; i < pages.Length; i++)
            {
                pages[i].SetActive(i == index);
                tabs[i].GetComponent<Image>().color = i == index ? new Color(.12f, .4f, .43f) : new Color32(18, 31, 49, 255);
            }
        }
        void ResetSettings()
        {
            if (!confirmingReset) { confirmingReset = true; status.text = "再次点击「恢复默认」以重置全部设置"; return; }
            GameSettings.Reset(); confirmingReset = false;
            foreach (var control in GetComponentsInChildren<SettingsControl>(true)) control.Refresh();
            status.text = "已恢复默认设置";
        }
        public void Exit() { GameSettings.Save(); close?.Invoke(); }
        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Exit();
            else if (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame) Exit();
        }
        void OnDestroy() { if (Application.isPlaying) GameSettings.Save(); }
#if UNITY_EDITOR
        public void Configure(GameObject[] pageObjects, Button[] tabButtons, TMP_Text statusLabel, Button reset, Button back)
        {
            pages = pageObjects; tabs = tabButtons; status = statusLabel; resetButton = reset; backButton = back;
        }
#endif
    }
}
