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
            var sample = EncounterTimelineSamples.EnsureStoryTimeline();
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
            EncounterTimelineSamples.EnsureModeTimelines();
            var story = AssetDatabase.LoadAssetAtPath<EncounterTimeline>(EncounterTimelineSamples.StoryPath);
            var endless = AssetDatabase.LoadAssetAtPath<EncounterTimeline>(EncounterTimelineSamples.EndlessPath);
            check(story && endless && story != endless, "Story and endless have distinct assets");
            check(!story.endless.enabled && endless.endless.enabled, "Each mode has its own loop configuration");
            check(new List<string>(story.Validate()).Count == 0 && new List<string>(endless.Validate()).Count == 0, "Both mode assets validate");
            check(!story.TryResolveSection(story.sections.Count, false, out _, out _), "Story ends at the asset boundary");
            check(endless.TryResolveSection(endless.sections.Count, true, out int loopIndex, out int loopCycle) &&
                loopIndex == endless.endless.loopStartSection && loopCycle == 1, "Loop starts after the one-time opening");
            int loopLength = endless.sections.Count - endless.endless.loopStartSection;
            for (int ordinal = endless.sections.Count; ordinal < endless.sections.Count + loopLength * 3; ordinal++)
            {
                check(endless.TryResolveSection(ordinal, true, out int index, out int cycle) &&
                    index >= endless.endless.loopStartSection && index < endless.sections.Count && cycle >= 1, "Repeated loops never replay intro or leave bounds");
                check(endless.sections[index].boss == (index == endless.sections.Count - 1), "Boss remains at the end of each loop");
            }
            check(endless.TryResolveSection(int.MaxValue, true, out _, out _), "Long-running loop mapping remains valid");
            int randomSection = endless.endless.loopStartSection;
            var first = EncounterTimelineCompiler.Compile(endless, randomSection, 0);
            var second = EncounterTimelineCompiler.Compile(endless, randomSection, 1);
            var secondAgain = EncounterTimelineCompiler.Compile(endless, randomSection, 1);
            check(second.Length == secondAgain.Length && second.Length <= EncounterTimelineCompiler.MaxSectionSpawns, "Same-cycle random plan has stable counts within the spawn budget");
            var difficulty = endless.DifficultyForCycle(1);
            bool reseeded = first.Length != second.Length;
            for (int i = 0; i < second.Length; i++)
            {
                check(second[i].Prefab == secondAgain[i].Prefab && second[i].SpawnAt == secondAgain[i].SpawnAt, "Same loop is deterministic");
                reseeded |= i < first.Length && (first[i].SpawnAt != second[i].SpawnAt || first[i].Prefab != second[i].Prefab);
            }
            check(reseeded, "Later loops use a new random plan");
            var scaling = UnityEngine.Object.Instantiate(story); temporary.Add(scaling);
            scaling.endless.enabled = true; scaling.endless.loopStartSection = 0;
            var basePlan = EncounterTimelineCompiler.Compile(scaling, 0, 0)[0];
            var grownPlan = EncounterTimelineCompiler.Compile(scaling, 0, 1)[0];
            var growth = scaling.DifficultyForCycle(1);
            check(Mathf.Approximately(grownPlan.HealthMultiplier, basePlan.HealthMultiplier * growth.Health), "Loop health scaling composes with archetype/group");
            check(Mathf.Approximately(grownPlan.DamageMultiplier, basePlan.DamageMultiplier * growth.Damage), "Loop damage scaling composes with archetype/group");
            check(Mathf.Approximately(grownPlan.Lifetime, basePlan.Movement.GetDuration(basePlan.TravelDuration, growth.Movement)), "Loop duration follows the strategy, preserving fixed residence time");
            check(Mathf.Approximately(grownPlan.FireInterval, basePlan.FireInterval / growth.FireRate), "Loop firing rate adapts");
            check(grownPlan.Offset == basePlan.Offset && grownPlan.SpawnAt == basePlan.SpawnAt, "Difficulty preserves authored positions and fixed entry schedule");
            var maximum = scaling.DifficultyForCycle(scaling.endless.difficultyCapCycle);
            var veryLate = scaling.DifficultyForCycle(int.MaxValue);
            check(maximum.Health == veryLate.Health && maximum.Damage == veryLate.Damage && maximum.Movement == veryLate.Movement && maximum.FireRate == veryLate.FireRate, "Difficulty cap prevents unlimited attribute growth");
            scaling.endless.loopStartSection = scaling.sections.Count;
            check(Rejects(scaling), "Invalid loop start rejected"); scaling.endless.loopStartSection = 0;
            scaling.endless.movementPerCycle = float.NaN; check(Rejects(scaling), "NaN loop growth rejected");
            var bossPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemies/Boss The S.H.A.R.K.prefab");
            using (var bossProperties = new SerializedObject(bossPrefab.GetComponent<BossController>()))
                check(bossProperties.FindProperty("moveSpeed") != null && bossProperties.FindProperty("moveSpeed").floatValue > 0f, "Boss retains a serialized movement speed after controller cleanup");
            CheckResidentMovement(check, temporary, source);
            CheckCurveMovement(check, temporary, source);
            string result = "PASS: " + assertions + " assertions; real sample prefabs, sorting, deterministic randomness, cycles, windows, formation, snapshots, multipliers, mode assets, finite completion, endless loops, capped difficulty and invalid-data rejection.";
            Directory.CreateDirectory("Temp"); File.WriteAllText("Temp/EncounterTimelineChecks.txt", result); Debug.Log(result);
        }
        catch (Exception exception)
        {
            File.WriteAllText("Temp/EncounterTimelineChecks.txt", "FAIL: " + exception); Debug.LogException(exception); throw;
        }
        finally { foreach (var asset in temporary) UnityEngine.Object.DestroyImmediate(asset); }
    }

    static void CheckResidentMovement(Action<bool, string> check, List<UnityEngine.Object> temporary, EncounterEnemyArchetype enemy)
    {
        var movement = ScriptableObject.CreateInstance<ResidentEncounterMovement>(); temporary.Add(movement);
        var wave = ScriptableObject.CreateInstance<EncounterDefinition>(); temporary.Add(wave);
        var route = ScriptableObject.CreateInstance<EncounterTimeline>(); temporary.Add(route);
        var group = new EncounterEnemyGroup { enemy = enemy, count = 3, lifetime = 5f,
            movementOverride = movement, firstShotDelay = 0.5f, offset = new Vector2(-0.1f, 0f), formationSpacing = new Vector2(0f, 0.05f) };
        wave.groups.Add(group);
        route.sections.Add(new EncounterTimelineSection { clips = new List<EncounterTimelineClip> { new EncounterTimelineClip { wave = wave, startTime = 2f } } });
        route.endless.enabled = true; route.endless.loopStartSection = 0;
        check(new List<string>(route.Validate()).Count == 0, "Resident route validates");
        var plan = EncounterTimelineCompiler.Compile(route, 0);
        var again = EncounterTimelineCompiler.Compile(route, 0);
        var grown = EncounterTimelineCompiler.Compile(route, 0, 3);
        var spawn = plan[0];
        float entry = movement.EntryDuration(spawn.ContextAtAge(0f));
        float departure = movement.DepartureAge(spawn.ContextAtAge(0f));
        check(Mathf.Approximately(spawn.Lifetime, 13f), "Residence adds fixed seconds to travel time");
        check(Mathf.Approximately(wave.Duration, 14.6f) && Mathf.Approximately(route.WaveDuration(wave, 0), wave.Duration), "Wave and timeline lengths include last resident departure");
        check(Mathf.Approximately(spawn.FirstShotAge, entry + group.firstShotDelay), "Resident first shot is delayed from residence start");
        check(!spawn.CanFireAtAge(entry - 0.01f) && spawn.CanFireAtAge(entry) && !spawn.CanFireAtAge(departure) && !spawn.CanFireAtAge(spawn.Lifetime), "Firing is limited to residence");
        check(spawn.PhaseAtAge(0f) == EncounterMovementPhase.Entry && spawn.PhaseAtAge(entry) == EncounterMovementPhase.Residence &&
            spawn.PhaseAtAge(departure) == EncounterMovementPhase.Exit && spawn.PhaseAtAge(spawn.Lifetime) == EncounterMovementPhase.Complete, "Resident phase boundaries");
        check(Vector2.Distance(spawn.PositionAtAge(entry - 0.0001f), spawn.PositionAtAge(entry + 0.0001f)) < 0.001f &&
            Vector2.Distance(spawn.PositionAtAge(departure - 0.0001f), spawn.PositionAtAge(departure + 0.0001f)) < 0.001f, "Entry, patrol and exit join continuously");
        check(plan[0].MovementSeed != plan[1].MovementSeed && Vector2.Distance(plan[0].PositionAtAge(entry), plan[1].PositionAtAge(entry) - group.formationSpacing) > 0.001f, "Each ship gets an independent patrol path");
        for (int i = 0; i < plan.Length; i++)
        {
            var ship = plan[i]; var area = movement.PatrolBounds(ship.Offset);
            check(ship.MovementSeed == again[i].MovementSeed && ship.PositionAtAge(4f) == again[i].PositionAtAge(4f), "Preview and recompilation reuse deterministic movement");
            for (int step = 0; step <= 100; step++)
            {
                float age = entry + movement.residenceDuration * step / 100f;
                var point = ship.PositionAtAge(age);
                check(point.x >= area.xMin && point.x <= area.xMax && point.y >= area.yMin && point.y <= area.yMax, "Patrol remains in the authored shifted rectangle");
            }
        }
        float grownEntry = movement.EntryDuration(grown[0].ContextAtAge(0f));
        check(Mathf.Approximately(grown[0].Lifetime, group.lifetime / grown[0].MovementSpeed + movement.residenceDuration) &&
            Mathf.Approximately(movement.DepartureAge(grown[0].ContextAtAge(0f)) - grownEntry, movement.residenceDuration), "Endless speeds travel without shortening residence");
        check(grown[0].MovementSeed != spawn.MovementSeed && grown[0].FireInterval < spawn.FireInterval, "New cycles reseed patrol and scale firing");
        check(Mathf.Approximately(route.WaveDuration(wave, 3), grown[2].SpawnAt - 2f + grown[2].Lifetime), "Endless preview duration matches runtime snapshots");
        foreach (ResidentExitDirection direction in Enum.GetValues(typeof(ResidentExitDirection)))
        {
            movement.exitDirection = direction;
            var end = spawn.PositionAtAge(spawn.Lifetime);
            check(direction == ResidentExitDirection.Forward ? end.x < 0f : direction == ResidentExitDirection.Backward ? end.x > 1f :
                direction == ResidentExitDirection.Up ? end.y > 1f : end.y < 0f, "All four exits reach outside the viewport despite formation offsets");
        }
        group.canFire = false; check(!EncounterTimelineCompiler.Compile(route, 0)[0].CanFireAtAge(entry), "Resident respects disabled firing"); group.canFire = true;
        movement.patrolArea = new Rect(0.9f, 0.2f, 0.3f, 0.4f); check(Rejects(route), "Out-of-view patrol area rejected");
        movement.patrolArea = new Rect(0.5f, 0.25f, 0.35f, 0.5f);
        group.offset = new Vector2(0.5f, 0f); check(Rejects(route), "Offscreen formation patrol rejected"); group.offset = Vector2.zero;
        movement.residenceDuration = float.NaN; check(Rejects(route), "Invalid residence time rejected"); movement.residenceDuration = 8f;
        movement.wanderInterval = 0f; check(Rejects(route), "Zero wander interval rejected"); movement.wanderInterval = 1.5f;
        group.firstShotDelay = 8f; check(Rejects(route), "Impossible resident first shot rejected"); group.firstShotDelay = 0.5f;
        var random = route.sections[0].clips[0]; random.randomize = true; random.windowEnd = 5f; random.occurrences = 2;
        random.candidates.Add(new EncounterWeightedWave { wave = wave, weight = 1f });
        check(EncounterTimelineCompiler.Compile(route, 0).Length == 6, "Resident waves compile in weighted random windows");
        EncounterTimelineSamples.EnsureResidentWaves();
        foreach (string name in new[] { "驻留前穿", "驻留上退", "驻留下退", "驻留后退" })
        {
            var asset = AssetDatabase.LoadAssetAtPath<EncounterDefinition>("Assets/Resources/Encounters/" + name + ".asset");
            check(asset && new List<string>(asset.Validate()).Count == 0, "Resident template validates: " + name);
        }
    }

    static void CheckCurveMovement(Action<bool, string> check, List<UnityEngine.Object> temporary, EncounterEnemyArchetype enemy)
    {
        var bezier = ScriptableObject.CreateInstance<BezierEncounterMovement>(); temporary.Add(bezier);
        var speed = ScriptableObject.CreateInstance<EncounterSpeedProfile>(); temporary.Add(speed);
        var resident = ScriptableObject.CreateInstance<ResidentEncounterMovement>(); temporary.Add(resident);
        var wave = ScriptableObject.CreateInstance<EncounterDefinition>(); temporary.Add(wave);
        var route = ScriptableObject.CreateInstance<EncounterTimeline>(); temporary.Add(route);
        var group = new EncounterEnemyGroup { enemy = enemy, count = 1, lifetime = 10f, movementOverride = bezier,
            speedOverride = speed, offset = new Vector2(0.02f, -0.02f) };
        wave.groups.Add(group);
        route.sections.Add(new EncounterTimelineSection { clips = new List<EncounterTimelineClip> { new EncounterTimelineClip { wave = wave } } });
        route.endless.enabled = true; route.endless.loopStartSection = 0;
        check(bezier.Sample(0f) == bezier.start && bezier.Sample(1f) == bezier.end, "Bezier reaches authored endpoints");
        var midpoint = (bezier.start + 3f * bezier.control1 + 3f * bezier.control2 + bezier.end) / 8f;
        check(Vector2.Distance(bezier.Sample(0.5f), midpoint) < 0.00001f, "Cubic Bezier control point weights");
        var uniform = EncounterTimelineCompiler.Compile(route, 0)[0];
        check(Vector2.Distance(uniform.PositionAtAge(5f), midpoint + group.offset) < 0.00001f, "Constant speed override preserves path parameter and offsets");
        speed.speedCurve = AnimationCurve.Linear(0f, 0f, 1f, 2f);
        var ramp = EncounterTimelineCompiler.Compile(route, 0)[0];
        check(Vector2.Distance(ramp.PositionAtAge(5f), bezier.Sample(0.25f) + group.offset) < 0.00001f, "Speed curve integrates velocity instead of treating velocity as position");
        check(ramp.Lifetime == uniform.Lifetime && ramp.PositionAtAge(0f) == uniform.PositionAtAge(0f) && ramp.PositionAtAge(10f) == uniform.PositionAtAge(10f), "Speed override preserves lifetime and endpoints");
        var repeated = EncounterTimelineCompiler.Compile(route, 0)[0];
        var grown = EncounterTimelineCompiler.Compile(route, 0, 2)[0];
        check(ramp.PositionAtAge(3f) == repeated.PositionAtAge(3f) && Vector2.Distance(ramp.PositionAtAge(5f), grown.PositionAtAge(grown.Lifetime * 0.5f)) < 0.00001f, "Preview reproducibility and endless normalized timing");
        speed.speedCurve = AnimationCurve.Linear(0f, 1f, 1f, 1f);
        check(Vector2.Distance(ramp.PositionAtAge(5f), bezier.Sample(0.25f) + group.offset) < 0.00001f, "Compiled speed curve snapshot is isolated from asset edits");
        speed.speedCurve = new AnimationCurve(new Keyframe(0f, 1f, 0f, 0f), new Keyframe(0.25f, 0f, 0f, 0f), new Keyframe(0.75f, 0f, 0f, 0f), new Keyframe(1f, 1f, 0f, 0f));
        var paused = speed.Compile();
        check(Mathf.Approximately(paused.Remap(0.3f), paused.Remap(0.7f)), "Zero speed interval pauses progress");
        float previous = -1f;
        for (int i = 0; i <= 100; i++) { float value = paused.Remap(i / 100f); check(value >= previous && value >= 0f && value <= 1f, "Integrated progress is bounded and monotonic"); previous = value; }
        speed.speedCurve = AnimationCurve.Linear(0f, 0f, 1f, 2f);
        group.movementOverride = resident; group.lifetime = 5f; group.offset = Vector2.zero;
        var staying = EncounterTimelineCompiler.Compile(route, 0)[0];
        float entry = resident.EntryDuration(staying.ContextAtAge(0f)), departure = resident.DepartureAge(staying.ContextAtAge(0f));
        check(Mathf.Approximately(staying.Lifetime, 13f) && staying.CanFireAtAge(entry) && !staying.CanFireAtAge(departure), "Speed override preserves resident timing and firing windows");
        foreach (float seam in new[] { entry, departure })
            check(Vector2.Distance(staying.PositionAtAge(seam - 0.0001f), staying.PositionAtAge(seam + 0.0001f)) < 0.001f, "Resident phases join continuously with speed override");
        for (int i = 0; i <= 100; i++)
        {
            var p = staying.PositionAtAge(entry + resident.residenceDuration * i / 100f);
            check(p.x >= resident.patrolArea.xMin && p.x <= resident.patrolArea.xMax && p.y >= resident.patrolArea.yMin && p.y <= resident.patrolArea.yMax, "Remapped residence stays inside patrol bounds");
        }
        speed.speedCurve = AnimationCurve.Linear(0f, 0f, 1f, 0f); check(Rejects(route), "All-zero speed rejected");
        speed.speedCurve = AnimationCurve.Linear(0f, -1f, 1f, 1f); check(Rejects(route), "Negative speed keys rejected");
        speed.speedCurve = AnimationCurve.Linear(0.1f, 1f, 1f, 1f); check(Rejects(route), "Speed curve domain must cover 0 through 1");
        speed.speedCurve = AnimationCurve.Linear(0f, 1f, 1f, 1f); group.movementOverride = bezier;
        bezier.control1 = new Vector2(float.NaN, 0f); check(Rejects(route), "Invalid Bezier coordinates rejected");
        EncounterTimelineSamples.EnsureCurveWaves();
        foreach (string name in new[] { "变速穿场", "贝塞尔穿场", "变速贝塞尔穿场" })
        {
            var asset = AssetDatabase.LoadAssetAtPath<EncounterDefinition>("Assets/Resources/Encounters/" + name + ".asset");
            check(asset && new List<string>(asset.Validate()).Count == 0, "Curve template validates: " + name);
        }
    }

    static bool Rejects(EncounterTimeline timeline)
    {
        try { EncounterTimelineCompiler.Compile(timeline, 0); return false; }
        catch (InvalidOperationException) { return true; }
    }
}
