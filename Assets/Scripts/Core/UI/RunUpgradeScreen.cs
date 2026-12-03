using Core.SystemModules;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Core.UI
{
    // Layout and artwork live in Resources/UI/RunUpgradeCanvas.prefab.
    public class RunUpgradeScreen : MonoBehaviour
    {
        [SerializeField, Min(0.05f)] private float entranceDuration = 0.42f;
        [SerializeField, Min(0f)] private float cardStagger = 0.1f;
        [SerializeField] private float entranceDistance = 90f;
        [SerializeField, Min(0.05f)] private float confirmationDuration = 0.3f;
        [SerializeField, Min(0.05f)] private float exitDuration = 0.32f;
        private readonly Color[] cardColors = new Color[3];
        private readonly RectTransform[] cardRects = new RectTransform[3];
        private readonly CanvasGroup[] cardGroups = new CanvasGroup[3];
        private readonly Vector2[] cardPositions = new Vector2[3];
        private CanvasGroup backdropGroup;
        private RunUpgradeController controller;
        private readonly UnityEngine.UI.Button[] refreshButtons = new UnityEngine.UI.Button[3];
        private TextMeshProUGUI refreshLabel;

        public bool CanSelect { get; private set; }
        private GameObject root;
        private TextMeshProUGUI heading;
        private TextMeshProUGUI summary;
        internal static TMP_FontAsset ChineseFont => Resources.Load<TMP_FontAsset>("Fonts/Text");
        private readonly UnityEngine.UI.Button[] buttons = new UnityEngine.UI.Button[3];
        private readonly TextMeshProUGUI[] labels = new TextMeshProUGUI[3];

        public void Initialize(RunUpgradeController controller)
        {
            this.controller = controller;
            var prefab = Resources.Load<GameObject>("UI/RunUpgradeCanvas");
            if (!prefab) throw new System.InvalidOperationException("Missing UI/RunUpgradeCanvas prefab.");
            root = Instantiate(prefab, transform, false);
            var backdrop = root.transform.Find("Backdrop");
            backdropGroup = backdrop.GetComponent<CanvasGroup>();
            if (!backdropGroup) backdropGroup = backdrop.gameObject.AddComponent<CanvasGroup>();
            heading = backdrop.Find("Heading").GetComponent<TextMeshProUGUI>();
            summary = (backdrop.Find("SummaryPanel/RunSummary") ?? backdrop.Find("RunSummary")).GetComponent<TextMeshProUGUI>();
            for (int i = 0; i < buttons.Length; i++)
            {
                int choiceIndex = i;
                var card = backdrop.Find("Choices/Slot" + (i + 1) + "/RunUpgradeCard");
                card.Find("Index").GetComponent<TextMeshProUGUI>().text = "0" + (i + 1) + "    /    MODULE";
                cardRects[i] = (RectTransform)card;
                cardPositions[i] = cardRects[i].anchoredPosition;
                cardGroups[i] = card.GetComponent<CanvasGroup>();
                if (!cardGroups[i]) cardGroups[i] = card.gameObject.AddComponent<CanvasGroup>();
                buttons[i] = card.GetComponent<UnityEngine.UI.Button>();
                cardColors[i] = buttons[i].targetGraphic.color;
                labels[i] = card.Find("Description").GetComponent<TextMeshProUGUI>();
                buttons[i].onClick.AddListener(() => controller.Select(choiceIndex));
            }
            refreshLabel = backdrop.Find("RefreshBudget").GetComponent<TextMeshProUGUI>();
            for (int i = 0; i < buttons.Length; i++)
            {
                int index = i;
                refreshButtons[i] = cardRects[i].Find("RunUpgradeRefreshButton").GetComponent<UnityEngine.UI.Button>();
                refreshButtons[i].onClick.AddListener(() => controller.RefreshChoice(index));
                refreshButtons[i].navigation = new UnityEngine.UI.Navigation
                {
                    mode = UnityEngine.UI.Navigation.Mode.Explicit, selectOnUp = buttons[i],
                    selectOnLeft = refreshButtons[(i + 2) % 3]
                };
            }
            for (int i = 0; i < buttons.Length; i++)
                refreshButtons[i].navigation = new UnityEngine.UI.Navigation
                {
                    mode = UnityEngine.UI.Navigation.Mode.Explicit, selectOnUp = buttons[i],
                    selectOnLeft = refreshButtons[(i + 2) % 3], selectOnRight = refreshButtons[(i + 1) % 3]
                };
            // Explicit navigation keeps left/right and controller selection inside this modal.
            for (int i = 0; i < 3; i++)
                buttons[i].navigation = new UnityEngine.UI.Navigation
                {
                    mode = UnityEngine.UI.Navigation.Mode.Explicit,
                    selectOnLeft = buttons[(i + 2) % 3], selectOnRight = buttons[(i + 1) % 3],
                    selectOnDown = refreshButtons[i]
                };
            root.SetActive(false);
        }

        public void Show(int level, RunUpgradeDefinition[] choices, RunUpgradeState run)
        {
            StopAllCoroutines();
            CanSelect = false;
            UpdateRefreshButtons(false);
            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i].interactable = false;
                buttons[i].targetGraphic.color = cardColors[i];
            }
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
            heading.text = "升级至 Lv." + level + " / 战地改装";
            for (int i = 0; i < choices.Length; i++)
            {
                SetCardText(i, choices[i], run);
            }
            summary.text = "已改装 " + run.Selections + " 次  |  主炮伤害 " + run.MainGunDamageMultiplier.ToString("0.00") +
                " 倍  |  射速 " + run.FireRateMultiplier.ToString("0.00") + " 倍  |  机体 " + run.HullMultiplier.ToString("0.00") + " 倍\n" +
                BuildSummary(run);
            root.SetActive(true);
            if (UIInput.Instance) UIInput.Instance.EnableUIInput();
            StartCoroutine(EnterAndArm());
        }

        private void SetCardText(int i, RunUpgradeDefinition choice, RunUpgradeState run)
        {
            string rank = choice.IsService ? "即时补给" : "等级 " + (run.Rank(choice.Id) + 1) + " / " + choice.MaxRank;
            labels[i].text = "<color=#67E4ED>" + rank + "</color>\n\n<b>" + choice.Title + "</b>\n\n" + choice.Description;
            if (choice.Prerequisite.HasValue)
                labels[i].text += "\n\n<color=#67E4ED>前置：" + RunUpgradeState.Definition(choice.Prerequisite.Value).Title + "（已安装）</color>";
        }

        private void UpdateRefreshButtons(bool enabled)
        {
            refreshLabel.text = "本局刷新  " + controller.RefreshesRemaining + " / " + RunUpgradeController.BaseRefreshes;
            for (int i = 0; i < buttons.Length; i++)
            {
                refreshButtons[i].interactable = enabled && controller.RefreshesRemaining > 0;
                var nav = buttons[i].navigation;
                nav.selectOnDown = controller.RefreshesRemaining > 0 ? refreshButtons[i] : null;
                buttons[i].navigation = nav;
            }
        }

        public void RefreshCard(int index, RunUpgradeDefinition choice, RunUpgradeState run)
        {
            StopAllCoroutines();
            CanSelect = false;
            foreach (var button in buttons) button.interactable = false;
            UpdateRefreshButtons(false);
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
            SetCardText(index, choice, run);
            StartCoroutine(AnimateRefresh(index));
        }

        private IEnumerator AnimateRefresh(int index)
        {
            float elapsed = 0f;
            float duration = Mathf.Max(0.05f, entranceDuration);
            while (elapsed < duration)
            {
                float t = Mathf.Clamp01(elapsed / duration);
                cardGroups[index].alpha = t;
                cardRects[index].localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, 1f - Mathf.Pow(1f - t, 3f));
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            cardGroups[index].alpha = 1f;
            cardRects[index].localScale = Vector3.one;
            yield return ArmAfterRelease();
        }

        private static string BuildSummary(RunUpgradeState run)
        {
            string main = run.HasSplit ? "穿透 + 分裂" : run.HasPierce ? "穿透" : "标准";
            string missile = run.HasReclaimer ? "弹头回收" : run.HasChainDetonation ? "连锁引爆" : run.HasWideWarhead ? "扩域爆炸" : "标准";
            string maneuver = run.HasOverdriveRelay ? "极速继电" : run.HasKineticBattery ? "动能电池" : run.HasSlipstream ? "翻滚加速" : "标准";
            return "主炮：" + main + "  |  导弹：" + missile + "  |  机动：" + maneuver;
        }

        private IEnumerator EnterAndArm()
        {
            // Unscaled time keeps the modal animated while the wave controller pauses gameplay.
            backdropGroup.alpha = 0f;
            for (int i = 0; i < cardRects.Length; i++)
            {
                cardGroups[i].alpha = 0f;
                cardRects[i].anchoredPosition = cardPositions[i] + Vector2.down * entranceDistance;
                cardRects[i].localScale = Vector3.one * 0.92f;
            }
            float elapsed = 0f;
            float duration = Mathf.Max(0.05f, entranceDuration);
            float stagger = Mathf.Max(0f, cardStagger);
            float total = duration + stagger * (cardRects.Length - 1);
            while (elapsed < total)
            {
                elapsed += Time.unscaledDeltaTime;
                backdropGroup.alpha = Mathf.Clamp01(elapsed / 0.2f);
                for (int i = 0; i < cardRects.Length; i++)
                {
                    float t = Mathf.Clamp01((elapsed - i * stagger) / duration);
                    float eased = 1f - Mathf.Pow(1f - t, 3f);
                    cardGroups[i].alpha = t;
                    cardRects[i].anchoredPosition = cardPositions[i] + Vector2.down * entranceDistance * (1f - eased);
                    cardRects[i].localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, eased);
                }
                yield return null;
            }
            backdropGroup.alpha = 1f;
            for (int i = 0; i < cardRects.Length; i++)
            {
                cardGroups[i].alpha = 1f;
                cardRects[i].anchoredPosition = cardPositions[i];
                cardRects[i].localScale = Vector3.one;
            }
            yield return ArmAfterRelease();
        }

        private IEnumerator ArmAfterRelease()
        {
            // Let the newly enabled UI actions process their initial state while cards are locked.
            yield return null;
            do
            {
                while (UIInput.Instance && UIInput.Instance.IsConfirmationHeld) yield return null;
                // Drain pointer-up/click and submit events before making the cards interactive.
                // Use frames rather than scaled time: the game is frozen during refit.
                yield return null;
            } while (UIInput.Instance && UIInput.Instance.IsConfirmationHeld);

            foreach (var button in buttons) button.interactable = true;
            CanSelect = true;
            UpdateRefreshButtons(true);
            if (UIInput.Instance) UIInput.Instance.SelectUI(buttons[0]);
        }

        public void PlaySelection(int index, System.Action onComplete)
        {
            if (!CanSelect || index < 0 || index >= buttons.Length) return;
            StopAllCoroutines();
            CanSelect = false;
            foreach (var button in buttons) button.interactable = false;
            UpdateRefreshButtons(false);
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
            StartCoroutine(ConfirmAndExit(index, onComplete));
        }

        private IEnumerator ConfirmAndExit(int selected, System.Action onComplete)
        {
            float elapsed = 0f;
            float duration = Mathf.Max(0.05f, confirmationDuration);
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float pulse = Mathf.Sin(t * Mathf.PI);
                for (int i = 0; i < cardRects.Length; i++)
                {
                    bool chosen = i == selected;
                    cardRects[i].localScale = Vector3.one * (chosen ? 1f + 0.065f * pulse + 0.025f * t : 1f - 0.05f * t);
                    cardGroups[i].alpha = chosen ? 1f : Mathf.Lerp(1f, 0.28f, t);
                }
                buttons[selected].targetGraphic.color = Color.Lerp(cardColors[selected], new Color(0.5f, 1f, 1f, 1f), t);
                yield return null;
            }
            elapsed = 0f;
            duration = Mathf.Max(0.05f, exitDuration);
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = t * t;
                backdropGroup.alpha = 1f - eased;
                for (int i = 0; i < cardRects.Length; i++)
                {
                    bool chosen = i == selected;
                    cardRects[i].anchoredPosition = cardPositions[i] + (chosen ? Vector2.up : Vector2.down) * (chosen ? 110f : 65f) * eased;
                    cardRects[i].localScale = Vector3.one * Mathf.Lerp(chosen ? 1.025f : 0.95f, chosen ? 1.07f : 0.9f, eased);
                }
                yield return null;
            }
            root.SetActive(false);
            onComplete?.Invoke();
        }

        public void Hide()
        {
            StopAllCoroutines();
            CanSelect = false;
            UpdateRefreshButtons(false);
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
            root.SetActive(false);
        }

    }
}
