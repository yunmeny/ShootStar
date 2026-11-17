using System;
using System.Collections.Generic;
using System.IO;
using Core.SystemModules;
using UnityEditor;
using UnityEngine;

// Run inside Unity so validation uses real prefab components and ScriptableObject serialization.
public static class EncounterTimelineChecks
{
    [MenuItem("Tools/ShootStar/Validate Encounter System")]
    public static void Run()
    {
        var temporary = new List<UnityEngine.Object>();
        int assertions = 0;
        Action<bool, string> check = (condition, message) => { assertions++; if (!condition) throw new Exception(message); };
        try
        {
            var sample = EncounterTimelineSamples.EnsureSamples();
            check(new List<string>(sample.Validate()).Count == 0, "Sample assets must validate");
            check(sample.sections.Count == 7 && sample.sections[6].boss, "Six combat sections and final Boss");
            for (int section = 0; section < sample.sections.Count; section++)
            {
                var a = EncounterTimelineCompiler.Compile(sample, section);
                EncounterTimelineCompiler.Compile(sample, 4, 10);
                var b = EncounterTimelineCompiler.Compile(sample, section);
                check(a.Length == b.Length, "Reproducible count");
                for (int i = 0; i < a.Length; i++)
                {
                    check(a[i].Prefab == b[i].Prefab && a[i].SpawnAt == b[i].SpawnAt && a[i].Offset == b[i].Offset, "Seed isolation");
                    check(i == 0 || a[i - 1].SpawnAt <= a[i].SpawnAt, "Chronological scheduling");
                    check(a[i].PositionAtAge(0f) == a[i].PositionAtAge(-10f), "Clamped start sample");
                    check(a[i].PositionAtAge(a[i].Lifetime) == a[i].PositionAtAge(10000f), "Clamped end sample");
                }
            }
            var route = ScriptableObject.CreateInstance<EncounterTimeline>(); temporary.Add(route);
            var wave = ScriptableObject.CreateInstance<EncounterDefinition>(); temporary.Add(wave);
            var archetype = ScriptableObject.CreateInstance<EncounterEnemyArchetype>(); temporary.Add(archetype);
            var source = sample.sections[0].clips[0].wave.groups[0].enemy;
            archetype.prefab = source.prefab; archetype.movement = source.movement;
            archetype.healthMultiplier = 2f; archetype.damageMultiplier = 3f;
            var group = new EncounterEnemyGroup { enemy = archetype, count = 3, startTime = 2f, spawnInterval = 0.5f,
                healthMultiplier = 4f, damageMultiplier = 5f, formationSpacing = new Vector2(0f, -0.1f) };
            wave.groups.Add(group);
            var randomClip = new EncounterTimelineClip { randomize = true, startTime = 10f, windowEnd = 12f, occurrences = 4,
                candidates = new List<EncounterWeightedWave> { new EncounterWeightedWave { wave = wave, weight = 1f } } };
            route.sections.Add(new EncounterTimelineSection { clips = new List<EncounterTimelineClip>
                { randomClip, new EncounterTimelineClip { wave = wave, startTime = 0f } } });
            var plan = EncounterTimelineCompiler.Compile(route, 0);
            check(plan.Length == 15 && plan[0].SpawnAt == 2f, "Random occurrences and out-of-order fixed clip");
            check(plan[0].HealthMultiplier == 8f && plan[0].DamageMultiplier == 15f, "Multiplicative overrides");
            check(plan[2].Offset.y == -0.2f, "Formation spacing");
            for (int i = 3; i < plan.Length; i++) check(plan[i].SpawnAt >= 12f && plan[i].SpawnAt <= 15f, "Window applies to wave start; group delays follow");
            group.healthMultiplier = 1f;
            check(plan[0].HealthMultiplier == 8f && EncounterTimelineCompiler.Compile(route, 0)[0].HealthMultiplier == 2f, "Snapshot isolation");
            var differentCycle = EncounterTimelineCompiler.Compile(route, 0, 1);
            bool differs = false;
            for (int i = 3; i < plan.Length; i++) differs |= plan[i].SpawnAt != differentCycle[i].SpawnAt;
            check(differs, "Endless cycles use independent deterministic random plans");
            randomClip.windowEnd = 9f; check(Rejects(route), "Reversed random window rejected"); randomClip.windowEnd = 12f;
            randomClip.candidates[0].weight = 0f; check(Rejects(route), "Zero weights rejected"); randomClip.candidates[0].weight = 1f;
            group.fireInterval = float.NaN; check(Rejects(route), "NaN fire interval rejected"); group.fireInterval = 1f;
            group.count = 256; randomClip.occurrences = 64; check(Rejects(route), "Oversized plans rejected before allocation");
            group.count = 3; randomClip.occurrences = 4;
            archetype.movement = null; check(Rejects(route), "Missing movement rejected"); archetype.movement = source.movement;
            randomClip.candidates.Clear(); check(Rejects(route), "Empty candidate pool rejected");
            string result = "PASS: " + assertions + " assertions; real sample prefabs, sorting, deterministic randomness, cycles, windows, formation, snapshots, multipliers and invalid-data rejection.";
            Directory.CreateDirectory("Temp"); File.WriteAllText("Temp/EncounterTimelineChecks.txt", result); Debug.Log(result);
        }
        catch (Exception exception)
        {
            File.WriteAllText("Temp/EncounterTimelineChecks.txt", "FAIL: " + exception); Debug.LogException(exception); throw;
        }
        finally { foreach (var asset in temporary) UnityEngine.Object.DestroyImmediate(asset); }
    }

    static bool Rejects(EncounterTimeline timeline)
    {
        try { EncounterTimelineCompiler.Compile(timeline, 0); return false; }
        catch (InvalidOperationException) { return true; }
    }
}
