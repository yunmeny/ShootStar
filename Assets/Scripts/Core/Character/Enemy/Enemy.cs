using Core.SystemModules;
using UnityEngine;

public class Enemy : Character
{
    [SerializeField] int deathEnergyBonus = 3;
    [SerializeField] int deathScore = 500;
    
    [SerializeField, Min(0), Tooltip("击败后自动回收的零件经验；撤离不奖励。")]
    int deathParts = 5;
    bool deathRewarded;
    LootSpawner _lootSpawner;
    private float baseMaxHp;
    private float nextEncounterHealthMultiplier = 1f;

    // Consumed once on activation; a later ordinary pooled spawn gets its normal health.
    public void ConfigureEncounterHealth(float multiplier) => nextEncounterHealthMultiplier = multiplier;

    protected virtual void Awake()
    {
        _lootSpawner = GetComponent<LootSpawner>();
        baseMaxHp = maxHp;
    }
    
    protected override void OnEnable()
    {
        deathRewarded = false;
        maxHp = baseMaxHp * nextEncounterHealthMultiplier;
        nextEncounterHealthMultiplier = 1f;

        base.OnEnable();
    }


    public override void Die()
    {
        if (deathRewarded || !gameObject.activeInHierarchy) return;
        deathRewarded = true;
        if (RunUpgradeController.Instance) RunUpgradeController.Instance.AwardParts(deathParts);
        PlayerEnergy.Instance.AccumulateEnergy(deathEnergyBonus);   // 死亡时增加玩家能量
        EenemyManager.Instance.RemoveEnemyFromList(gameObject);     // 从敌人列表中移除该敌人，以达到监控敌人数量的目的
        ScoreManager.Instance.AddScore(deathScore);
        _lootSpawner.Spawn(transform.position);
        base.Die();
    }

    protected virtual void OnCollisionEnter2D(Collision2D other)
    {
        if (!other.gameObject.TryGetComponent(out Player player)) return;
        Die();
        player.Die();
    }

    
}
