using System;
using System.Collections.Generic;
using UnityEngine;

namespace Core.SystemModules
{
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
        public bool offerUpgrade = true;
        public List<EncounterTimelineClip> clips = new List<EncounterTimelineClip>();
    }

    [CreateAssetMenu(menuName = "ShootStar/Encounters/Level Timeline")]
    public sealed class EncounterTimeline : ScriptableObject
    {
        public int seed = EncounterChapter.DefaultSeed;
        [Range(1, 64)] public int maxActiveEnemies = 6;
        [Range(1, 256)] public int maxActiveProjectiles = 18;
        [Range(1, 64)] public int maxVolleyProjectiles = 3;
        [Min(0.01f)] public float minVolleyGap = 0.8f;
        public List<EncounterTimelineSection> sections = new List<EncounterTimelineSection>();

        public IEnumerable<string> Validate()
        {
            if (sections.Count == 0) yield return "时间线至少需要一个段落。";
            if (maxActiveEnemies < 1 || maxActiveProjectiles < 1 || maxVolleyProjectiles < 1 ||
                maxVolleyProjectiles > maxActiveProjectiles || !EncounterDefinition.Valid(minVolleyGap, 0.01f))
                yield return "敌人／弹丸预算必须大于零，单轮弹丸数不能超过全局预算。";
            foreach (var section in sections)
            {
                if (section == null) { yield return "存在空段落。"; continue; }
                if (section.boss) continue;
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

        static IEnumerable<EncounterDefinition> ClipWaves(EncounterTimelineClip clip)
        {
            if (!clip.randomize) { yield return clip.wave; yield break; }
            foreach (var candidate in clip.candidates) yield return candidate == null ? null : candidate.wave;
        }
    }
}
