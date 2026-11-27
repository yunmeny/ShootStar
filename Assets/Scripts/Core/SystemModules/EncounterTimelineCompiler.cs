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
        public readonly float SpawnAt, Lifetime, HealthMultiplier, DamageMultiplier, FirstShotAge, FireInterval;
        public readonly float TravelDuration, MovementSpeed;
        public readonly int MovementSeed;
        public readonly Vector2 Offset;
        public readonly bool CanFire;
        readonly SampledEncounterSpeed speedCurve;
        // Authoring identity is only used by the timeline editor to select compiled paths.
        public readonly int FormationIndex;
        public readonly EncounterEnemyGroup AuthoringGroup;
        public readonly EncounterTimelineClip AuthoringClip;

        public AuthoredEncounterSpawn(EncounterEnemyGroup group, int index, float clipTime, string label, EncounterDifficulty difficulty, int movementSeed, EncounterTimelineClip sourceClip = null)
        {
            AuthoringGroup = group; AuthoringClip = sourceClip; FormationIndex = index;
            Prefab = group.enemy.prefab;
            Movement = group.movementOverride ? group.movementOverride : group.enemy.movement;
            Attack = group.attackOverride ? group.attackOverride : group.enemy.attack;
            SpawnAt = clipTime + group.startTime + index * group.spawnInterval;
            TravelDuration = group.lifetime;
            MovementSpeed = difficulty.Movement;
            MovementSeed = movementSeed;
            speedCurve = group.speedOverride ? group.speedOverride.Compile() : null;
            Lifetime = Movement.GetDuration(TravelDuration, MovementSpeed);
            Offset = group.offset + group.formationSpacing * index;
            HealthMultiplier = group.healthMultiplier * group.enemy.healthMultiplier * difficulty.Health;
            DamageMultiplier = group.damageMultiplier * group.enemy.damageMultiplier * difficulty.Damage;
            FirstShotAge = Movement.GetFirstShotAge(ContextAtAge(0f), group.firstShotDelay);
            FireInterval = group.fireInterval / difficulty.FireRate;
            CanFire = group.canFire;
            Label = label;
        }

        public EncounterMovementContext ContextAtAge(float age) => new EncounterMovementContext(age, TravelDuration, MovementSpeed, MovementSeed, Offset);
        public Vector2 PositionAtAge(float age)
        {
            var context = ContextAtAge(Mathf.Clamp(age, 0f, Lifetime));
            if (speedCurve != null) context = ContextAtAge(Movement.RemapAge(context, speedCurve));
            return Movement.Sample(context);
        }
        public EncounterMovementPhase PhaseAtAge(float age) => Movement.PhaseAtAge(ContextAtAge(age));
        public bool CanFireAtAge(float age)
        {
            if (!CanFire || age < 0f || age >= Lifetime) return false;
            var phase = PhaseAtAge(age);
            return phase == EncounterMovementPhase.Transit || phase == EncounterMovementPhase.Residence;
        }
    }

    public static class EncounterTimelineCompiler
    {
        public const int MaxSectionSpawns = 4096;
        public static AuthoredEncounterSpawn[] Compile(EncounterTimeline timeline, int sectionIndex, int cycle = 0)
        {
            if (cycle < 0) throw new ArgumentOutOfRangeException(nameof(cycle));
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
                            result.Add(new AuthoredEncounterSpawn(group, index, time, clip.label + " / " + wave.name, timeline.DifficultyForCycle(cycle), MovementSeed(timeline.seed, sectionIndex, cycle, result.Count), clip));
                }
            }
            // Stable ordering matters when simultaneous entries compete for the global budget.
            return StableSort(result);
        }

        static int MovementSeed(int seed, int section, int cycle, int ordinal)
        {
            uint value = unchecked((uint)seed ^ (uint)section * 0x9e3779b9u ^ (uint)cycle * 0x85ebca6bu ^ (uint)ordinal * 0xc2b2ae35u);
            value ^= value >> 16; value = unchecked(value * 0x7feb352du); value ^= value >> 15;
            return unchecked((int)value);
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
