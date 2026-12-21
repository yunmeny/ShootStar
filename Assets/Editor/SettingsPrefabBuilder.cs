using System;
using Core.SystemModules;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEngine.UI;

namespace Core.UI.Editor
{
    /// <summary>Scalable options console. Built in the additive Options scene.</summary>
    public sealed class SettingsPrefabBuilder
    {
        static readonly Color Ink = new Color32(9, 16, 30, 255);
        static readonly Color Panel = new Color32(18, 31, 49, 255);
        static readonly Color Accent = new Color32(91, 235, 212, 255);
        static readonly Color Muted = new Color32(157, 180, 201, 255);
        RectTransform content;
        Transform transform;
        TMP_Text status;
        Button first;
        readonly Button[] tabs = new Button[3];

        [MenuItem("Tools/ShootStar/Rebuild Settings Prefab")]
        public static void Rebuild()
        {
            var go = new GameObject("SettingsScreen", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 200;
            var scaler = go.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 1000); scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var builder = new SettingsPrefabBuilder { transform = go.transform };
            builder.Build();
            NormalizeLayout(go);
            UISelectionBorder.AttachToControls(go);
            var screen = go.AddComponent<SettingsScreen>();
            screen.Configure(builder.pages, builder.tabs, builder.status, builder.resetButton, builder.backButton);
            System.IO.Directory.CreateDirectory("Assets/Resources/UI/Settings");
            PrefabUtility.SaveAsPrefabAsset(go, "Assets/Resources/UI/Settings/SettingsScreen.prefab");
            UnityEngine.Object.DestroyImmediate(go);
            AssetDatabase.SaveAssets();
        }
        [MenuItem("Tools/ShootStar/Align Settings Prefab")]
        public static void AlignPrefab()
        {
            const string path = "Assets/Resources/UI/Settings/SettingsScreen.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try { NormalizeLayout(root); PrefabUtility.SaveAsPrefabAsset(root, path); }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static void Place(Transform item, float x, float y, float width, float height)
        {
            var rect = (RectTransform)item;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(width, height);
        }

        static void NormalizeLayout(GameObject root)
        {
            // A centered design frame keeps the authored layout centered on wide displays.
            var frame = root.transform.Find("LayoutFrame");
            if (!frame)
            {
                frame = new GameObject("LayoutFrame", typeof(RectTransform)).transform;
                frame.SetParent(root.transform, false);
                var children = new System.Collections.Generic.List<Transform>();
                foreach (Transform child in root.transform)
                    if (child != frame && child.name != "Backdrop") children.Add(child);
                foreach (var child in children) child.SetParent(frame, false);
            }
            var frameRect = (RectTransform)frame;
            frameRect.anchorMin = frameRect.anchorMax = new Vector2(.5f, .5f);
            frameRect.pivot = new Vector2(0, 1); frameRect.sizeDelta = new Vector2(1600, 1000);
            frameRect.anchoredPosition = new Vector2(-800, 500);
            var panel = frame.Find("SettingsPanel");
            Place(panel, 420, 294, 1090, 560);
            foreach (Transform child in frame)
            {
                var label = child.GetComponent<TMP_Text>();
                if (label && label.text.Contains("更改即时")) Place(child, 452, 870, 1000, 28);
                var button = child.GetComponent<Button>();
                if (!button) continue;
                string text = button.GetComponentInChildren<TMP_Text>().text;
                if (text.Contains("01")) Place(child, 90, 294, 290, 72);
                else if (text.Contains("02")) Place(child, 90, 382, 290, 72);
                else if (text.Contains("03")) Place(child, 90, 470, 290, 72);
                else if (text.Contains("恢复")) Place(child, 90, 920, 230, 56);
                else if (text.Contains("返回")) Place(child, 1240, 920, 270, 56);
            }
            foreach (Transform page in panel)
            {
                Place(page, 0, 0, 1090, 560);
                var labels = new System.Collections.Generic.List<TMP_Text>();
                var dividers = new System.Collections.Generic.List<Transform>();
                foreach (Transform child in page)
                {
                    var text = child.GetComponent<TMP_Text>();
                    if (text) labels.Add(text);
                    if (child.name == "Divider") dividers.Add(child);
                }
                if (labels.Count == 0) continue;
                Place(labels[0].transform, 32, 24, 1026, 40);
                var controls = page.GetComponentsInChildren<SettingsControl>(true);
                int labelIndex = 1;
                for (int i = 0; i < controls.Length; i++)
                {
                    float y = 104 + i * 104;
                    var title = labels[labelIndex++]; var description = labels[labelIndex++];
                    Place(title.transform, 32, y, 640, 36);
                    Place(description.transform, 32, y + 40, 640, 28);
                    description.fontSize = 18;
                    Place(dividers[i], 32, y + 92, 1026, 1);
                    var control = controls[i];
                    var slider = control.GetComponent<Slider>();
                    if (slider)
                    {
                        var number = labels[labelIndex++];
                        Place(number.transform, 978, y + 20, 80, 40);
                        number.alignment = TextAlignmentOptions.MidlineRight;
                        Place(control.transform, 720, y + 26, 240, 28);
                        Place(control.transform.Find("Track"), 0, 10, 240, 6);
                        Place(control.transform.Find("FillArea"), 0, 10, 240, 6);
                        Place(control.transform.Find("HandleArea"), 0, 0, 240, 28);
                        slider.SetValueWithoutNotify(slider.value);
                    }
                    else Place(control.transform, 738, y + 8, 320, 56);
                }
                if (page.name == "GeneralPage")
                {
                    Place(labels[labelIndex++].transform, 32, 368, 1026, 36);
                    Place(labels[labelIndex].transform, 32, 416, 1026, 80);
                }
            }
            foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
            {
                if (text.transform.parent && text.transform.parent.GetComponent<Button>())
                {
                    var rect = text.rectTransform;
                    rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
                    rect.offsetMin = new Vector2(12, 0); rect.offsetMax = new Vector2(-12, 0);
                    text.alignment = TextAlignmentOptions.Center;
                }
                text.margin = Vector4.zero;
                text.enableWordWrapping = false;
                text.overflowMode = TextOverflowModes.Ellipsis;
            }
        }

        GameObject[] pages = new GameObject[3];
        Button resetButton, backButton;
        void Build()
        {
            var root = (RectTransform)transform;
            var backdrop = Box(root, "Backdrop", 0, 0, 1600, 1000, Ink);
            backdrop.anchorMin = Vector2.zero; backdrop.anchorMax = Vector2.one; backdrop.sizeDelta = Vector2.zero;
            var artObject = new GameObject("OrbitArtwork", typeof(RectTransform)); artObject.transform.SetParent(root, false);
            var art = (RectTransform)artObject.transform; art.anchorMin = art.anchorMax = art.pivot = new Vector2(0, 1);
            art.anchoredPosition = new Vector2(1150, 0); art.sizeDelta = new Vector2(450, 1000);
            art.gameObject.AddComponent<SettingsOrbitGraphic>().color = Accent;
            Label(root, "SHOOTSTAR  /  FLIGHT SYSTEMS", 90, 60, 1100, 32, 20, Accent);
            Label(root, "设置", 86, 108, 700, 78, 60, Color.white);
            Label(root, "调整你的飞行体验", 90, 198, 900, 34, 24, Muted);
            Box(root, "HeaderRule", 90, 254, 1420, 2, new Color( .25f, .45f, .55f, .5f));
            string[] titles = { "01   声音", "02   显示", "03   通用" };
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                tabs[i] = Button(root, titles[i], 90, 304 + i * 92, 290, 72, () => ShowTab(index));
            }
            Label(root, "舰载系统\n\nPERSONAL CONFIGURATION\n设置自动保存至本机", 106, 680, 280, 120, 18, Muted);
            content = Box(root, "SettingsPanel", 420, 294, 1090, 520, Panel);
            status = Label(root, "更改即时生效 · 离开时保存", 440, 837, 1050, 32, 20, Muted);
            resetButton = Button(root, "恢复默认", 90, 900, 230, 62, () => {});
            backButton = Button(root, "返回  /  ESC", 1240, 900, 270, 62, () => {});
            var holder = content;
            for (int i = 0; i < 3; i++)
            {
                content = Box(holder, new[] { "AudioPage", "DisplayPage", "GeneralPage" }[i], 0, 0, 1090, 520, Color.clear);
                pages[i] = content.gameObject;
                ShowTab(i);
                pages[i].SetActive(i == 0);
            }
        }

        public void ShowTab(int index)
        {
            first = null;

            for (int i = 0; i < tabs.Length; i++)
                tabs[i].GetComponent<Image>().color = i == index ? new Color(.12f, .4f, .43f) : Panel;
            Label(content, index == 0 ? "声音 / AUDIO" : index == 1 ? "显示 / DISPLAY" : "通用 / GENERAL", 32, 22, 950, 40, 28, Accent);
            if (index == 0)
            {
                Volume("总音量", "控制所有游戏声音", "Master", GameSettings.Master, 100);
                Volume("背景音乐", "航行与战斗配乐", "Music", GameSettings.Music, 226);
                Volume("游戏音效", "武器、爆炸与交互声音", "Effects", GameSettings.Effects, 352);
            }
            else if (index == 1)
            {
                Switch("全屏模式", "在全屏与窗口之间切换", "Fullscreen", Screen.fullScreen, 96);
                Switch("垂直同步", "减少画面撕裂 · 开启时由屏幕决定帧率", "VSync", true, 192);
                Cycle("帧率上限", "关闭垂直同步后生效", "FrameRate", new[] { 30, 60, 120, 144, -1 }, new[] { "30 FPS", "60 FPS", "120 FPS", "144 FPS", "无限制" }, 120, 288);
                var values = new int[QualitySettings.names.Length]; for (int i = 0; i < values.Length; i++) values[i] = i;
                Cycle("画面质量", "使用游戏预设的渲染质量", "Quality", values, QualitySettings.names, QualitySettings.GetQualityLevel(), 384);
            }
            else
            {
                Switch("后台运行", "切换到其他窗口时保持游戏运行", "Background", true, 100);
                Switch("显示帧率", "在屏幕右上角显示实时 FPS", "FPS", false, 226);
                Label(content, "操作提示", 32, 366, 900, 32, 24, Accent);
                Label(content, "鼠标点击 / 拖动    ·    方向键 / 手柄导航\nEnter / A 确认    ·    Esc / B 返回", 32, 410, 980, 68, 22, Muted);
            }
        }
        void Row(string title, string description, float y)
        {
            Label(content, title, 32, y, 480, 38, 26, Color.white);
            Label(content, description, 32, y + 42, 650, 30, 18, Muted);
            Box(content, "Divider", 32, y + 88, 1026, 1, new Color(.2f, .32f, .4f, .4f));
        }
        void Volume(string title, string description, string key, float value, float y)
        {
            Row(title, description, y);
            var number = Label(content, Mathf.RoundToInt(value * 100) + "%", 942, y, 100, 40, 26, Accent);
            var rect = Box(content, title + "Slider", 670, y + 42, 360, 28, Color.clear);
            var slider = rect.gameObject.AddComponent<Slider>();
            var track = Box(rect, "Track", 0, 10, 360, 6, new Color(.24f, .35f, .44f));
            var fillArea = Box(rect, "FillArea", 0, 10, 360, 6, Color.clear);
            var fill = Box(fillArea, "Fill", 0, 0, 360, 6, Accent);
            var handleArea = Box(rect, "HandleArea", 0, 0, 360, 28, Color.clear);
            var handle = Box(handleArea, "Handle", 0, 0, 18, 28, Color.white);
            fill.anchorMin = Vector2.zero; fill.anchorMax = Vector2.one; fill.offsetMin = fill.offsetMax = Vector2.zero;
            handle.anchorMin = new Vector2(0, 0); handle.anchorMax = new Vector2(0, 1); handle.sizeDelta = new Vector2(18, 0); handle.anchoredPosition = Vector2.zero;
            slider.fillRect = fill; slider.handleRect = handle; slider.targetGraphic = handle.GetComponent<Image>();
            var binding = rect.gameObject.AddComponent<SettingsControl>(); binding.Configure(key, slider, number);
            slider.value = value; slider.navigation = new Navigation { mode = Navigation.Mode.Automatic };
            Tint(slider); slider.onValueChanged.AddListener(v => { GameSettings.Set(key, v); number.text = Mathf.RoundToInt(v * 100) + "%"; });
        }
        void Switch(string title, string description, string key, bool fallback, float y)
        {
            Row(title, description, y);
            Button button = null;
            Action refresh = () => button.GetComponentInChildren<TMP_Text>().text = GameSettings.Get(key, fallback ? 1 : 0) > .5f ? "开启  ●" : "关闭  ○";
            button = Button(content, "", 850, y + 4, 190, 58, () => { GameSettings.Set(key, GameSettings.Get(key, fallback ? 1 : 0) > .5f ? 0 : 1); refresh(); });
            refresh();
            button.gameObject.AddComponent<SettingsControl>().Configure(key, null, button.GetComponentInChildren<TMP_Text>(), button);
        }
        void Cycle(string title, string description, string key, int[] values, string[] names, int fallback, float y)
        {
            Row(title, description, y);
            int current = Array.IndexOf(values, (int)GameSettings.Get(key, fallback)); if (current < 0) current = 0;
            Button button = null;
            button = Button(content, names[current] + "  ›", 760, y + 4, 280, 58, () => { current = (current + 1) % values.Length; GameSettings.Set(key, values[current]); button.GetComponentInChildren<TMP_Text>().text = names[current] + "  ›"; });
            button.gameObject.AddComponent<SettingsControl>().Configure(key, null, button.GetComponentInChildren<TMP_Text>(), button);
        }
        static void Tint(Selectable selectable)
        {
            var colors = selectable.colors; colors.normalColor = Color.white; colors.highlightedColor = new Color(.55f, 1, .92f); colors.selectedColor = new Color(.55f, 1, .92f); colors.pressedColor = new Color(.3f, .65f, .6f); colors.fadeDuration = .12f; selectable.colors = colors;
        }
        Button Button(Transform parent, string text, float x, float y, float w, float h, Action action)
        {
            var rect = Box(parent, text + "Button", x, y, w, h, new Color(.18f, .3f, .37f));
            var button = rect.gameObject.AddComponent<Button>(); button.targetGraphic = rect.GetComponent<Image>(); Tint(button);
            var label = Label(rect, text, 12, 0, w - 24, h, 23, Color.white); label.alignment = TextAlignmentOptions.Center;
            button.onClick.AddListener(() => action()); if (!first) first = button;
            return button;
        }
        internal static RectTransform Box(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform; rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(w, h);
            go.GetComponent<Image>().color = color; go.GetComponent<Image>().raycastTarget = color.a > 0;
            return rect;
        }
        static TMP_Text Label(Transform parent, string text, float x, float y, float w, float h, int size, Color color)
        {
            var go = new GameObject("Label", typeof(RectTransform)); go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform; rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(w, h);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>(); label.font = Resources.Load<TMP_FontAsset>("Fonts/Text");
            label.text = text; label.fontStyle = FontStyles.Bold; label.fontSize = size; label.color = color; label.raycastTarget = false;
            return label;
        }
    }
}
