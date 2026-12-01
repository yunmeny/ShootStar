using System;
using System.Collections.Generic;
using UnityEngine;

namespace Core.SystemModules
{
    [Serializable]
    public sealed class EncounterEnemyGroup
    {
        public EncounterEnemyArchetype enemy;
        [Min(1)] public int count = 4;
        [Min(0f)] public float startTime;
        [Min(0f)] public float spawnInterval = 0.8f;
        [Min(0.1f), Tooltip("基础移动用时。驻留策略在此基础上额外增加驻留时长；无尽移速只缩短移动用时。") ] public float lifetime = 8.5f;
        public Vector2 offset;
        public Vector2 formationSpacing;
        [Tooltip("留空则继承敌人原型。")]
        public EncounterMovement movementOverride;
        public EncounterAttackPattern attackOverride;
        [Tooltip("可选速度曲线，与移动策略独立组合；不改变总用时及驻留阶段时长。")]
        public EncounterSpeedProfile speedOverride;
        [Min(0.01f)] public float healthMultiplier = 1f;
        [Min(0.01f)] public float damageMultiplier = 1f;
        public EncounterMovement Movement => movementOverride ? movementOverride : enemy ? enemy.movement : null;
        public float Duration(float speed) => Movement ? Movement.GetDuration(lifetime, speed) : lifetime / speed;
        public bool canFire = true;
        [Min(0f), Tooltip("首射延迟；驻留策略从驻留开始计时，其它策略从入场开始计时。") ] public float firstShotDelay = 1.8f;
        [Min(0.05f)] public float fireInterval = 4.5f;
    }

    [CreateAssetMenu(menuName = "ShootStar/Encounters/Encounter Wave")]
    public sealed class EncounterDefinition : ScriptableObject
    {
        [TextArea] public string description;
        public List<EncounterEnemyGroup> groups = new List<EncounterEnemyGroup>();
        public float Duration
        {
            get
            {
                float duration = 0f;
                foreach (var group in groups)
                    if (group != null) duration = Mathf.Max(duration, group.startTime + (group.count - 1) * group.spawnInterval + group.Duration(1f));
                return duration;
            }
        }

        public IEnumerable<string> Validate()
        {
            if (groups.Count == 0) yield return name + "：至少需要一个敌人组。";
            foreach (var group in groups)
            {
                if (group == null || !group.enemy) { yield return name + "：敌人组缺少原型。"; continue; }
                var enemy = group.enemy;
                if (!enemy.prefab || !enemy.prefab.GetComponent<EnemyController>() || !enemy.prefab.GetComponent<Enemy>() ||
                    enemy.prefab.GetComponent<BossController>())
                    yield return name + "：原型需使用含 Enemy 和 EnemyController 的普通敌人预制体。Boss 使用独立段落。";
                if (!group.Movement)
                    yield return name + "：缺少移动策略。";
                if (group.count < 1 || group.count > 256 || !Valid(group.startTime, 0f) || !Valid(group.spawnInterval, 0f) ||
                    !Valid(group.lifetime, 0.1f) || !Valid(group.fireInterval, 0.05f) || !Valid(group.firstShotDelay, 0f) ||
                    !Valid(group.healthMultiplier, 0.01f) || !Valid(group.damageMultiplier, 0.01f) ||
                    !Valid(enemy.healthMultiplier, 0.01f) || !Valid(enemy.damageMultiplier, 0.01f) ||
                    !Valid(group.healthMultiplier * enemy.healthMultiplier, 0.01f) ||
                    !Valid(group.damageMultiplier * enemy.damageMultiplier, 0.01f) ||
                    !Valid(group.startTime + (group.count - 1) * group.spawnInterval + group.lifetime, 0f) ||
                    !ValidVector(group.offset) || !ValidVector(group.formationSpacing) ||
                    !ValidVector(group.offset + group.formationSpacing * Mathf.Max(0, group.count - 1)))
                    yield return name + "：数量需为 1–256，时间和属性倍率需为有效正数（开始时间、间隔和首射延迟可为零）。";
                if (group.Movement)
                {
                    foreach (var issue in group.Movement.Validate()) yield return name + "：" + issue;
                    if (!Valid(group.Duration(1f), 0.1f) || !Valid(group.startTime + (group.count - 1) * group.spawnInterval + group.Duration(1f), 0f))
                        yield return name + "：完整移动与驻留时长无效。";
                    if (group.Movement is ResidentEncounterMovement resident)
                    {
                        var first = resident.PatrolBounds(group.offset);
                        var last = resident.PatrolBounds(group.offset + group.formationSpacing * Mathf.Max(0, group.count - 1));
                        if (first.xMin < 0f || first.yMin < 0f || first.xMax > 1f || first.yMax > 1f || last.xMin < 0f || last.yMin < 0f || last.xMax > 1f || last.yMax > 1f)
                            yield return name + "：驻留范围叠加编队偏移后需保持在视口内。";
                        if (group.canFire && group.firstShotDelay >= resident.residenceDuration)
                            yield return name + "：驻留首射延迟需小于驻留时长，或关闭该组射击。";
                    }
                }
                if (group.speedOverride)
                    foreach (var issue in group.speedOverride.Validate()) yield return name + "：" + issue;
                var attack = group.attackOverride ? group.attackOverride : enemy.attack;
                if (group.canFire && attack)
                    foreach (var issue in attack.Validate()) yield return issue;
            }
        }

        internal static bool Valid(float value, float min) => !float.IsNaN(value) && !float.IsInfinity(value) && value >= min;
        static bool ValidVector(Vector2 value) => Valid(value.x, float.MinValue) && Valid(value.y, float.MinValue);
    }
}
