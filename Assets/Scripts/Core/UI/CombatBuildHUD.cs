using Core.SystemModules;
using TMPro;
using UnityEngine;

namespace Core.UI
{
    public class CombatBuildHUD : MonoBehaviour
    {
        private Canvas canvas;
        private TextMeshProUGUI status;
        private RunUpgradeController upgrades;
        private float nextRefresh;
        private TextMeshProUGUI level, progress, hint;
        private RectTransform fill;

        private void Awake()
        {
            upgrades = GetComponent<RunUpgradeController>();
            var prefab = Resources.Load<GameObject>("UI/RunExperienceHUD");
            if (!prefab) throw new System.InvalidOperationException("Missing UI/RunExperienceHUD prefab.");
            var root = Instantiate(prefab, transform, false);
            canvas = root.GetComponent<Canvas>();
            var panel = root.transform.Find("ExperiencePanel");
            level = panel.Find("Level").GetComponent<TextMeshProUGUI>();
            progress = panel.Find("Progress").GetComponent<TextMeshProUGUI>();
            hint = panel.Find("Hint").GetComponent<TextMeshProUGUI>();
            fill = (RectTransform)panel.Find("Track/Fill");
            status = root.transform.Find("BuildStatus").GetComponent<TextMeshProUGUI>();
        }

        private void Update()
        {
            canvas.enabled = GameManager.GameState == GameState.Play;
            if (!canvas.enabled) return;
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + 0.1f;
            var run = upgrades.Run;
            string text = "";
            if (run.HasSlipstream) text = "翻滚加速 " + upgrades.Combat.BoostRemaining.ToString("0.0") + " 秒";
            if (run.HasKineticBattery) text += "  |  充能 " + upgrades.Combat.Charge + "/100";
            if (run.HasReclaimer) text += "  |  导弹回收 " + upgrades.Combat.ReclaimerProgress + "/3";
            if (!string.IsNullOrEmpty(upgrades.CombatMessage)) text += "\n" + upgrades.CombatMessage;
            if (EenemyManager.Instance.ActiveTimeline)
            {
                var director = EenemyManager.Instance;
                text = "遭遇编排 " + director.ProgressLabel + "  |  SEED " + director.EncounterSeed +
                    "  |  撤离 " + director.EncounterEscaped + "  |  " + director.EncounterStatus + "\n" + director.EncounterHint + "\n" + text;
            }
            var experience = upgrades.Experience;
            level.text = "LV. " + experience.Level;
            progress.text = "经验  " + experience.Parts + " / " + experience.RequiredParts;
            hint.text = experience.CanLevelUp ? "经验已满 · 即将获得改装" : "回收零件获得经验 · 升级可选一项改装";
            fill.anchorMax = new Vector2(Mathf.Clamp01((float)experience.Parts / experience.RequiredParts), 1f);
            status.text = text.Trim(' ', '|', '\n');
        }
    }
}
