using System;
using System.Collections.Generic;
using UnityEngine;

namespace Core.SystemModules
{
    [Serializable]
    public sealed class EncounterEndlessSettings
    {
        public bool enabled;
        [Min(0), Tooltip("0 表示第 1 段。首次播放全部段落，后续从这里循环到最后一段。")]
        public int loopStartSection;
        [Range(0, 50)] public int difficultyCapCycle = 10;
        [Range(0f, 1f)] public float healthPerCycle = 0.2f;
        [Range(0f, 1f)] public float damagePerCycle = 0.1f;
        [Range(0f, 1f)] public float movementPerCycle = 0.05f;
        [Range(0f, 1f)] public float fireRatePerCycle = 0.05f;
    }

    public readonly struct EncounterDifficulty
    {
        public readonly float Health, Damage, Movement, FireRate;
        public EncounterDifficulty(float health, float damage, float movement, float fireRate)
        { Health = health; Damage = damage; Movement = movement; FireRate = fireRate; }
    }

    [Serializable]
    public sealed class EncounterWeightedWave
    {
        public EncounterDefinition wave;
        [Min(0.001f)] public float weight = 1f;
    }

    [Serializable]
    public sealed class EncounterTimelineClip
    {
        public string label = "遭遇片段";
        [Min(0f)] public float startTime;
        public bool randomize;
        [Tooltip("随机模式在 startTime 到 windowEnd 之间抽取出现时刻，允许片段重叠。")]
        [Min(0f)] public float windowEnd = 10f;
        [Range(1, 64)] public int occurrences = 1;
        public EncounterDefinition wave;
        public List<EncounterWeightedWave> candidates = new List<EncounterWeightedWave>();
    }

    [Serializable]
    public sealed class EncounterTimelineSection
    {
        public string label = "战斗段落";
        [TextArea] public string hint;
        [Tooltip("使用 Enemy Manager 现有 Boss 预制体；Boss 段不执行普通遭遇片段。")]
        public bool boss;
        [Min(0.01f)] public float bossHealthMultiplier = 1.7f;
        [HideInInspector] public bool offerUpgrade = true; // Legacy data; rewards now use parts XP.
        public List<EncounterTimelineClip> clips = new List<EncounterTimelineClip>();
    }

    [CreateAssetMenu(menuName = "ShootStar/Encounters/Level Timeline")]
    public sealed class EncounterTimeline : ScriptableObject
    {
        public const int DefaultSeed = 3103;
        public const string StoryResource = "Encounters/StoryEncounterTimeline";
        public const string EndlessResource = "Encounters/EndlessEncounterTimeline";
        public int seed = DefaultSeed;
        public EncounterEndlessSettings endless = new EncounterEndlessSettings();
        [Range(1, 64)] public int maxActiveEnemies = 6;
        [Range(1, 256)] public int maxActiveProjectiles = 18;
        [Range(1, 64)] public int maxVolleyProjectiles = 3;
        [Min(0.01f)] public float minVolleyGap = 0.8f;
        public List<EncounterTimelineSection> sections = new List<EncounterTimelineSection>();

        public bool TryResolveSection(int ordinal, bool loop, out int index, out int cycle)
        {
            index = cycle = 0;
            if (ordinal < 0 || sections.Count == 0) return false;
            if (ordinal < sections.Count) { index = ordinal; return true; }
            if (!loop || endless == null || !endless.enabled || endless.loopStartSection < 0 || endless.loopStartSection >= sections.Count) return false;
            int count = sections.Count - endless.loopStartSection;
            int remaining = ordinal - sections.Count;
            index = endless.loopStartSection + remaining % count;
            cycle = 1 + remaining / count;
            return true;
        }

        public EncounterDifficulty DifficultyForCycle(int cycle)
        {
            if (endless == null || !endless.enabled) return new EncounterDifficulty(1f, 1f, 1f, 1f);
            int level = Mathf.Clamp(cycle, 0, endless.difficultyCapCycle);
            return new EncounterDifficulty(1f + level * endless.healthPerCycle, 1f + level * endless.damagePerCycle,
                1f + level * endless.movementPerCycle, 1f + level * endless.fireRatePerCycle);
        }

        public float WaveDuration(EncounterDefinition wave, int cycle)
        {
            float duration = 0f;
            float movement = DifficultyForCycle(cycle).Movement;
            foreach (var group in wave.groups)
                if (group != null) duration = Mathf.Max(duration, group.startTime + (group.count - 1) * group.spawnInterval + group.Duration(movement));
            return duration;
        }

        public IEnumerable<string> Validate()
        {
            if (sections.Count == 0) yield return "时间线至少需要一个段落。";
            if (maxActiveEnemies < 1 || maxActiveProjectiles < 1 || maxVolleyProjectiles < 1 ||
                maxVolleyProjectiles > maxActiveProjectiles || !EncounterDefinition.Valid(minVolleyGap, 0.01f))
                yield return "敌人／弹丸预算必须大于零，单轮弹丸数不能超过全局预算。";
            if (endless == null) yield return "缺少无尽循环配置。";
            else if (endless.enabled && (endless.loopStartSection < 0 || endless.loopStartSection >= sections.Count ||
                endless.difficultyCapCycle < 0 || endless.difficultyCapCycle > 50 ||
                !ValidIncrement(endless.healthPerCycle) || !ValidIncrement(endless.damagePerCycle) ||
                !ValidIncrement(endless.movementPerCycle) || !ValidIncrement(endless.fireRatePerCycle)))
                yield return "无尽循环起始段、成长上限或增量无效（增量范围 0–1，上限 0–50 轮）。";
            var maximumDifficulty = DifficultyForCycle(endless == null ? 0 : endless.difficultyCapCycle);
            foreach (var section in sections)
            {
                if (section == null) { yield return "存在空段落。"; continue; }
                if (section.boss)
                {
                    if (!EncounterDefinition.Valid(section.bossHealthMultiplier * maximumDifficulty.Health, 0.01f)) yield return section.label + "：Boss 生命倍率无效。";
                    continue;
                }
                if (section.clips.Count == 0) yield return section.label + "：战斗段落不能为空。";
                long total = 0;
                foreach (var clip in section.clips)
                {
                    if (clip == null) { yield return section.label + "：存在空片段。"; continue; }
                    if (!EncounterDefinition.Valid(clip.startTime, 0f) ||
                        (clip.randomize && (!EncounterDefinition.Valid(clip.windowEnd, clip.startTime) || clip.occurrences < 1 || clip.occurrences > 64)))
                        yield return section.label + "：片段时刻、随机范围或次数无效。";
                    int largest = 0;
                    foreach (var wave in ClipWaves(clip))
                    {
                        if (!wave) { yield return section.label + "：片段缺少波次资产。"; continue; }
                        foreach (var issue in wave.Validate()) yield return issue;
                        foreach (var group in wave.groups)
                            if (group != null && group.enemy &&
                                (!EncounterDefinition.Valid(group.healthMultiplier * group.enemy.healthMultiplier * maximumDifficulty.Health, 0.01f) ||
                                 !EncounterDefinition.Valid(group.damageMultiplier * group.enemy.damageMultiplier * maximumDifficulty.Damage, 0.01f)))
                                yield return section.label + "：循环成长后的属性倍率超出有效范围。";
                        int count = 0;
                        foreach (var group in wave.groups) if (group != null) count += Mathf.Clamp(group.count, 0, 257);
                        largest = Math.Max(largest, count);
                    }
                    if (clip.randomize)
                    {
                        if (clip.candidates.Count == 0) yield return section.label + "：随机片段需要候选波次。";
                        foreach (var candidate in clip.candidates)
                            if (candidate == null || !EncounterDefinition.Valid(candidate.weight, 0.001f))
                                yield return section.label + "：候选权重必须为有效正数。";
                    }
                    total += (long)largest * (clip.randomize ? clip.occurrences : 1);
                }
                if (total > EncounterTimelineCompiler.MaxSectionSpawns) yield return section.label + "：每段最多生成 4096 架敌人。";
            }
        }

        static bool ValidIncrement(float value) => EncounterDefinition.Valid(value, 0f) && value <= 1f;

        static IEnumerable<EncounterDefinition> ClipWaves(EncounterTimelineClip clip)
        {
            if (!clip.randomize) { yield return clip.wave; yield break; }
            foreach (var candidate in clip.candidates) yield return candidate == null ? null : candidate.wave;
        }
    }
}
