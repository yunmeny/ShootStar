using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class RunExperienceHUDBuilder
{
    [MenuItem("Tools/ShootStar/Rebuild Experience HUD Prefab")]
    public static void Build()
    {
        var root = new GameObject("RunExperienceHUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        try
        {
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = .5f;
            var panel = Box("ExperiencePanel", root.transform, new Vector2(.32f,.88f), new Vector2(.68f,.98f), new Color(.015f,.035f,.06f,.92f));
            Box("Accent", panel, new Vector2(0,0), new Vector2(.005f,1), new Color(.3f,.86f,.93f));
            Label("Level", panel, new Vector2(.025f,.53f), new Vector2(.23f,.94f), 30, "LV. 1", new Color(.4f,.9f,.95f));
            Label("Progress", panel, new Vector2(.24f,.53f), new Vector2(.97f,.94f), 24, "经验  0 / 30", Color.white).alignment = TextAlignmentOptions.MidlineRight;
            var track = Box("Track", panel, new Vector2(.03f,.36f), new Vector2(.97f,.45f), new Color(.09f,.18f,.23f));
            Box("Fill", track, Vector2.zero, new Vector2(0,1), new Color(.3f,.86f,.93f));
            Label("Hint", panel, new Vector2(.03f,.04f), new Vector2(.97f,.31f), 21, "回收零件获得经验 · 升级可选一项改装", new Color(.72f,.84f,.9f));
            var status = Label("BuildStatus", root.transform, new Vector2(.24f,.73f), new Vector2(.76f,.87f), 21, "", new Color(.65f,.9f,1f));
            status.alignment = TextAlignmentOptions.Top;
            status.gameObject.AddComponent<Outline>().effectColor = Color.black;
            PrefabUtility.SaveAsPrefabAsset(root, "Assets/Resources/UI/RunExperienceHUD.prefab");
        }
        finally { Object.DestroyImmediate(root); }
    }

    static RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = min; rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }
    static RectTransform Box(string name, Transform parent, Vector2 min, Vector2 max, Color color)
    {
        var rect = Rect(name, parent, min, max);
        var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
        image.color = color; image.raycastTarget = false;
        return rect;
    }
    static TextMeshProUGUI Label(string name, Transform parent, Vector2 min, Vector2 max, int size, string value, Color color)
    {
        var text = Rect(name, parent, min, max).gameObject.AddComponent<TextMeshProUGUI>();
        text.font = Resources.Load<TMP_FontAsset>("Fonts/Text");
        text.fontSize = size; text.text = value; text.color = color;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.raycastTarget = false;
        return text;
    }
}
