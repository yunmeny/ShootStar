using System;
using System.Collections.Generic;
using UnityEngine;

namespace Core.SystemModules
{
    // Runtime snapshots never write to shared authoring assets. Preview uses the very same compiler.
    public sealed class AuthoredEncounterSpawn
    {
        public readonly GameObject Prefab;
        public readonly EncounterMovement Movement;
        public readonly EncounterAttackPattern Attack;
        public readonly string Label;
        public readonly float SpawnAt, Lifetime, HealthMultiplier, DamageMultiplier, FirstShotDelay, FireInterval;
        public readonly Vector2 Offset;
        public readonly bool CanFire;

        public AuthoredEncounterSpawn(EncounterEnemyGroup group, int index, float clipTime, string label)
        {
            Prefab = group.enemy.prefab;
            Movement = group.movementOverride ? group.movementOverride : group.enemy.movement;
            Attack = group.attackOverride ? group.attackOverride : group.enemy.attack;
            SpawnAt = clipTime + group.startTime + index * group.spawnInterval;
            Lifetime = group.lifetime;
            Offset = group.offset + group.formationSpacing * index;
            HealthMultiplier = group.healthMultiplier * group.enemy.healthMultiplier;
            DamageMultiplier = group.damageMultiplier * group.enemy.damageMultiplier;
            FirstShotDelay = group.firstShotDelay;
            FireInterval = group.fireInterval;
            CanFire = group.canFire;
            Label = label;
        }

        public Vector2 PositionAtAge(float age) => Movement.Sample(Mathf.Clamp01(age / Lifetime)) + Offset;
    }

    public static class EncounterTimelineCompiler
    {
        public const int MaxSectionSpawns = 4096;
        public static AuthoredEncounterSpawn[] Compile(EncounterTimeline timeline, int sectionIndex, int cycle = 0)
        {
            foreach (var issue in timeline.Validate()) throw new InvalidOperationException(issue);
            if (sectionIndex < 0 || sectionIndex >= timeline.sections.Count) throw new ArgumentOutOfRangeException(nameof(sectionIndex));
            var section = timeline.sections[sectionIndex];
            var result = new List<AuthoredEncounterSpawn>();
            var random = new System.Random(unchecked(timeline.seed * 397 ^ sectionIndex * 7919 ^ cycle * 104729));
            if (section.boss) return result.ToArray();
            foreach (var clip in section.clips)
            {
                int count = clip.randomize ? clip.occurrences : 1;
                for (int i = 0; i < count; i++)
                {
                    float time = clip.startTime;
                    var wave = clip.wave;
                    if (clip.randomize)
                    {
                        time += (float)random.NextDouble() * (clip.windowEnd - clip.startTime);
                        double total = 0;
                        foreach (var candidate in clip.candidates) total += candidate.weight;
                        double ticket = random.NextDouble() * total;
                        wave = clip.candidates[clip.candidates.Count - 1].wave;
                        foreach (var candidate in clip.candidates)
                        {
                            ticket -= candidate.weight;
                            if (ticket < 0) { wave = candidate.wave; break; }
                        }
                    }
                    foreach (var group in wave.groups)
                        for (int index = 0; index < group.count; index++)
                            result.Add(new AuthoredEncounterSpawn(group, index, time, clip.label + " / " + wave.name));
                }
            }
            // Stable ordering matters when simultaneous entries compete for the global budget.
            return StableSort(result);
        }

        static AuthoredEncounterSpawn[] StableSort(List<AuthoredEncounterSpawn> spawns)
        {
            var indices = new List<int>();
            for (int i = 0; i < spawns.Count; i++) indices.Add(i);
            indices.Sort((a, b) => { int order = spawns[a].SpawnAt.CompareTo(spawns[b].SpawnAt); return order == 0 ? a.CompareTo(b) : order; });
            var result = new AuthoredEncounterSpawn[indices.Count];
            for (int i = 0; i < result.Length; i++) result[i] = spawns[indices[i]];
            return result;
        }
    }
}
