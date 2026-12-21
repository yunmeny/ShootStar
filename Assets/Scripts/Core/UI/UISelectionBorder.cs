using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Core.UI
{
    /// <summary>Independent focus decoration; does not change the control's tint or animation.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(Selectable))]
    public sealed class UISelectionBorder : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField, Min(1f)] float thickness = 2f;
        [SerializeField] Color borderColor = Color.white;
        [Tooltip("Extra space on the left, bottom, right and top of the control.")]
        [SerializeField] Vector4 padding = new Vector4(3, 3, 3, 3);
        Selectable control;
        GameObject border;
        PointerEventData pointer;

        void Awake()
        {
            control = GetComponent<Selectable>();
            var rect = new GameObject("SelectionBorder", typeof(RectTransform), typeof(LayoutElement)).GetComponent<RectTransform>();
            rect.SetParent(transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(-padding.x, -padding.y);
            rect.offsetMax = new Vector2(padding.z, padding.w);
            rect.GetComponent<LayoutElement>().ignoreLayout = true;
            border = rect.gameObject;
            Edge(rect, "Bottom", Vector2.zero, Vector2.right, Vector2.zero, new Vector2(0, thickness));
            Edge(rect, "Top", Vector2.up, Vector2.one, new Vector2(0, -thickness), Vector2.zero);
            Edge(rect, "Left", Vector2.zero, Vector2.up, new Vector2(0, thickness), new Vector2(thickness, -thickness));
            Edge(rect, "Right", Vector2.right, Vector2.one, new Vector2(-thickness, thickness), new Vector2(0, -thickness));
            border.SetActive(false);
        }

        void Edge(RectTransform parent, string name, Vector2 min, Vector2 max, Vector2 insetMin, Vector2 insetMax)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image)).GetComponent<UnityEngine.UI.Image>();
            image.transform.SetParent(parent, false);
            image.rectTransform.anchorMin = min;
            image.rectTransform.anchorMax = max;
            image.rectTransform.offsetMin = insetMin;
            image.rectTransform.offsetMax = insetMax;
            image.color = borderColor;
            image.raycastTarget = false;
        }

        void LateUpdate()
        {
            // Inspect the nearest control so hovering a nested refresh button does not highlight its card.
            var hit = pointer == null ? null : pointer.pointerCurrentRaycast.gameObject;
            bool hovered = hit && hit.GetComponentInParent<Selectable>() == control;
            bool focused = EventSystem.current && EventSystem.current.currentSelectedGameObject == gameObject;
            bool visible = control.IsActive() && control.IsInteractable() && (hovered || focused);
            if (border.activeSelf != visible) border.SetActive(visible);
        }

        public void OnPointerEnter(PointerEventData eventData) { pointer = eventData; }
        public void OnPointerExit(PointerEventData eventData) { if (pointer == eventData) pointer = null; }
        void OnDisable()
        {
            pointer = null;
            if (border) border.SetActive(false);
        }

#if UNITY_EDITOR
        public static void AttachToControls(GameObject root)
        {
            foreach (var selectable in root.GetComponentsInChildren<Selectable>(true))
            {
                var effect = selectable.GetComponent<UISelectionBorder>();
                if (!effect) effect = selectable.gameObject.AddComponent<UISelectionBorder>();
                if (selectable is Slider && selectable.GetComponent<SettingsControl>())
                    effect.padding = new Vector4(696, 54, 106, 30);
            }
        }
#endif
    }
}
