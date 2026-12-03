using TMPro;
using UnityEditor;
using UnityEngine;

// Converts repeated visuals into nested prefab instances. Existing source prefabs
// are reused, so rebuilding the screen preserves edits made to shared visuals.
public static class RunUpgradePrefabExtraction
{
    public const string CardPath = "Assets/Prefabs/UI/RunUpgradeCard.prefab";
    public const string RefreshPath = "Assets/Prefabs/UI/RunUpgradeRefreshButton.prefab";
    const string ScreenPath = "Assets/Resources/UI/RunUpgradeCanvas.prefab";

    [MenuItem("Tools/ShootStar/Extract Shared Upgrade UI Prefabs")]
    public static void Extract()
    {
        var root = PrefabUtility.LoadPrefabContents(ScreenPath);
        try
        {
            NestCards(root);
            PrefabUtility.SaveAsPrefabAsset(root, ScreenPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    public static void NestCards(GameObject root)
    {
        var choices = root.transform.Find("Backdrop/Choices");
        if (choices.Find("Slot1")) return;
        var first = choices.Find("Upgrade1");
        var refresh = AssetDatabase.LoadAssetAtPath<GameObject>(RefreshPath);
        if (!refresh)
        {
            var copy = Object.Instantiate(first.Find("RefreshButton").gameObject);
            try { copy.name = "RefreshButton"; refresh = PrefabUtility.SaveAsPrefabAsset(copy, RefreshPath); }
            finally { Object.DestroyImmediate(copy); }
        }
        var card = AssetDatabase.LoadAssetAtPath<GameObject>(CardPath);
        if (!card)
        {
            var copy = Object.Instantiate(first.gameObject);
            try
            {
                copy.name = "UpgradeCard";
                var rect = (RectTransform)copy.transform;
                rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                copy.transform.Find("Index").GetComponent<TextMeshProUGUI>().text = "01    /    MODULE";
                Object.DestroyImmediate(copy.transform.Find("RefreshButton").gameObject);
                PrefabUtility.InstantiatePrefab(refresh, copy.transform);
                card = PrefabUtility.SaveAsPrefabAsset(copy, CardPath);
            }
            finally { Object.DestroyImmediate(copy); }
        }
        for (int i = 0; i < 3; i++)
        {
            var original = (RectTransform)choices.Find("Upgrade" + (i + 1));
            var slot = new GameObject("Slot" + (i + 1), typeof(RectTransform)).GetComponent<RectTransform>();
            slot.SetParent(choices, false);
            slot.anchorMin = original.anchorMin; slot.anchorMax = original.anchorMax;
            slot.pivot = original.pivot; slot.sizeDelta = original.sizeDelta;
            slot.anchoredPosition = original.anchoredPosition;
            PrefabUtility.InstantiatePrefab(card, slot);
            Object.DestroyImmediate(original.gameObject);
        }
    }
}
