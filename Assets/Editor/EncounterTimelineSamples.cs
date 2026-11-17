using System.Collections.Generic;
using Core.SystemModules;
using UnityEditor;
using UnityEngine;

public static class EncounterTimelineSamples
{
    const string Folder = "Assets/Resources/Encounters";
    public const string TimelinePath = Folder + "/DefaultEncounterTimeline.asset";

    [MenuItem("Tools/ShootStar/Create Encounter Samples")]
    public static void CreateSamples() => Selection.activeObject = EnsureSamples();

    public static EncounterTimeline EnsureSamples()
    {
        var existing = AssetDatabase.LoadAssetAtPath<EncounterTimeline>(TimelinePath);
        if (existing) return existing;
        EnsureFolder("Assets/Resources"); EnsureFolder(Folder);
        var movement = Asset<LinearEncounterMovement>("LinearPass");
        var sine = Asset<SineEncounterMovement>("SinePass");
        var nativeAttack = Asset<VolleyEncounterAttack>("NativeVolley");
        var aimed = Asset<VolleyEncounterAttack>("AimedVolley"); aimed.aimAtPlayer = true; EditorUtility.SetDirty(aimed);
        var enemies = new List<EncounterEnemyArchetype>();
        for (int i = 1; i <= 3; i++)
        {
            var enemy = Asset<EncounterEnemyArchetype>("Enemy" + i.ToString("00"));
            enemy.prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemies/Enemy " + i.ToString("00") + ".prefab");
            enemy.movement = movement; enemy.attack = nativeAttack;
            EditorUtility.SetDirty(enemy); enemies.Add(enemy);
        }
        var train = Wave("单列穿场", "同一航线连续入场。调整 count 和 spawnInterval 修改密度。",
            Group(enemies[0], 4, 0.8f, 0.88f, 0f));
        var columnGroup = Group(enemies[1], 4, 0f, 0.92f, 0f);
        columnGroup.formationSpacing = new Vector2(0f, -0.14f);
        var column = Wave("四机纵列", "同时入场，纵向间距保持不变。", columnGroup);
        var lanes = Wave("上下双列", "上下航线同时入场，可在两个组中分别覆盖攻击策略。",
            Group(enemies[0], 2, 0.8f, 0.88f, 0f), Group(enemies[2], 2, 0.8f, 0.18f, 0f));
        var slow = Group(enemies[0], 1, 0f, 0.75f, 0f); slow.lifetime = 1.4f / EncounterChapter.SlowShipSpeed;
        var fast = Group(enemies[1], 4, 0f, 0.92f, 18f); fast.formationSpacing = new Vector2(0f, -0.14f);
        var mixed = Wave("快慢机穿场", "慢机与稍后入场的快速纵列重叠。", slow, fast);
        var sineGroup = Group(enemies[2], 3, 1f, 0.5f, 0f); sineGroup.movementOverride = sine; sineGroup.attackOverride = aimed;
        sineGroup.healthMultiplier = 1.2f;
        var sineWave = Wave("波形机动", "示例扩展：波形移动、瞄准射击和额外生命倍率。", sineGroup);
        var timeline = Asset<EncounterTimeline>("DefaultEncounterTimeline");
        timeline.sections = new List<EncounterTimelineSection>
        {
            Section("单列穿场", train), Section("四机纵列", column), Section("上下双列", lanes), Section("快慢机穿场", mixed),
            new EncounterTimelineSection { label = "固定与随机组合", hint = "首个编队固定，后续在窗口内随机抽取。", clips = new List<EncounterTimelineClip>
            {
                Clip(train, 0f),
                new EncounterTimelineClip { label = "随机增援", randomize = true, startTime = 10f, windowEnd = 17f, occurrences = 2,
                    candidates = new List<EncounterWeightedWave> { Candidate(column, 2f), Candidate(lanes, 2f), Candidate(sineWave, 1f) } }
            } },
            new EncounterTimelineSection { label = "综合遭遇", hint = "多个可复用片段拼接，可拖动调整重叠。", clips = new List<EncounterTimelineClip>
                { Clip(train, 0f), Clip(lanes, 11f), Clip(column, 22f), Clip(mixed, 33f) } },
            new EncounterTimelineSection { label = "最终 Boss", hint = "使用现有 Boss 的弹幕与激光行为。", boss = true, offerUpgrade = false }
        };
        EditorUtility.SetDirty(timeline); AssetDatabase.SaveAssets();
        return timeline;
    }

    static EncounterEnemyGroup Group(EncounterEnemyArchetype enemy, int count, float interval, float y, float time) =>
        new EncounterEnemyGroup { enemy = enemy, count = count, spawnInterval = interval, startTime = time,
            lifetime = 1.4f / EncounterChapter.SmallShipSpeed, offset = new Vector2(0f, y - 0.7f), fireInterval = 5.4f };
    static EncounterDefinition Wave(string name, string description, params EncounterEnemyGroup[] groups)
    {
        var wave = Asset<EncounterDefinition>(name); wave.description = description; wave.groups = new List<EncounterEnemyGroup>(groups);
        EditorUtility.SetDirty(wave); return wave;
    }
    static EncounterTimelineSection Section(string label, EncounterDefinition wave) => new EncounterTimelineSection
        { label = label, hint = wave.description, clips = new List<EncounterTimelineClip> { Clip(wave, 0f) } };
    static EncounterTimelineClip Clip(EncounterDefinition wave, float time) => new EncounterTimelineClip { label = wave.name, wave = wave, startTime = time };
    static EncounterWeightedWave Candidate(EncounterDefinition wave, float weight) => new EncounterWeightedWave { wave = wave, weight = weight };
    static T Asset<T>(string name) where T : ScriptableObject
    {
        string path = Folder + "/" + name + ".asset";
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset) return asset;
        asset = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(asset, path); return asset;
    }
    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int split = path.LastIndexOf('/'); AssetDatabase.CreateFolder(path.Substring(0, split), path.Substring(split + 1));
    }
}
