using System.Collections.Generic;
using Core.SystemModules;
using UnityEditor;
using UnityEngine;

public static class EncounterTimelineSamples
{
    const string Folder = "Assets/Resources/Encounters";
    public const string StoryPath = Folder + "/StoryEncounterTimeline.asset";
    public const string EndlessPath = Folder + "/EndlessEncounterTimeline.asset";

    [MenuItem("Tools/ShootStar/Create Story Timeline")]
    public static void CreateSamples() => Selection.activeObject = EnsureStoryTimeline();

    public static EncounterTimeline EnsureStoryTimeline()
    {
        var existing = AssetDatabase.LoadAssetAtPath<EncounterTimeline>(StoryPath);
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
        var slow = Group(enemies[0], 1, 0f, 0.75f, 0f); slow.lifetime = 1.4f / 0.052f;
        var fast = Group(enemies[1], 4, 0f, 0.92f, 18f); fast.formationSpacing = new Vector2(0f, -0.14f);
        var mixed = Wave("快慢机穿场", "慢机与稍后入场的快速纵列重叠。", slow, fast);
        var sineGroup = Group(enemies[2], 3, 1f, 0.5f, 0f); sineGroup.movementOverride = sine; sineGroup.attackOverride = aimed;
        sineGroup.healthMultiplier = 1.2f;
        var sineWave = Wave("波形机动", "示例扩展：波形移动、瞄准射击和额外生命倍率。", sineGroup);
        var timeline = Asset<EncounterTimeline>("StoryEncounterTimeline");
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

    [MenuItem("Tools/ShootStar/Create Mode Timelines")]
    public static void EnsureModeTimelines()
    {
        EnsureStoryTimeline();
        if (!AssetDatabase.LoadAssetAtPath<EncounterTimeline>(EndlessPath))
        {
            var train = AssetDatabase.LoadAssetAtPath<EncounterDefinition>(Folder + "/单列穿场.asset");
            var column = AssetDatabase.LoadAssetAtPath<EncounterDefinition>(Folder + "/四机纵列.asset");
            var lanes = AssetDatabase.LoadAssetAtPath<EncounterDefinition>(Folder + "/上下双列.asset");
            var mixed = AssetDatabase.LoadAssetAtPath<EncounterDefinition>(Folder + "/快慢机穿场.asset");
            var sine = AssetDatabase.LoadAssetAtPath<EncounterDefinition>(Folder + "/波形机动.asset");
            if (!train || !column || !lanes || !mixed || !sine) throw new System.InvalidOperationException("创建模式时间线需要完整的示例波次资产。");
            var endless = ScriptableObject.CreateInstance<EncounterTimeline>();
            endless.name = "EndlessEncounterTimeline";
            endless.seed = 5103;
            endless.endless.enabled = true;
            endless.endless.loopStartSection = 1;
            endless.sections = new List<EncounterTimelineSection>
            {
                Section("开场航线（仅首轮）", train),
                new EncounterTimelineSection { label = "随机编队", hint = "本轮随机编排；下一轮重新抽取。", clips = new List<EncounterTimelineClip>
                    { RandomClip(0f, 6f, 3, Candidate(column, 2f), Candidate(lanes, 2f), Candidate(train, 1f)) } },
                new EncounterTimelineSection { label = "机动增援", hint = "固定航线与随机增援重叠。", clips = new List<EncounterTimelineClip>
                    { Clip(lanes, 0f), RandomClip(7f, 14f, 2, Candidate(sine, 2f), Candidate(column, 1f)) } },
                new EncounterTimelineSection { label = "快慢交叠", clips = new List<EncounterTimelineClip>
                    { Clip(mixed, 0f), RandomClip(8f, 14f, 2, Candidate(train, 2f), Candidate(sine, 1f)) } },
                new EncounterTimelineSection { label = "综合推进", clips = new List<EncounterTimelineClip>
                    { Clip(train, 0f), Clip(lanes, 6f), Clip(column, 12f), RandomClip(18f, 25f, 2, Candidate(column, 1f), Candidate(lanes, 1f), Candidate(sine, 1f)) } },
                new EncounterTimelineSection { label = "轮次 Boss", hint = "击败后改装并进入下一轮。", boss = true, offerUpgrade = true }
            };
            AssetDatabase.CreateAsset(endless, EndlessPath);
            AssetDatabase.SaveAssetIfDirty(endless);
        }
    }

    [MenuItem("Tools/ShootStar/Create Resident Waves")]
    public static void EnsureResidentWaves()
    {
        EnsureFolder("Assets/Resources"); EnsureFolder(Folder);
        var enemy = AssetDatabase.LoadAssetAtPath<EncounterEnemyArchetype>(Folder + "/Enemy01.asset");
        if (!enemy) throw new System.InvalidOperationException("缺少 Enemy01 敌人原型。");
        string[] names = { "驻留前穿", "驻留上退", "驻留下退", "驻留后退" };
        for (int i = 0; i < names.Length; i++)
        {
            string movementPath = Folder + "/" + names[i] + "策略.asset";
            var movement = AssetDatabase.LoadAssetAtPath<ResidentEncounterMovement>(movementPath);
            if (!movement)
            {
                movement = ScriptableObject.CreateInstance<ResidentEncounterMovement>();
                movement.exitDirection = (ResidentExitDirection)i;
                AssetDatabase.CreateAsset(movement, movementPath);
                AssetDatabase.SaveAssetIfDirty(movement);
            }
            string wavePath = Folder + "/" + names[i] + ".asset";
            if (AssetDatabase.LoadAssetAtPath<EncounterDefinition>(wavePath)) continue;
            var wave = ScriptableObject.CreateInstance<EncounterDefinition>();
            wave.description = "入场后在指定范围随机游荡射击，驻留结束后按策略方向退场。";
            wave.groups.Add(new EncounterEnemyGroup { enemy = enemy, count = 3, spawnInterval = 0.6f,
                lifetime = 5f, movementOverride = movement, firstShotDelay = 0.5f, fireInterval = 1.5f });
            AssetDatabase.CreateAsset(wave, wavePath);
            AssetDatabase.SaveAssetIfDirty(wave);
        }
    }

    [MenuItem("Tools/ShootStar/Create Curve Waves")]
    public static void EnsureCurveWaves()
    {
        EnsureFolder("Assets/Resources"); EnsureFolder(Folder);
        var enemy = AssetDatabase.LoadAssetAtPath<EncounterEnemyArchetype>(Folder + "/Enemy01.asset");
        if (!enemy) throw new System.InvalidOperationException("缺少 Enemy01 敌人原型。");
        string speedPath = Folder + "/先慢后快速度.asset";
        var speed = AssetDatabase.LoadAssetAtPath<EncounterSpeedProfile>(speedPath);
        if (!speed)
        {
            speed = ScriptableObject.CreateInstance<EncounterSpeedProfile>();
            speed.speedCurve = AnimationCurve.Linear(0f, 0.2f, 1f, 2f);
            AssetDatabase.CreateAsset(speed, speedPath); AssetDatabase.SaveAssetIfDirty(speed);
        }
        var bezier = Asset<BezierEncounterMovement>("贝塞尔穿场策略");
        string[] names = { "变速穿场", "贝塞尔穿场", "变速贝塞尔穿场" };
        for (int i = 0; i < names.Length; i++)
        {
            string path = Folder + "/" + names[i] + ".asset";
            if (AssetDatabase.LoadAssetAtPath<EncounterDefinition>(path)) continue;
            var wave = ScriptableObject.CreateInstance<EncounterDefinition>();
            wave.description = "速度曲线和贝塞尔轨迹可独立配置或组合，时间线预览与运行一致。";
            wave.groups.Add(new EncounterEnemyGroup { enemy = enemy, count = 3, spawnInterval = 0.8f, lifetime = 8f,
                movementOverride = i == 0 ? enemy.movement : bezier, speedOverride = i == 1 ? null : speed });
            AssetDatabase.CreateAsset(wave, path); AssetDatabase.SaveAssetIfDirty(wave);
        }
    }

    static EncounterTimelineClip RandomClip(float from, float to, int count, params EncounterWeightedWave[] candidates) =>
        new EncounterTimelineClip { label = "随机增援", randomize = true, startTime = from, windowEnd = to, occurrences = count,
            candidates = new List<EncounterWeightedWave>(candidates) };

    static EncounterEnemyGroup Group(EncounterEnemyArchetype enemy, int count, float interval, float y, float time) =>
        new EncounterEnemyGroup { enemy = enemy, count = count, spawnInterval = interval, startTime = time,
            lifetime = 1.4f / 0.164f, offset = new Vector2(0f, y - 0.7f), fireInterval = 5.4f };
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
