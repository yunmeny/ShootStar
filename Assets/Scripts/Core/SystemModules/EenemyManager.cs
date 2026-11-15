using System.Collections;
using System.Collections.Generic;
using UnityEngine;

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
        public int EncounterSeed => UsesAuthoredTimeline ? encounterTimeline.seed : encounterSeed;
        public int EncounterEscaped { get; private set; }
        public bool UsesAuthoredTimeline => encounterTimeline && !GameManager.Instance.IsBuildTest;
        public int AuthoredSectionCount => encounterTimeline ? encounterTimeline.sections.Count : 0;

        [Header("可编辑遭遇编排（Build Test 继续使用原测试章节）")]
        [Tooltip("指定后用于 Story / Endless / Encounter；未指定的 Encounter 测试使用内置示例时间线。")]
        [SerializeField] EncounterTimeline encounterTimeline;

        [SerializeField] bool spawnEnemy = true;
        [SerializeField] GameObject waveUI;
        [SerializeField] GameObject[] enemies;
        [SerializeField] private GameObject boss;
        [SerializeField] float timeBetweenSpawn = 1f;
        [SerializeField] float timeBetweenWave = 3f;
        [SerializeField] int maxEnemyAmount = 10;
        [SerializeField] int minEnemyAmount = 3;
        [SerializeField] int bossWaveNumber = 3;
        [SerializeField] int encounterSeed = EncounterChapter.DefaultSeed;

        List<GameObject> _enemyList;
        int _waveNumber = 1;
        int _enemyAmount = 0;
        RunUpgradeController _upgrades;
        readonly List<GameObject> _encounterProjectiles = new List<GameObject>();
        bool _encounterRunning;
        float _nextEncounterVolley;

        void Update()
        {
            if (_encounterRunning && GameManager.GameState == GameState.Play)
                EncounterElapsed += Time.deltaTime;
        }

        public bool TryEncounterVolley(int projectileCount)
        {
            _encounterProjectiles.RemoveAll(item => !item || !item.activeInHierarchy);
            if (!_encounterRunning || GameManager.GameState != GameState.Play || projectileCount <= 0 ||
                projectileCount > (UsesAuthoredTimeline ? encounterTimeline.maxVolleyProjectiles : EncounterChapter.MaxVolleyProjectiles) || EncounterElapsed < _nextEncounterVolley ||
                _encounterProjectiles.Count + projectileCount > (UsesAuthoredTimeline ? encounterTimeline.maxActiveProjectiles : EncounterChapter.MaxActiveProjectiles)) return false;
            _nextEncounterVolley = EncounterElapsed + (UsesAuthoredTimeline ? encounterTimeline.minVolleyGap : EncounterChapter.MinVolleyGap);
            return true;
        }

        public void TrackEncounterProjectile(GameObject projectile)
        {
            _encounterProjectiles.Remove(projectile);
            _encounterProjectiles.Add(projectile);
        }

        void ClearEncounterProjectiles()
        {
            foreach (var projectile in _encounterProjectiles)
                if (projectile) projectile.SetActive(false);
            _encounterProjectiles.Clear();
        }

        WaitForSeconds _waitTimeBetweenSpawn;
        WaitForSeconds _waitTimeBetweenWave;
        WaitUntil _waitUntilAllEnemyDead;

        protected override void Awake()
        {
            base.Awake();
            _enemyList = new List<GameObject>();
            _upgrades = GetComponent<RunUpgradeController>();
            if (!_upgrades) _upgrades = gameObject.AddComponent<RunUpgradeController>();
            _waitTimeBetweenSpawn = new WaitForSeconds(timeBetweenSpawn);
            _waitTimeBetweenWave = new WaitForSeconds(timeBetweenWave);
            _waitUntilAllEnemyDead = new WaitUntil(() => _enemyList.Count == 0);
            if (!encounterTimeline && GameManager.Instance.IsEncounterTest)
                encounterTimeline = Resources.Load<EncounterTimeline>("Encounters/DefaultEncounterTimeline");
            if (encounterTimeline)
            {
                var issues = new List<string>(encounterTimeline.Validate());
                if (issues.Count > 0)
                {
                    Debug.LogError("遭遇时间线配置无效，回退到原章节：\n" + string.Join("\n", issues), encounterTimeline);
                    encounterTimeline = null;
                }
            }
            // WaitUntil 参数为一个bool类型的委托 当委托返回true时 WaitUntil才会结束
        }

        void OnEnable() => GameManager.onGameOver += StopSpawning;
        void OnDisable()
        {
            GameManager.onGameOver -= StopSpawning;
            StopSpawning();
        }

        void StopSpawning()
        {
            StopAllCoroutines();
            _encounterRunning = false;
            ClearEncounterProjectiles();
            if (waveUI) waveUI.SetActive(false);
        }

        IEnumerator Start()
        {
            while (spawnEnemy && GameManager.GameState != GameState.GameOver)
            {
                EncounterStatus = "准备入场";
                EncounterHint = null;
                waveUI.SetActive(true);
                yield return _waitTimeBetweenWave;
                waveUI.SetActive(false);
                if (GameManager.GameState == GameState.GameOver) yield break;
                yield return StartCoroutine(nameof(RandomlySpawnEnemyCoroutine));
                bool complete = UsesAuthoredTimeline
                    ? GameManager.Instance.Mode != GameMode.Endless && _waveNumber > encounterTimeline.sections.Count
                    : (GameManager.Instance.Mode == GameMode.Story && _waveNumber > Mathf.Max(1, bossWaveNumber)) ||
                        (GameManager.Instance.IsTestChapter && BuildTestChapter.IsComplete(_waveNumber));
                if (complete)
                {
                    GameManager.Instance.EndRun(true);
                    yield break;
                }
                bool offerUpgrade = !UsesAuthoredTimeline ||
                    encounterTimeline.sections[(_waveNumber - 2) % encounterTimeline.sections.Count].offerUpgrade;
                if (GameManager.GameState == GameState.Play && offerUpgrade)
                    yield return _upgrades.ChooseAfterWave(_waveNumber - 1);
            }
        }

        IEnumerator RandomlySpawnEnemyCoroutine()
        {
            bool buildTest = GameManager.Instance.IsBuildTest;
            bool encounterTest = GameManager.Instance.IsEncounterTest;
            if (UsesAuthoredTimeline)
            {
                yield return SpawnAuthoredSection();
            }
            else if (GameManager.Instance.IsTestChapter ? BuildTestChapter.IsBoss(_waveNumber) : _waveNumber % Mathf.Max(1, bossWaveNumber) == 0)
            {
                EncounterStatus = "最终 Boss";
                EncounterHint = "观察现有弹幕与蓄力激光预警";
                _enemyList.Add(PoolManger.Release(boss));
            }
            else if (encounterTest)
            {
                yield return SpawnEncounterWave();
            }
            else
            {
                _enemyAmount = buildTest ? BuildTestChapter.EnemyCount(_waveNumber) :
                    Mathf.Clamp(_enemyAmount, minEnemyAmount + _waveNumber / Mathf.Max(1, bossWaveNumber), maxEnemyAmount);
                for (var i = 0; i < _enemyAmount; i++)
                {
                    var prefab = enemies[buildTest ? (_waveNumber - 1 + i / 2) % enemies.Length : Random.Range(0, enemies.Length)];
                    var enemy = PoolManger.Release(prefab);
                    _enemyList.Add(enemy);
                    if (buildTest && enemy.TryGetComponent<EnemyController>(out var controller))
                    {
                        var view = Viewport.Instance;
                        int rows = _enemyAmount / 2;
                        float y = Mathf.Lerp(view.MinY, view.MaxY, 0.5f + ((i / 2) - (rows - 1) * 0.5f) * 0.2f);
                        var slot = new Vector3(Mathf.Lerp(view.MiddleX, view.MaxX, i % 2 == 0 ? 0.2f : 0.65f), y);
                        controller.SetBuildTestFormation(slot);
                    }
                    yield return _waitTimeBetweenSpawn;
                }
            }
            yield return _waitUntilAllEnemyDead;
        
            _waveNumber++;
        }

        IEnumerator SpawnAuthoredSection()
        {
            int index = (_waveNumber - 1) % encounterTimeline.sections.Count;
            int cycle = (_waveNumber - 1) / encounterTimeline.sections.Count;
            var section = encounterTimeline.sections[index];
            EncounterStatus = section.label;
            EncounterHint = section.hint;
            if (section.boss)
            {
                _enemyList.Add(PoolManger.Release(boss));
                yield break;
            }
            var spawns = EncounterTimelineCompiler.Compile(encounterTimeline, index, cycle);
            EncounterElapsed = 0f;
            _nextEncounterVolley = 0f;
            _encounterRunning = true;
            foreach (var spawn in spawns)
            {
                // Emit all due entries in this frame, preserving simultaneous formations.
                if (GameManager.GameState != GameState.Play || EncounterElapsed < spawn.SpawnAt || _enemyList.Count >= encounterTimeline.maxActiveEnemies)
                    yield return new WaitUntil(() => GameManager.GameState == GameState.Play && EncounterElapsed >= spawn.SpawnAt && _enemyList.Count < encounterTimeline.maxActiveEnemies);
                PoolManger.Release(spawn.Prefab, Vector3.zero, Quaternion.identity, instance =>
                {
                    _enemyList.Add(instance);
                    instance.GetComponent<EnemyController>().ConfigureAuthoredEncounter(spawn, this);
                });
            }
            yield return _waitUntilAllEnemyDead;
            _encounterRunning = false;
            ClearEncounterProjectiles();
        }

        IEnumerator SpawnEncounterWave()
        {
            var plans = EncounterChapter.CreateWave(_waveNumber, encounterSeed, enemies.Length);
            for (int phase = 0; phase < plans.Length; phase++)
            {
                var plan = plans[phase];
                EncounterStatus = EncounterChapter.Name(plan.Kind) + "  " + (phase + 1) + "/" + plans.Length;
                EncounterHint = EncounterChapter.Hint(plan.Kind);
                EncounterElapsed = 0f;
                _nextEncounterVolley = 0f;
                _encounterRunning = true;
                foreach (var spawn in plan.Spawns)
                {
                    yield return new WaitUntil(() => GameManager.GameState == GameState.Play && EncounterElapsed >= spawn.SpawnAt && _enemyList.Count < EncounterChapter.MaxActiveEnemies);
                    PoolManger.Release(enemies[spawn.EnemyIndex], Vector3.zero, Quaternion.identity, instance =>
                    {
                        instance.GetComponent<EnemyController>().ConfigureEncounter(spawn, this);
                        // Register before OnEnable: a late spawn can already be past its exit time.
                        _enemyList.Add(instance);
                    });
                }
                yield return _waitUntilAllEnemyDead;
                _encounterRunning = false;
                ClearEncounterProjectiles();
                if (phase + 1 < plans.Length) yield return new WaitForSeconds(1.2f);
            }
        }
    
        public void RemoveEnemyFromList(GameObject enemy) => _enemyList.Remove(enemy);

        public void RemoveEscapedEnemy(GameObject enemy)
        {
            if (_enemyList.Remove(enemy)) EncounterEscaped++;
        }
    }
}
