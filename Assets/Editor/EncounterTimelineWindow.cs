using System;
using System.Collections.Generic;
using Core.SystemModules;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

public sealed class EncounterTimelineWindow : EditorWindow
{
    [SerializeField] EncounterTimeline timeline;
    [SerializeField] int sectionIndex;
    [SerializeField] int clipIndex = -1;
    [SerializeField] float pixelsPerSecond = 24f;
    VisualElement lanes, details, preview, sectionList;
    Label validation, previewCaption;
    Slider scrubber;
    AuthoredEncounterSpawn[] previewSpawns = new AuthoredEncounterSpawn[0];
    bool playingPreview;
    bool draggingClip;
    double previousTick;
    SerializedObject detailsObject;
    EncounterTimelineSection Section => timeline && sectionIndex >= 0 && sectionIndex < timeline.sections.Count ? timeline.sections[sectionIndex] : null;

    [MenuItem("Tools/ShootStar/Encounter Timeline")]
    public static void Open() => GetWindow<EncounterTimelineWindow>("遭遇时间线");

    [UnityEditor.Callbacks.OnOpenAsset]
    static bool OpenAsset(int id, int line)
    {
        var asset = EditorUtility.InstanceIDToObject(id) as EncounterTimeline;
        if (!asset) return false;
        var window = GetWindow<EncounterTimelineWindow>("遭遇时间线");
        window.timeline = asset;
        window.sectionIndex = 0;
        window.clipIndex = -1;
        window.CreateGUI();
        return true;
    }

    void OnEnable() { Undo.undoRedoPerformed += Rebuild; EditorApplication.update += Tick; }
    void OnDisable() { Undo.undoRedoPerformed -= Rebuild; EditorApplication.update -= Tick; detailsObject?.Dispose(); }

    public void CreateGUI()
    {
        minSize = new Vector2(1000f, 640f);
        rootVisualElement.Clear();
        var sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/Editor/EncounterTimelineWindow.uss");
        if (sheet && !rootVisualElement.styleSheets.Contains(sheet)) rootVisualElement.styleSheets.Add(sheet);
        var toolbar = new Toolbar();
        var assetField = new ObjectField("关卡时间线") { objectType = typeof(EncounterTimeline), allowSceneObjects = false, value = timeline };
        assetField.style.flexGrow = 1;
        assetField.RegisterValueChangedCallback(e => { timeline = e.newValue as EncounterTimeline; sectionIndex = 0; clipIndex = -1; Rebuild(); });
        toolbar.Add(assetField);
        toolbar.Add(new ToolbarButton(() => { timeline = CreateAsset<EncounterTimeline>("新关卡时间线"); if (timeline) { timeline.sections.Add(new EncounterTimelineSection()); EditorUtility.SetDirty(timeline); } CreateGUI(); }) { text = "新建时间线" });
        toolbar.Add(new ToolbarButton(CreateWave) { text = "新建波次" });
        toolbar.Add(new ToolbarButton(() => { timeline = EncounterTimelineSamples.EnsureSamples(); sectionIndex = 0; clipIndex = -1; CreateGUI(); }) { text = "打开示例" });
        toolbar.Add(new ToolbarButton(AssetDatabase.SaveAssets) { text = "保存" });
        rootVisualElement.Add(toolbar);
        rootVisualElement.Add(new Label("波次是可复用积木；段落之间清场／改装。段落内片段可重叠，随机区间按种子复现。") { name = "intro" });
        var body = new VisualElement(); body.AddToClassList("body"); rootVisualElement.Add(body);
        var left = new VisualElement(); left.AddToClassList("sections"); body.Add(left);
        left.Add(new Label("关卡段落") { name = "sectionTitle" });
        sectionList = new ScrollView(); sectionList.style.flexGrow = 1; left.Add(sectionList);
        left.Add(new Button(() => Change(() => { timeline.sections.Add(new EncounterTimelineSection { label = "新段落" }); sectionIndex = timeline.sections.Count - 1; clipIndex = -1; })) { text = "+ 添加段落" });
        left.Add(new Button(() => { clipIndex = -1; ShowDetails(); }) { text = "段落设置" });
        left.Add(new Button(() => MoveSection(-1)) { text = "↑ 上移段落" });
        left.Add(new Button(() => MoveSection(1)) { text = "↓ 下移段落" });
        left.Add(new Button(() => { if (Section != null) Change(() => { timeline.sections.RemoveAt(sectionIndex); sectionIndex = Mathf.Max(0, sectionIndex - 1); clipIndex = -1; }); }) { text = "删除段落" });
        left.Add(new Button(ShowTimelineSettings) { text = "种子与预算" });
        var center = new VisualElement(); center.AddToClassList("center"); body.Add(center);
        var controls = new Toolbar();
        controls.Add(new ToolbarButton(() => Change(() => { if (Section != null && !Section.boss) { Section.clips.Add(new EncounterTimelineClip()); clipIndex = Section.clips.Count - 1; } })) { text = "+ 片段" });
        controls.Add(new ToolbarButton(DuplicateClip) { text = "复制片段" });
        controls.Add(new ToolbarButton(() => { if (SelectedClip() != null) Change(() => { Section.clips.RemoveAt(clipIndex); clipIndex = -1; }); }) { text = "删除片段" });
        var zoom = new Slider("缩放", 8f, 60f) { value = pixelsPerSecond }; zoom.style.flexGrow = 1;
        zoom.RegisterValueChangedCallback(e => { pixelsPerSecond = e.newValue; DrawTimeline(); }); controls.Add(zoom);
        center.Add(controls);
        var scroll = new ScrollView(ScrollViewMode.VerticalAndHorizontal); scroll.style.flexGrow = 1;
        lanes = new VisualElement(); lanes.style.position = Position.Relative; scroll.Add(lanes); center.Add(scroll);
        center.Add(new Label("拖动色块调整时刻 · 点击编辑 · 可从 Project 拖入波次资产") { name = "dragHint" });
        lanes.RegisterCallback<DragUpdatedEvent>(e => { if (DraggedWave()) { DragAndDrop.visualMode = DragAndDropVisualMode.Copy; e.StopPropagation(); } });
        lanes.RegisterCallback<DragPerformEvent>(e =>
        {
            var wave = DraggedWave();
            if (!wave || Section == null || Section.boss) return;
            DragAndDrop.AcceptDrag();
            float time = Mathf.Max(0f, (e.localMousePosition.x - 72f) / pixelsPerSecond);
            Change(() => { Section.clips.Add(new EncounterTimelineClip { label = wave.name, wave = wave, startTime = time }); clipIndex = Section.clips.Count - 1; });
            e.StopPropagation();
        });
        previewCaption = new Label("计划轨迹预览（不模拟击杀或预算排队）"); center.Add(previewCaption);
        preview = new VisualElement(); preview.AddToClassList("preview"); center.Add(preview);
        preview.RegisterCallback<GeometryChangedEvent>(_ => DrawPreview());
        var playback = new VisualElement(); playback.style.flexDirection = FlexDirection.Row;
        playback.Add(new Button(() => { playingPreview = !playingPreview; previousTick = EditorApplication.timeSinceStartup; }) { text = "播放 / 暂停" });
        scrubber = new Slider("时间（秒）", 0f, 30f) { showInputField = true }; scrubber.style.flexGrow = 1;
        scrubber.RegisterValueChangedCallback(_ => DrawPreview()); playback.Add(scrubber); center.Add(playback);
        var detailScroll = new ScrollView(); detailScroll.AddToClassList("details"); body.Add(detailScroll);
        details = new VisualElement(); detailScroll.Add(details);
        details.RegisterCallback<SerializedPropertyChangeEvent>(_ => rootVisualElement.schedule.Execute(RefreshPlan));
        validation = new Label(); validation.AddToClassList("validation"); rootVisualElement.Add(validation);
        Rebuild();
    }

    void Change(Action action)
    {
        if (!timeline) return;
        Undo.RecordObject(timeline, "编辑遭遇时间线"); action(); EditorUtility.SetDirty(timeline); Rebuild();
    }

    void Rebuild()
    {
        if (lanes == null) return;
        sectionList.Clear();
        if (timeline)
        {
            sectionIndex = Mathf.Clamp(sectionIndex, 0, Mathf.Max(0, timeline.sections.Count - 1));
            for (int i = 0; i < timeline.sections.Count; i++)
            {
                int index = i;
                var section = timeline.sections[i];
                var button = new Button(() => { sectionIndex = index; clipIndex = -1; Rebuild(); }) { text = (i + 1) + ". " + (section == null ? "空段落" : section.label) + (section != null && section.boss ? " [Boss]" : "") };
                if (i == sectionIndex) button.AddToClassList("selected"); sectionList.Add(button);
            }
        }
        RefreshPlan(); ShowDetails();
    }

    void RefreshPlan()
    {
        if (draggingClip) return;
        previewSpawns = new AuthoredEncounterSpawn[0];
        var issues = timeline ? new List<string>(timeline.Validate()) : new List<string>();
        validation.text = !timeline ? "请选择或新建时间线，也可点击「打开示例」。" :
            issues.Count > 0 ? string.Join("\n", issues) : "配置有效 · 敌人到达预算上限时排队入场 · 各段落清场后推进";
        validation.EnableInClassList("invalid", issues.Count > 0);
        if (timeline && Section != null && issues.Count == 0) previewSpawns = EncounterTimelineCompiler.Compile(timeline, sectionIndex);
        float duration = 10f;
        foreach (var spawn in previewSpawns) duration = Mathf.Max(duration, spawn.SpawnAt + spawn.Lifetime);
        scrubber.highValue = duration; scrubber.SetValueWithoutNotify(Mathf.Min(scrubber.value, duration));
        DrawTimeline(); DrawPreview();
    }

    void DrawTimeline()
    {
        if (lanes == null) return;
        lanes.Clear();
        float duration = scrubber == null ? 30f : scrubber.highValue;
        if (Section != null)
            foreach (var clip in Section.clips)
            {
                if (clip == null) continue;
                float end = clip.randomize ? clip.windowEnd : clip.startTime;
                if (!float.IsNaN(end) && !float.IsInfinity(end)) duration = Mathf.Max(duration, end + 5f);
            }
        if (float.IsNaN(duration) || float.IsInfinity(duration)) duration = 30f;
        lanes.style.width = Mathf.Min(200000f, 72f + duration * pixelsPerSecond);
        lanes.style.height = Mathf.Max(190f, 38f + (Section == null ? 0 : Section.clips.Count) * 52f);
        double tickStep = Math.Max(5d, Math.Ceiling(duration / 500d) * 5d);
        for (int i = 0; i <= 100; i++)
        {
            double time = i * tickStep; if (time > duration) break;
            var tick = new Label(time.ToString("0") + "s"); tick.AddToClassList("rulerTick"); tick.style.left = Mathf.Min(200000f, 72f + (float)(time * pixelsPerSecond)); lanes.Add(tick);
        }
        if (Section == null) return;
        if (Section.boss) { lanes.Add(new Label("Boss 段：使用 Enemy Manager 的 Boss 预制体；击败后推进。") { name = "bossNote" }); return; }
        for (int i = 0; i < Section.clips.Count; i++)
        {
            int index = i; var clip = Section.clips[i]; if (clip == null) continue;
            if (float.IsNaN(clip.startTime) || float.IsInfinity(clip.startTime)) continue;
            var rowLabel = new Label("片段 " + (i + 1)); rowLabel.AddToClassList("rowLabel"); rowLabel.style.top = 40f + i * 52f; lanes.Add(rowLabel);
            float length = clip.randomize ? clip.windowEnd - clip.startTime : clip.wave ? clip.wave.Duration : 3f;
            var block = new Label((clip.randomize ? "随机 ×" + clip.occurrences + "  " : "") + clip.label + "\n" + clip.startTime.ToString("0.0") + "s" + (clip.randomize ? " – " + clip.windowEnd.ToString("0.0") + "s" : ""));
            block.AddToClassList("clip");
            if (clip.randomize) block.AddToClassList("randomClip");
            if (i == clipIndex) block.AddToClassList("selected");
            block.style.left = Mathf.Clamp(72f + clip.startTime * pixelsPerSecond, 0f, 200000f);
            block.style.top = 34f + i * 52f;
            block.style.width = float.IsNaN(length) ? 100f : Mathf.Clamp(length * pixelsPerSecond, 100f, 200000f);
            block.AddManipulator(new ClipDragManipulator(
                () => { clipIndex = index; ShowDetails(); },
                delta => { float shift = Mathf.Max(-clip.startTime, Mathf.Round(delta / pixelsPerSecond * 10f) / 10f); Change(() => { clip.startTime += shift; if (clip.randomize) clip.windowEnd += shift; clipIndex = index; }); },
                active => draggingClip = active));
            lanes.Add(block);
        }
    }

    void ShowDetails()
    {
        details.Unbind(); details.Clear(); detailsObject?.Dispose(); detailsObject = null;
        if (!timeline || Section == null) return;
        detailsObject = new SerializedObject(timeline);
        var section = detailsObject.FindProperty("sections").GetArrayElementAtIndex(sectionIndex);
        EncounterDefinition wave = null;
        if (SelectedClip() != null)
        {
            details.Add(new Label("片段设置") { name = "detailTitle" });
            var clip = section.FindPropertyRelative("clips").GetArrayElementAtIndex(clipIndex);
            AddProperty(details, clip.FindPropertyRelative("label"), "名称");
            AddProperty(details, clip.FindPropertyRelative("startTime"), "开始时间（秒）");
            AddProperty(details, clip.FindPropertyRelative("randomize"), "随机区间");
            if (SelectedClip().randomize)
            {
                AddProperty(details, clip.FindPropertyRelative("windowEnd"), "窗口结束（秒）");
                AddProperty(details, clip.FindPropertyRelative("occurrences"), "出现次数");
                var candidates = clip.FindPropertyRelative("candidates"); candidates.isExpanded = true;
                AddProperty(details, candidates, "候选波次与权重");
            }
            else AddProperty(details, clip.FindPropertyRelative("wave"), "波次资产");
            wave = SelectedClip().wave;
        }
        else
        {
            details.Add(new Label("段落设置") { name = "detailTitle" });
            foreach (var property in new[] { "label", "hint", "boss", "offerUpgrade" }) AddProperty(details, section.FindPropertyRelative(property));
        }
        details.Bind(detailsObject);
        if (wave)
        {
            details.Add(new Button(() => Selection.activeObject = wave) { text = "在 Inspector 中打开波次" });
            details.Add(new Label("波次内容（共享资产，修改会影响所有引用）"));
            details.Add(new InspectorElement(wave));
        }
    }

    void ShowTimelineSettings()
    {
        details.Unbind(); details.Clear(); detailsObject?.Dispose(); detailsObject = null;
        if (!timeline) return;
        detailsObject = new SerializedObject(timeline);
        details.Add(new Label("关卡设置") { name = "detailTitle" });
        foreach (var field in new[] { "seed", "maxActiveEnemies", "maxActiveProjectiles", "maxVolleyProjectiles", "minVolleyGap" }) AddProperty(details, detailsObject.FindProperty(field));
        details.Bind(detailsObject);
    }

    void AddProperty(VisualElement parent, SerializedProperty property, string label = null)
    {
        var field = new PropertyField(property, label); parent.Add(field);
        field.RegisterCallback<SerializedPropertyChangeEvent>(_ => rootVisualElement.schedule.Execute(RefreshPlan));
        if (property.name == "randomize")
        {
            bool initial = property.boolValue;
            field.RegisterCallback<SerializedPropertyChangeEvent>(e => { if (e.changedProperty.boolValue != initial) rootVisualElement.schedule.Execute(ShowDetails); });
        }
        if (property.name == "wave")
        {
            var initial = property.objectReferenceValue;
            field.RegisterCallback<SerializedPropertyChangeEvent>(e => { if (e.changedProperty.objectReferenceValue != initial) rootVisualElement.schedule.Execute(ShowDetails); });
        }
    }

    void DrawPreview()
    {
        if (preview == null || scrubber == null) return;
        preview.Clear();
        float width = preview.contentRect.width, height = preview.contentRect.height;
        int active = 0;
        foreach (var spawn in previewSpawns)
        {
            float age = scrubber.value - spawn.SpawnAt;
            if (age < 0f || age >= spawn.Lifetime) continue;
            var p = spawn.PositionAtAge(age);
            if (p.x < 0f || p.x > 1f || p.y < 0f || p.y > 1f) continue;
            active++;
            var dot = new Label("◀"); dot.AddToClassList("enemyDot"); dot.tooltip = spawn.Label + " / " + spawn.Prefab.name;
            dot.style.left = p.x * width - 7f; dot.style.top = (1f - p.y) * height - 8f; preview.Add(dot);
        }
        previewCaption.text = "计划轨迹预览 · " + scrubber.value.ToString("0.0") + "s · 屏内 " + active + " 架（不模拟击杀／预算排队）";
    }

    void Tick()
    {
        if (!playingPreview || scrubber == null) return;
        double now = EditorApplication.timeSinceStartup;
        scrubber.value = Mathf.Repeat(scrubber.value + (float)(now - previousTick), scrubber.highValue);
        previousTick = now;
    }

    void OnProjectChange() { if (lanes != null) RefreshPlan(); }
    EncounterTimelineClip SelectedClip() => Section != null && clipIndex >= 0 && clipIndex < Section.clips.Count ? Section.clips[clipIndex] : null;
    static EncounterDefinition DraggedWave() => DragAndDrop.objectReferences.Length == 1 ? DragAndDrop.objectReferences[0] as EncounterDefinition : null;
    void MoveSection(int direction)
    {
        if (Section == null || sectionIndex + direction < 0 || sectionIndex + direction >= timeline.sections.Count) return;
        Change(() => { var section = Section; timeline.sections.RemoveAt(sectionIndex); sectionIndex += direction; timeline.sections.Insert(sectionIndex, section); clipIndex = -1; });
    }
    void DuplicateClip()
    {
        var clip = SelectedClip(); if (clip == null) return;
        Change(() => { var copy = JsonUtility.FromJson<EncounterTimelineClip>(JsonUtility.ToJson(clip)); copy.startTime += 2f; if (copy.randomize) copy.windowEnd += 2f; Section.clips.Insert(clipIndex + 1, copy); clipIndex++; });
    }
    void CreateWave()
    {
        var wave = CreateAsset<EncounterDefinition>("新遭遇波次");
        if (wave) { wave.groups.Add(new EncounterEnemyGroup()); EditorUtility.SetDirty(wave); Selection.activeObject = wave; }
    }
    static T CreateAsset<T>(string name) where T : ScriptableObject
    {
        string path = EditorUtility.SaveFilePanelInProject(name, name, "asset", "选择资产保存位置");
        if (string.IsNullOrEmpty(path)) return null;
        var asset = CreateInstance<T>(); AssetDatabase.CreateAsset(asset, path); return asset;
    }

    sealed class ClipDragManipulator : PointerManipulator
    {
        readonly Action select;
        readonly Action<float> commit;
        readonly Action<bool> setDragging;
        Vector2 start;
        bool dragging;
        public ClipDragManipulator(Action select, Action<float> commit, Action<bool> setDragging) { this.select = select; this.commit = commit; this.setDragging = setDragging; }
        protected override void RegisterCallbacksOnTarget()
        {
            target.RegisterCallback<PointerDownEvent>(Down); target.RegisterCallback<PointerMoveEvent>(Move);
            target.RegisterCallback<PointerUpEvent>(Up); target.RegisterCallback<PointerCaptureOutEvent>(Cancel);
        }
        protected override void UnregisterCallbacksFromTarget()
        {
            target.UnregisterCallback<PointerDownEvent>(Down); target.UnregisterCallback<PointerMoveEvent>(Move);
            target.UnregisterCallback<PointerUpEvent>(Up); target.UnregisterCallback<PointerCaptureOutEvent>(Cancel);
        }
        void Down(PointerDownEvent e)
        {
            if (e.button != 0) return;
            start = e.position; dragging = true; setDragging(true); target.CapturePointer(e.pointerId); select(); e.StopPropagation();
        }
        void Move(PointerMoveEvent e)
        {
            if (!dragging) return;
            target.style.translate = new Translate(e.position.x - start.x, 0f); e.StopPropagation();
        }
        void Up(PointerUpEvent e)
        {
            if (!dragging) return;
            dragging = false; setDragging(false); target.ReleasePointer(e.pointerId); target.style.translate = new Translate(0f, 0f);
            float delta = e.position.x - start.x; if (Mathf.Abs(delta) > 2f) commit(delta);
            e.StopPropagation();
        }
        void Cancel(PointerCaptureOutEvent e) { dragging = false; setDragging(false); target.style.translate = new Translate(0f, 0f); }
    }
}
