using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace Core.SystemModules
{
    public class EenemyManager : Singleton<EenemyManager>, IEncounterRuntime
    {
        public GameObject GetRandomEnemy => _enemyList.Count == 0 ? null : _enemyList[Random.Range(0, _enemyList.Count)];
        public int WaveNumber => _waveNumber;
        public float TimeBetweenWave => timeBetweenWave;
        public float EncounterElapsed { get; private set; }
        public string EncounterStatus { get; private set; }
        public string EncounterHint { get; private set; }
        public int EncounterSeed => activeTimeline ? activeTimeline.seed : 0;
        public int EncounterEscaped { get; private set; }
        public EncounterTimeline ActiveTimeline => activeTimeline;
        public bool IsEndless => GameManager.Instance.Mode == GameMode.Endless;
        public int SectionIndex => Resolve(_waveNumber, out int index, out _) ? index : -1;
        public int CycleNumber => Resolve(_waveNumber, out _, out int cycle) ? cycle + 1 : 1;
        public bool IsBossSection => SectionIndex >= 0 && activeTimeline.sections[SectionIndex].boss;
        public string ProgressLabel => DescribeProgress(_waveNumber);

        [Header("模式时间线（留空使用 Resources/Encounters 下的默认资产）")]
        [FormerlySerializedAs("encounterTimeline")]
        [SerializeField] EncounterTimeline storyTimeline;
        [SerializeField] EncounterTimeline endlessTimeline;
        [SerializeField] bool spawnEnemy = true;
        [SerializeField] GameObject waveUI;
        [SerializeField] GameObject boss;
        [SerializeField] float timeBetweenWave = 3f;

        readonly List<GameObject> _enemyList = new List<GameObject>();
        readonly List<GameObject> _encounterProjectiles = new List<GameObject>();
        int _waveNumber = 1;
        RunUpgradeController _upgrades;
        EncounterTimeline activeTimeline;
        bool _encounterRunning;
        float _nextEncounterVolley;
        string configurationError;

        public bool Resolve(int wave, out int index, out int cycle)
        {
            index = cycle = 0;
            return activeTimeline && activeTimeline.TryResolveSection(wave - 1, IsEndless, out index, out cycle);
        }

        public string DescribeProgress(int wave)
        {
            if (!Resolve(wave, out int index, out int cycle)) return "COMPLETE";
            if (!IsEndless) return (index + 1) + " / " + activeTimeline.sections.Count;
            int start = cycle == 0 ? 0 : activeTimeline.endless.loopStartSection;
            return "LOOP " + (cycle + 1) + " / SECTION " + (index - start + 1) + " / " + (activeTimeline.sections.Count - start);
        }

        void Update()
        {
            if (_encounterRunning && GameManager.GameState == GameState.Play) EncounterElapsed += Time.deltaTime;
        }

        public bool TryEncounterVolley(int projectileCount)
        {
            _encounterProjectiles.RemoveAll(item => !item || !item.activeInHierarchy);
            if (!activeTimeline || !_encounterRunning || GameManager.GameState != GameState.Play || projectileCount <= 0 ||
                projectileCount > activeTimeline.maxVolleyProjectiles || EncounterElapsed < _nextEncounterVolley ||
                _encounterProjectiles.Count + projectileCount > activeTimeline.maxActiveProjectiles) return false;
            _nextEncounterVolley = EncounterElapsed + activeTimeline.minVolleyGap;
            return true;
        }

        public void TrackEncounterProjectile(GameObject projectile)
        {
            _encounterProjectiles.Remove(projectile);
            _encounterProjectiles.Add(projectile);
        }

        void ClearEncounterProjectiles()
        {
            foreach (var projectile in _encounterProjectiles) if (projectile) projectile.SetActive(false);
            _encounterProjectiles.Clear();
        }

        protected override void Awake()
        {
            base.Awake();
            _upgrades = GetComponent<RunUpgradeController>();
            if (!_upgrades) _upgrades = gameObject.AddComponent<RunUpgradeController>();
            activeTimeline = IsEndless
                    ? (endlessTimeline ? endlessTimeline : Resources.Load<EncounterTimeline>(EncounterTimeline.EndlessResource))
                    : (storyTimeline ? storyTimeline : Resources.Load<EncounterTimeline>(EncounterTimeline.StoryResource));
            if (!activeTimeline) configurationError = "未找到当前模式的遭遇时间线。";
            else
            {
                var issues = new List<string>(activeTimeline.Validate());
                if (IsEndless && (activeTimeline.endless == null || !activeTimeline.endless.enabled)) issues.Add("无尽模式时间线必须启用无尽循环。");
                if (activeTimeline.sections.Exists(section => section != null && section.boss) && !boss)
                    issues.Add("包含 Boss 段落但未配置 Boss 预制体。");
                if (issues.Count > 0) configurationError = string.Join("\n", issues);
            }
        }

        void OnEnable() => GameManager.onGameOver += StopSpawning;
        void OnDisable() { GameManager.onGameOver -= StopSpawning; StopSpawning(); }
        void StopSpawning()
        {
            StopAllCoroutines(); _encounterRunning = false; ClearEncounterProjectiles();
            if (waveUI) waveUI.SetActive(false);
        }

        IEnumerator Start()
        {
            // Let Player.Start initialize the run before reporting a configuration failure.
            yield return null;
            if (!string.IsNullOrEmpty(configurationError))
            {
                EncounterStatus = "时间线配置错误";
                Debug.LogError(configurationError, this);
                GameManager.Instance.EndRun(false);
                yield break;
            }
            while (spawnEnemy && GameManager.GameState != GameState.GameOver)
            {
                if (!Resolve(_waveNumber, out int index, out int cycle))
                {
                    GameManager.Instance.EndRun(true);
                    yield break;
                }
                var section = activeTimeline.sections[index];
                EncounterStatus = section.label;
                EncounterHint = section.hint;
                EncounterElapsed = 0f;
                _nextEncounterVolley = 0f;
                if (waveUI) waveUI.SetActive(true);
                yield return new WaitForSeconds(timeBetweenWave);
                if (waveUI) waveUI.SetActive(false);
                if (GameManager.GameState == GameState.GameOver) yield break;
                yield return SpawnSection(index, cycle);
                // Finish earned refits before advancing or ending the run.
                yield return new WaitUntil(() => GameManager.GameState == GameState.Play && !_upgrades.HasPendingUpgrades);
                _waveNumber++;
                if (!Resolve(_waveNumber, out _, out _))
                {
                    GameManager.Instance.EndRun(true);
                    yield break;
                }

            }
        }

        IEnumerator SpawnSection(int index, int cycle)
        {
            var section = activeTimeline.sections[index];
            if (section.boss)
            {
                PoolManger.Release(boss, Vector3.zero, Quaternion.identity, instance =>
                {
                    _enemyList.Add(instance);
                    instance.GetComponent<Enemy>().ConfigureEncounterHealth(section.bossHealthMultiplier * activeTimeline.DifficultyForCycle(cycle).Health);
                });
                yield return new WaitUntil(() => _enemyList.Count == 0);
                yield break;
            }
            var spawns = EncounterTimelineCompiler.Compile(activeTimeline, index, cycle);
            _encounterRunning = true;
            foreach (var spawn in spawns)
            {
                if (GameManager.GameState != GameState.Play || EncounterElapsed < spawn.SpawnAt || _enemyList.Count >= activeTimeline.maxActiveEnemies)
                    yield return new WaitUntil(() => GameManager.GameState == GameState.Play && EncounterElapsed >= spawn.SpawnAt && _enemyList.Count < activeTimeline.maxActiveEnemies);
                PoolManger.Release(spawn.Prefab, Vector3.zero, Quaternion.identity, instance =>
                {
                    _enemyList.Add(instance);
                    instance.GetComponent<EnemyController>().ConfigureAuthoredEncounter(spawn, this);
                });
            }
            yield return new WaitUntil(() => _enemyList.Count == 0);
            _encounterRunning = false;
            ClearEncounterProjectiles();
        }

        public void RemoveEnemyFromList(GameObject enemy) => _enemyList.Remove(enemy);
        public void RemoveEscapedEnemy(GameObject enemy) { if (_enemyList.Remove(enemy)) EncounterEscaped++; }
    }
}
