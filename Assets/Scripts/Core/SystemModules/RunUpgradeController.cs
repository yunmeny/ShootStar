using System.Collections;
using Core.UI;
using UnityEngine;

namespace Core.SystemModules
{
    // Created by the Gameplay wave manager, so direct scene entry and Retry use the same path.
    public class RunUpgradeController : Singleton<RunUpgradeController>
    {
        public RunUpgradeState Run { get; } = new RunUpgradeState();
        public RunExperienceState Experience { get; } = new RunExperienceState();
        public bool HasPendingUpgrades => IsChoosing || Experience.CanLevelUp;
        public CombatBuildState Combat { get; } = new CombatBuildState();
        public string CombatMessage { get; private set; }
        private float messageTime;
        public bool IsChoosing { get; private set; }
        public const int BaseRefreshes = 3;
        // Run-local budget: initialized once, shared by all level-up refits.
        public int RefreshesRemaining { get; private set; } = BaseRefreshes;
        public RunUpgradeDefinition[] Choices { get; private set; }
        private readonly System.Random random = new System.Random();
        private Player player;
        private RunUpgradeScreen screen;
        public const int MaxActiveFragments = 32;
        public int ActiveFragments { get; private set; }

        public bool TryReserveFragment()
        {
            if (ActiveFragments >= MaxActiveFragments) return false;
            ActiveFragments++;
            return true;
        }

        public void ReleaseFragment() => ActiveFragments = Mathf.Max(0, ActiveFragments - 1);

        private void Start() => gameObject.AddComponent<CombatBuildHUD>();

        private void Update()
        {
            if (GameManager.GameState != GameState.Play) return;
            if (!IsChoosing && Experience.CanLevelUp) StartCoroutine(ChooseOnLevelUp());
            Combat.Tick(Time.deltaTime);
            messageTime -= Time.deltaTime;
            if (messageTime <= 0f) CombatMessage = null;
        }

        public void ReportCombatEvent(string message)
        {
            CombatMessage = message;
            messageTime = 2.5f;
        }

        public void AwardParts(int amount)
        {
            if (GameManager.GameState != GameState.Play && GameManager.GameState != GameState.UpgradeSelection) return;
            Experience.Add(amount);
            ReportCombatEvent("回收零件 +" + amount);
        }

        private IEnumerator ChooseOnLevelUp()
        {
            if (GameManager.GameState != GameState.Play || IsChoosing) yield break;
            player = FindFirstObjectByType<Player>();
            if (!player) yield break;
            if (!screen)
            {
                screen = gameObject.AddComponent<RunUpgradeScreen>();
                screen.Initialize(this);
            }

            if (!Experience.TryLevelUp()) yield break;
            Choices = Run.RollChoices(random);
            IsChoosing = true;
            TimeController.Instance.BeginUpgradeSelection();
            player.BeginUpgradeSelection();
            screen.Show(Experience.Level, Choices, Run);
            yield return new WaitUntil(() => !IsChoosing);
        }

        public void RefreshChoice(int index)
        {
            if (!IsChoosing || !screen || !screen.CanSelect || RefreshesRemaining <= 0 ||
                index < 0 || index >= Choices.Length ||
                GameManager.GameState != GameState.UpgradeSelection) return;
            var replacement = Run.RollReplacement(random, Choices);
            if (replacement == null) return;
            Choices[index] = replacement;
            RefreshesRemaining--;
            screen.RefreshCard(index, replacement, Run);
        }

        public void Select(int index)
        {
            if (!IsChoosing || !screen || !screen.CanSelect || GameManager.GameState != GameState.UpgradeSelection ||
                index < 0 || index >= Choices.Length) return;
            var choice = Choices[index];
            if (!Run.TryApply(choice.Id)) return;
            // PlaySelection locks input synchronously, so repeated submits cannot apply twice.
            // Keep IsChoosing true until the exit finishes so the wave coroutine stays paused.
            screen.PlaySelection(index, () => CompleteSelection(choice));
        }

        private void CompleteSelection(RunUpgradeDefinition choice)
        {
            if (!this || !IsChoosing) return;
            player.RefreshRunUpgrades();
            switch (choice.Id)
            {
                case RunUpgradeId.Repair: player.RestoreHealth(player.MaximumHealth * 0.5f); break;
                case RunUpgradeId.Missiles: player.GetComponent<MissileSystem>().AddMissile(5); break;
                case RunUpgradeId.Energy:
                    PlayerOverdrive.off.Invoke();
                    PlayerEnergy.Instance.AccumulateEnergy(50, false);
                    break;
            }
            if (Run.HasWideWarhead) player.GetComponent<MissileSystem>().AddMissile(2);
            if (UIInput.Instance) UIInput.Instance.DisableUIInput();
            TimeController.Instance.EndUpgradeSelection();
            player.EndUpgradeSelection();
            IsChoosing = false;
        }

        private void OnDestroy()
        {
            if (!IsChoosing) return;
            IsChoosing = false;
            if (TimeController.Instance) TimeController.Instance.ResetTime();
        }
    }
}
