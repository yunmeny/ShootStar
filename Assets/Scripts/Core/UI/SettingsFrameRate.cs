using Core.SystemModules;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Core.UI
{
    public sealed class SettingsFrameRate : MonoBehaviour
    {
        TMP_Text label;
        float elapsed;
        int frames;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Initialize()
        {
            var go = new GameObject("SettingsFrameRate", typeof(Canvas), typeof(CanvasScaler), typeof(SettingsFrameRate));
            DontDestroyOnLoad(go);
            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            go.GetComponent<Canvas>().sortingOrder = 1000;
        }
        void Awake()
        {
            var go = new GameObject("FPS", typeof(RectTransform), typeof(TextMeshProUGUI)); go.transform.SetParent(transform, false);
            var rect = (RectTransform)go.transform; rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-16, -12); rect.sizeDelta = new Vector2(150, 36);
            label = go.GetComponent<TextMeshProUGUI>(); label.font = Resources.Load<TMP_FontAsset>("Fonts/Text");
            label.fontSize = 20; label.alignment = TextAlignmentOptions.Right; label.raycastTarget = false;
        }
        void Update()
        {
            bool visible = GameSettings.Get("FPS", 0) > .5f; label.enabled = visible;
            if (!visible) { frames = 0; elapsed = 0; return; }
            elapsed += Time.unscaledDeltaTime; frames++;
            if (elapsed < .4f) return;
            label.text = Mathf.RoundToInt(frames / elapsed) + " FPS"; frames = 0; elapsed = 0;
        }
    }
}
