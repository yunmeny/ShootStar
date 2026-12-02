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
    Label validation, previewCaption, trajectorySelection, trajectoryTiming;
    EncounterTrajectoryCanvas trajectoryCanvas;
    DropdownField trajectoryGroups;
    Button isolateTrajectory;
    Toggle editSharedMovement;
    EncounterMovement authorizedSharedMovement;
    int trajectoryGroupIndex, trajectoryCandidateIndex;
    DropdownField trajectoryCandidates;
    EncounterDefinition EditingWave
    {
        get
        {
            var clip = SelectedClip();
            if (clip == null) return null;
            if (!clip.randomize) return clip.wave;
            return clip.candidates.Count > 0 ? clip.candidates[Mathf.Clamp(trajectoryCandidateIndex, 0, clip.candidates.Count - 1)]?.wave : null;
        }
    }
    EncounterEnemyGroup EditingGroup => EditingWave && EditingWave.groups.Count > 0 ? EditingWave.groups[Mathf.Clamp(trajectoryGroupIndex, 0, EditingWave.groups.Count - 1)] : null;
    Slider scrubber, zoomSlider;
    IntegerField cycleField;
    [SerializeField] int previewCycle;
    ScrollView timelineScroll;
    RatioSplitView sectionsSplit, detailsSplit, previewSplit;
    const float MinZoom = 1f, MaxZoom = 120f;
    string LayoutKey => "ShootStar.EncounterTimeline.Layout." + Application.dataPath;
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
        rootVisualElement.UnregisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);
        rootVisualElement.Clear();
        rootVisualElement.focusable = true;
        rootVisualElement.RegisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);
        var sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/Editor/EncounterTimelineWindow.uss");
        if (sheet && !rootVisualElement.styleSheets.Contains(sheet)) rootVisualElement.styleSheets.Add(sheet);
        var toolbar = new Toolbar();
        var assetField = new ObjectField("关卡时间线") { objectType = typeof(EncounterTimeline), allowSceneObjects = false, value = timeline };
        assetField.style.flexGrow = 1;
        assetField.RegisterValueChangedCallback(e => { timeline = e.newValue as EncounterTimeline; sectionIndex = 0; clipIndex = -1; Rebuild(); });
        toolbar.Add(assetField);
        toolbar.Add(new ToolbarButton(() => { timeline = CreateAsset<EncounterTimeline>("新关卡时间线"); if (timeline) { timeline.sections.Add(new EncounterTimelineSection()); EditorUtility.SetDirty(timeline); } CreateGUI(); }) { text = "新建时间线" });
        var modes = new ToolbarMenu { text = "模式时间线" };
        modes.menu.AppendAction("故事线", _ => SelectTimeline(AssetDatabase.LoadAssetAtPath<EncounterTimeline>(EncounterTimelineSamples.StoryPath)));
        modes.menu.AppendAction("无尽线", _ => SelectTimeline(AssetDatabase.LoadAssetAtPath<EncounterTimeline>(EncounterTimelineSamples.EndlessPath)));
        toolbar.Add(modes);
        toolbar.Add(new ToolbarButton(CreateWave) { text = "新建波次" });
        toolbar.Add(new ToolbarButton(Save) { text = "保存", tooltip = "Ctrl/Cmd+S" });
        toolbar.Add(new ToolbarButton(ResetLayout) { text = "重置布局" });
        var shortcutHelp = new Label("空格 播放/暂停 · ←/→ 步进 0.1 秒（Shift：1 秒）· Home/End 起点/终点 · F 定位片段 · A 适应全部\nCtrl/Cmd+D 复制片段 · Delete/Backspace 删除片段 · Insert 添加片段 · Ctrl/Cmd+S 保存 · Ctrl/Cmd+Z 撤销 · Ctrl/Cmd+Shift+Z / Ctrl+Y 重做 · +/- 缩放 · Esc 暂停并取消选择");
        shortcutHelp.AddToClassList("shortcut-help");
        shortcutHelp.AddToClassList("hidden");
        toolbar.Add(new ToolbarButton(() => shortcutHelp.EnableInClassList("hidden", !shortcutHelp.ClassListContains("hidden"))) { text = "快捷键" });
        rootVisualElement.Add(toolbar);
        rootVisualElement.Add(new Label("波次是可复用积木；段落之间清场，击杀升级改装。段落内片段可重叠，随机区间按种子复现。") { name = "intro" });
        sectionsSplit = new RatioSplitView(false, EditorPrefs.GetFloat(LayoutKey + ".Sections", 0.18f), 150f, 620f,
            value => EditorPrefs.SetFloat(LayoutKey + ".Sections", value)) { name = "sectionsSplit" };
        sectionsSplit.AddToClassList("body"); rootVisualElement.Add(sectionsSplit);
        var left = sectionsSplit.First; left.AddToClassList("sections");
        left.Add(new Label("关卡段落") { name = "sectionTitle" });
        sectionList = new ScrollView(); sectionList.style.flexGrow = 1; left.Add(sectionList);
        left.Add(new Button(() => Change(() => { timeline.sections.Add(new EncounterTimelineSection { label = "新段落" }); sectionIndex = timeline.sections.Count - 1; clipIndex = -1; })) { text = "+ 添加段落" });
        left.Add(new Button(() => { clipIndex = -1; ShowDetails(); }) { text = "段落设置" });
        left.Add(new Button(() => MoveSection(-1)) { text = "↑ 上移段落" });
        left.Add(new Button(() => MoveSection(1)) { text = "↓ 下移段落" });
        left.Add(new Button(() => { if (Section != null) Change(() => { timeline.sections.RemoveAt(sectionIndex); sectionIndex = Mathf.Max(0, sectionIndex - 1); clipIndex = -1; }); }) { text = "删除段落" });
        left.Add(new Button(ShowTimelineSettings) { text = "关卡与无尽设置" });
        detailsSplit = new RatioSplitView(false, EditorPrefs.GetFloat(LayoutKey + ".Details", 0.70f), 340f, 240f,
            value => EditorPrefs.SetFloat(LayoutKey + ".Details", value)) { name = "detailsSplit" };
        sectionsSplit.Second.Add(detailsSplit);
        var center = detailsSplit.First; center.AddToClassList("center");
        previewSplit = new RatioSplitView(true, EditorPrefs.GetFloat(LayoutKey + ".Preview", 0.50f), 130f, 400f,
            value => EditorPrefs.SetFloat(LayoutKey + ".Preview", value)) { name = "previewSplit" };
        center.Add(previewSplit);
        var timelinePane = previewSplit.First;
        var previewPane = previewSplit.Second;
        var controls = new Toolbar();
        controls.Add(new ToolbarButton(AddClip) { text = "+ 片段", tooltip = "Insert：在当前预览时间添加" });
        controls.Add(new ToolbarButton(DuplicateClip) { text = "复制片段", tooltip = "Ctrl/Cmd+D" });
        controls.Add(new ToolbarButton(DeleteClip) { text = "删除片段", tooltip = "Delete / Backspace" });
        zoomSlider = new Slider("缩放", MinZoom, MaxZoom) { value = pixelsPerSecond, tooltip = "+/-：缩放；A：适应全部" }; zoomSlider.style.flexGrow = 1;
        zoomSlider.RegisterValueChangedCallback(e => SetZoom(e.newValue)); controls.Add(zoomSlider);
        timelinePane.Add(controls);
        timelineScroll = new ScrollView(ScrollViewMode.VerticalAndHorizontal); timelineScroll.AddToClassList("timeline-scroll");
        lanes = new VisualElement { name = "timelineLanes" }; lanes.style.position = Position.Relative; timelineScroll.Add(lanes); timelinePane.Add(timelineScroll);
        lanes.RegisterCallback<PointerDownEvent>(e => { if (e.button == 0) rootVisualElement.Focus(); });
        timelinePane.Add(new Label("拖动色块调整时刻 · 点击编辑 · 可从 Project 拖入波次资产") { name = "dragHint" });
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
        previewCaption = new Label("计划轨迹预览（不模拟击杀或预算排队）"); previewCaption.AddToClassList("preview-caption"); previewPane.Add(previewCaption);
        var editControls = new VisualElement(); editControls.AddToClassList("trajectory-controls");
        trajectoryCandidates = new DropdownField("候选波次");
        trajectoryCandidates.RegisterValueChangedCallback(_ => { trajectoryCandidateIndex = trajectoryCandidates.index; trajectoryGroupIndex = 0; ShowDetails(); DrawPreview(); });
        editControls.Add(trajectoryCandidates);
        trajectoryGroups = new DropdownField("敌人组");
        trajectoryGroups.RegisterValueChangedCallback(_ => { trajectoryGroupIndex = trajectoryGroups.index; ShowDetails(); DrawPreview(); });
        editControls.Add(trajectoryGroups);
        var formation = new Toggle("编队编辑"); formation.RegisterValueChangedCallback(e => { trajectoryCanvas.EditFormation = e.newValue; DrawPreview(); }); editControls.Add(formation);
        var snap = new Toggle("吸附 0.05") { value = true }; snap.RegisterValueChangedCallback(e => trajectoryCanvas.Snap = e.newValue); editControls.Add(snap);
        editControls.Add(new Button(() => trajectoryCanvas.ResetView()) { text = "重置视图" });
        isolateTrajectory = new Button(CloneSelectedTrajectory) { text = "一键独立轨迹", tooltip = "复制一个当前片段或随机候选专用的波次，并为所选组复制移动和速度。" };
        editControls.Add(isolateTrajectory);
        editSharedMovement = new Toggle("编辑共享移动");
        editSharedMovement.RegisterValueChangedCallback(e =>
        {
            authorizedSharedMovement = e.newValue ? EditingGroup?.Movement : null;
            ShowDetails();
            DrawPreview();
        });
        editControls.Add(editSharedMovement);
        previewPane.Add(editControls);
        var timingControls = new VisualElement(); timingControls.AddToClassList("trajectory-controls");
        var timeMarkers = new Toggle("等时点") { value = true, name = "showTimeMarkers" };
        timeMarkers.RegisterValueChangedCallback(e => { trajectoryCanvas.ShowTimeMarkers = e.newValue; DrawPreview(); }); timingControls.Add(timeMarkers);
        var interval = new FloatField("间隔（秒）") { value = 0.5f, isDelayed = true, name = "timeMarkerInterval" };
        interval.RegisterValueChangedCallback(e =>
        {
            float value = float.IsNaN(e.newValue) || float.IsInfinity(e.newValue) ? 0.5f : Mathf.Max(0.05f, e.newValue);
            interval.SetValueWithoutNotify(value); trajectoryCanvas.TimeMarkerInterval = value; DrawPreview();
        }); timingControls.Add(interval); previewPane.Add(timingControls);
        trajectoryTiming = new Label(); trajectoryTiming.AddToClassList("trajectory-help"); previewPane.Add(trajectoryTiming);
        trajectorySelection = new Label(); trajectorySelection.AddToClassList("trajectory-selection"); previewPane.Add(trajectorySelection);
        trajectoryCanvas = new EncounterTrajectoryCanvas(() => { playingPreview = false; RefreshPlan(); }, ShowDetails);
        preview = trajectoryCanvas; previewPane.Add(preview);
        var canvasHelp = new Label("左键拖动手柄 · 滚轮缩放 · 中键／Alt+左键平移 · Shift 临时关闭吸附 · 白框为游戏视口（含屏外空间）");
        canvasHelp.AddToClassList("trajectory-help"); previewPane.Add(canvasHelp);
        var aspect = new DropdownField("画幅", new List<string> { "Game View", "16:9", "4:3", "9:16" }, 0);
        aspect.RegisterValueChangedCallback(e => { trajectoryCanvas.Aspect = e.newValue == "16:9" ? 16f / 9f : e.newValue == "4:3" ? 4f / 3f : e.newValue == "9:16" ? 9f / 16f : GameViewAspect(); trajectoryCanvas.ResetView(); });
        trajectoryCanvas.Aspect = GameViewAspect(); previewPane.Add(aspect);
        var playback = new VisualElement(); playback.style.flexDirection = FlexDirection.Row;
        playback.Add(new Button(TogglePreview) { text = "播放 / 暂停", tooltip = "空格" });
        cycleField = new IntegerField("预览轮次") { value = previewCycle + 1, isDelayed = true, tooltip = "第 1 轮为初始难度；后续轮次应用时间线的成长设置，超过上限后难度保持。" };
        cycleField.AddToClassList("cycle-preview");
        cycleField.RegisterValueChangedCallback(e => { previewCycle = Mathf.Clamp(e.newValue, 1, 100000) - 1; cycleField.SetValueWithoutNotify(previewCycle + 1); RefreshPlan(); });
        previewPane.Add(cycleField);
        scrubber = new Slider("时间（秒）", 0f, 30f) { showInputField = true }; scrubber.style.flexGrow = 1;
        scrubber.RegisterValueChangedCallback(_ => DrawPreview()); playback.Add(scrubber); previewPane.Add(playback);
        var detailScroll = new ScrollView(); detailScroll.AddToClassList("details"); detailsSplit.Second.Add(detailScroll);
        details = new VisualElement(); detailScroll.Add(details);
        details.RegisterCallback<SerializedPropertyChangeEvent>(_ => rootVisualElement.schedule.Execute(RefreshPlan));
        validation = new Label(); validation.AddToClassList("validation"); rootVisualElement.Add(validation);
        rootVisualElement.Add(shortcutHelp);
        Rebuild();
    }

    void SelectTimeline(EncounterTimeline asset)
    {
        timeline = asset; sectionIndex = 0; clipIndex = -1; previewCycle = 0; CreateGUI();
    }

    void ResetLayout()
    {
        sectionsSplit?.SetRatio(0.18f, true);
        detailsSplit?.SetRatio(0.70f, true);
        previewSplit?.SetRatio(0.50f, true);
    }

    void Save()
    {
        rootVisualElement.Focus();
        rootVisualElement.schedule.Execute(AssetDatabase.SaveAssets);
    }

    void TogglePreview()
    {
        playingPreview = !playingPreview;
        previousTick = EditorApplication.timeSinceStartup;
    }

    void AddClip()
    {
        if (Section == null || Section.boss) return;
        Change(() => { Section.clips.Add(new EncounterTimelineClip { startTime = scrubber.value }); clipIndex = Section.clips.Count - 1; });
    }

    void DeleteClip()
    {
        if (SelectedClip() == null) return;
        Change(() => { Section.clips.RemoveAt(clipIndex); clipIndex = Mathf.Min(clipIndex, Section.clips.Count - 1); });
    }

    void SetZoom(float value)
    {
        pixelsPerSecond = Mathf.Clamp(value, MinZoom, MaxZoom);
        zoomSlider.SetValueWithoutNotify(pixelsPerSecond);
        DrawTimeline();
    }

    void FrameTimeline()
    {
        float width = timelineScroll.contentViewport.contentRect.width - 92f;
        if (float.IsNaN(width) || width <= 0f) return;
        SetZoom(width / Mathf.Max(1f, TimelineDuration()));
        timelineScroll.scrollOffset = Vector2.zero;
    }

    void FrameClip()
    {
        var clip = SelectedClip();
        if (clip == null) { FrameTimeline(); return; }
        scrubber.value = Mathf.Clamp(clip.startTime, 0f, scrubber.highValue);
        float width = timelineScroll.contentViewport.contentRect.width;
        if (float.IsNaN(width) || width <= 0f) return;
        timelineScroll.scrollOffset = new Vector2(Mathf.Max(0f, 72f + clip.startTime * pixelsPerSecond - width * 0.25f),
            Mathf.Max(0f, clipIndex * 52f - 20f));
    }

    bool FieldHasFocus() => IsInputElement(rootVisualElement.focusController?.focusedElement as VisualElement);

    static bool IsInputElement(VisualElement element)
    {
        for (; element != null; element = element.parent)
            if (element is IMGUIContainer || element.ClassListContains("unity-base-field") || element.ClassListContains("unity-text-input")) return true;
        return false;
    }

    static void ConsumeKey(KeyDownEvent e)
    {
        e.StopImmediatePropagation();
#if !UNITY_2023_2_OR_NEWER
        e.PreventDefault();
#endif
    }

    void OnKeyDown(KeyDownEvent e)
    {
        if (trajectoryCanvas != null && trajectoryCanvas.IsDragging) { ConsumeKey(e); return; }
        if (draggingClip) return;
        if (e.actionKey && e.keyCode == KeyCode.S) { Save(); ConsumeKey(e); return; }
        if (FieldHasFocus() || e.altKey) return;
        bool handled = true;
        if (e.actionKey)
        {
            switch (e.keyCode)
            {
                case KeyCode.D: DuplicateClip(); break;
                case KeyCode.Z: if (e.shiftKey) Undo.PerformRedo(); else Undo.PerformUndo(); break;
                case KeyCode.Y: Undo.PerformRedo(); break;
                default: handled = false; break;
            }
        }
        else
        {
            switch (e.keyCode)
            {
                case KeyCode.Space: TogglePreview(); break;
                case KeyCode.LeftArrow: scrubber.value -= e.shiftKey ? 1f : 0.1f; break;
                case KeyCode.RightArrow: scrubber.value += e.shiftKey ? 1f : 0.1f; break;
                case KeyCode.Home: scrubber.value = 0f; break;
                case KeyCode.End: scrubber.value = scrubber.highValue; break;
                case KeyCode.Delete: case KeyCode.Backspace: DeleteClip(); break;
                case KeyCode.Insert: AddClip(); break;
                case KeyCode.F: FrameClip(); break;
                case KeyCode.A: FrameTimeline(); break;
                case KeyCode.Equals: case KeyCode.Plus: case KeyCode.KeypadPlus: SetZoom(pixelsPerSecond * 1.25f); break;
                case KeyCode.Minus: case KeyCode.KeypadMinus: SetZoom(pixelsPerSecond / 1.25f); break;
                case KeyCode.Escape: playingPreview = false; clipIndex = -1; DrawTimeline(); ShowDetails(); break;
                default: handled = false; break;
            }
        }
        if (handled) ConsumeKey(e);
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
        bool canPreviewLoop = timeline && timeline.endless != null && timeline.endless.enabled && sectionIndex >= timeline.endless.loopStartSection;
        if (!canPreviewLoop) previewCycle = 0;
        cycleField.SetEnabled(canPreviewLoop);
        cycleField.SetValueWithoutNotify(previewCycle + 1);
        var issues = timeline ? new List<string>(timeline.Validate()) : new List<string>();
        validation.text = !timeline ? "请选择或新建时间线，也可点击「打开示例」。" :
            issues.Count > 0 ? string.Join("\n", issues) : "配置有效 · 敌人到达预算上限时排队入场 · 各段落清场后推进";
        validation.EnableInClassList("invalid", issues.Count > 0);
        if (timeline && Section != null && issues.Count == 0) previewSpawns = EncounterTimelineCompiler.Compile(timeline, sectionIndex, previewCycle);
        float duration = 10f;
        foreach (var spawn in previewSpawns) duration = Mathf.Max(duration, spawn.SpawnAt + spawn.Lifetime);
        scrubber.highValue = duration; scrubber.SetValueWithoutNotify(Mathf.Min(scrubber.value, duration));
        DrawTimeline(); DrawPreview();
    }

    void DrawTimeline()
    {
        if (lanes == null) return;
        lanes.Clear();
        float duration = TimelineDuration();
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
            float length = clip.randomize ? clip.windowEnd - clip.startTime : clip.wave ? timeline.WaveDuration(clip.wave, previewCycle) : 3f;
            var block = new Label((clip.randomize ? "随机 ×" + clip.occurrences + "  " : "") + clip.label + "\n" + clip.startTime.ToString("0.0") + "s" + (clip.randomize ? " – " + clip.windowEnd.ToString("0.0") + "s" : ""));
            block.tooltip = clip.randomize ? "随机窗口只约束开始时刻；驻留与退场可延续到窗口外。" : "完整用时 " + length.ToString("0.0") + "s（包含驻留与退场）";
            block.AddToClassList("clip");
            if (clip.randomize) block.AddToClassList("randomClip");
            if (i == clipIndex) block.AddToClassList("selected");
            block.style.left = Mathf.Clamp(72f + clip.startTime * pixelsPerSecond, 0f, 200000f);
            block.style.top = 34f + i * 52f;
            block.style.width = float.IsNaN(length) ? 100f : Mathf.Clamp(length * pixelsPerSecond, 100f, 200000f);
            block.AddManipulator(new ClipDragManipulator(
                () =>
                {
                    rootVisualElement.Focus(); clipIndex = index;
                    foreach (var item in lanes.Query<Label>(className: "clip").ToList()) item.EnableInClassList("selected", item == block);
                    ShowDetails();
                },
                delta => { float shift = Mathf.Max(-clip.startTime, Mathf.Round(delta / pixelsPerSecond * 10f) / 10f); Change(() => { clip.startTime += shift; if (clip.randomize) clip.windowEnd += shift; clipIndex = index; }); },
                active => draggingClip = active));
            lanes.Add(block);
        }
    }

    float TimelineDuration()
    {
        float duration = scrubber == null ? 30f : scrubber.highValue;
        if (Section != null)
            foreach (var clip in Section.clips)
            {
                if (clip == null) continue;
                float end = clip.randomize ? clip.windowEnd : clip.startTime;
                if (!float.IsNaN(end) && !float.IsInfinity(end)) duration = Mathf.Max(duration, end + 5f);
            }
        if (float.IsNaN(duration) || float.IsInfinity(duration)) duration = 30f;
        return duration;
    }

    void ShowDetails()
    {
        DrawPreview();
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
            wave = EditingWave;
        }
        else
        {
            details.Add(new Label("段落设置") { name = "detailTitle" });
            foreach (var property in new[] { "label", "hint", "boss" }) AddProperty(details, section.FindPropertyRelative(property));
            if (Section.boss) AddProperty(details, section.FindPropertyRelative("bossHealthMultiplier"), "Boss 生命倍率");
        }
        details.Bind(detailsObject);
        if (wave)
        {
            details.Add(new Button(() => Selection.activeObject = wave) { text = "在 Inspector 中打开波次" });
            details.Add(new Label("波次内容（共享资产，修改会影响所有引用）"));
            details.Add(new InspectorElement(wave));
            var group = EditingGroup;
            if (group?.Movement)
            {
                var movement = AddStrategyInspector("所选组移动", group.Movement);
                movement.SetEnabled(IsLocalMovement(wave, group) || authorizedSharedMovement == group.Movement);
            }
            if (group?.speedOverride)
            {
                bool localSpeed = AssetDatabase.GetAssetPath(group.speedOverride) == AssetDatabase.GetAssetPath(wave);
                AddStrategyInspector(localSpeed ? "所选组速度曲线" : "所选组速度曲线（共享）", group.speedOverride);
            }
        }
    }

    InspectorElement AddStrategyInspector(string label, UnityEngine.Object strategy)
    {
        details.Add(new Label(label + "：" + strategy.name));
        var inspector = new InspectorElement(strategy);
        details.Add(inspector);
        return inspector;
    }

    static bool IsLocalMovement(EncounterDefinition wave, EncounterEnemyGroup group)
    {
        if (group == null || !group.movementOverride || !AssetDatabase.IsSubAsset(group.movementOverride) ||
            AssetDatabase.GetAssetPath(group.movementOverride) != AssetDatabase.GetAssetPath(wave))
            return false;

        return !wave.groups.Exists(other => other != null && other != group && other.Movement == group.Movement);
    }

    void ShowTimelineSettings()
    {
        details.Unbind(); details.Clear(); detailsObject?.Dispose(); detailsObject = null;
        if (!timeline) return;
        detailsObject = new SerializedObject(timeline);
        details.Add(new Label("关卡设置") { name = "detailTitle" });
        foreach (var field in new[] { "seed", "maxActiveEnemies", "maxActiveProjectiles", "maxVolleyProjectiles", "minVolleyGap" }) AddProperty(details, detailsObject.FindProperty(field));
        var endless = detailsObject.FindProperty("endless");
        details.Add(new Label("无尽循环设置"));
        AddProperty(details, endless.FindPropertyRelative("enabled"), "启用无尽循环");
        AddProperty(details, endless.FindPropertyRelative("loopStartSection"), "循环起始段（从 0 开始）");
        AddProperty(details, endless.FindPropertyRelative("difficultyCapCycle"), "难度成长轮数上限");
        AddProperty(details, endless.FindPropertyRelative("healthPerCycle"), "每轮生命增量");
        AddProperty(details, endless.FindPropertyRelative("damagePerCycle"), "每轮普通敌弹伤害增量");
        AddProperty(details, endless.FindPropertyRelative("movementPerCycle"), "每轮普通敌机移速增量");
        AddProperty(details, endless.FindPropertyRelative("fireRatePerCycle"), "每轮普通敌机射速增量");
        details.Bind(detailsObject);
    }

    void AddProperty(VisualElement parent, SerializedProperty property, string label = null)
    {
        var field = new PropertyField(property, label); parent.Add(field);
        field.RegisterCallback<SerializedPropertyChangeEvent>(_ => rootVisualElement.schedule.Execute(RefreshPlan));
        if (property.name == "randomize" || property.name == "boss")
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

    static float GameViewAspect()
    {
        var size = Handles.GetMainGameViewSize();
        return size.x > 0f && size.y > 0f ? size.x / size.y : 16f / 9f;
    }

    void DrawPreview()
    {
        if (trajectoryCanvas == null || scrubber == null) return;
        var clip = SelectedClip(); var wave = EditingWave;
        var candidateNames = new List<string>();
        if (clip != null && clip.randomize)
            for (int i = 0; i < clip.candidates.Count; i++) candidateNames.Add((i + 1) + ". " + (clip.candidates[i]?.wave ? clip.candidates[i].wave.name : "缺失波次"));
        trajectoryCandidates.style.display = candidateNames.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        trajectoryCandidates.choices = candidateNames;
        if (candidateNames.Count > 0) trajectoryCandidates.SetValueWithoutNotify(candidateNames[Mathf.Clamp(trajectoryCandidateIndex, 0, candidateNames.Count - 1)]);
        var groupNames = new List<string>();
        if (wave)
            for (int i = 0; i < wave.groups.Count; i++) groupNames.Add((i + 1) + ". " + (wave.groups[i]?.enemy ? wave.groups[i].enemy.name : "缺失原型"));
        trajectoryGroups.choices = groupNames; trajectoryGroups.SetEnabled(groupNames.Count > 0);
        trajectoryGroupIndex = Mathf.Clamp(trajectoryGroupIndex, 0, Mathf.Max(0, groupNames.Count - 1));
        trajectoryGroups.SetValueWithoutNotify(groupNames.Count > 0 ? groupNames[trajectoryGroupIndex] : "请选择片段");
        var group = EditingGroup;
        var selected = new List<AuthoredEncounterSpawn>();
        float occurrence = float.PositiveInfinity;
        foreach (var spawn in previewSpawns)
            if (spawn.AuthoringClip == clip && spawn.AuthoringGroup == group && spawn.FormationIndex == 0) { occurrence = spawn.SpawnAt; break; }
        foreach (var spawn in previewSpawns)
            if (spawn.AuthoringClip == clip && spawn.AuthoringGroup == group && Mathf.Abs(spawn.SpawnAt - spawn.FormationIndex * group.spawnInterval - occurrence) < 0.001f) selected.Add(spawn);
        bool illustrative = selected.Count == 0;
        if (illustrative && wave && group != null && new List<string>(wave.Validate()).Count == 0)
            for (int i = 0; i < group.count; i++) selected.Add(new AuthoredEncounterSpawn(group, i, clip.startTime, clip.label, timeline.DifficultyForCycle(previewCycle), unchecked(timeline.seed + i * 7919), clip));
        trajectoryCanvas.Time = scrubber.value;
        trajectoryCanvas.Spawns = selected.ToArray(); trajectoryCanvas.BackgroundSpawns = previewSpawns;
        var movement = group?.Movement;
        bool local = IsLocalMovement(wave, group);
        if (authorizedSharedMovement != movement) authorizedSharedMovement = null;
        isolateTrajectory.SetEnabled(movement);
        editSharedMovement.SetEnabled(movement && !local);
        editSharedMovement.SetValueWithoutNotify(movement && !local && authorizedSharedMovement == movement);
        trajectoryCanvas.SetTarget(wave, group, local || (movement && authorizedSharedMovement == movement));
        trajectoryTiming.text = !trajectoryCanvas.ShowTimeMarkers ? "等时点已隐藏。" :
            "等时点每 " + trajectoryCanvas.EffectiveTimeMarkerInterval.ToString("0.###") + " 秒 · 密集处慢／稀疏处快／停顿重叠 · 悬停查看时间与阶段" +
            (trajectoryCanvas.EffectiveTimeMarkerInterval > trajectoryCanvas.TimeMarkerInterval + 0.0001f ? "（已自动加大间隔以限制点数）" : "");
        trajectorySelection.text = !wave ? "选中片段后编辑轨迹；随机片段可选择候选波次。" :
            "片段：" + clip.label + " ／ 波次：" + wave.name + " ／ 组 " + (trajectoryGroupIndex + 1) + " ／ 策略：" + (movement ? movement.name : "缺失") +
            (local ? "（波次内独立）" : movement && authorizedSharedMovement == movement ? "（编辑共享资源）" : "（共享资源，点「一键独立轨迹」后编辑）") +
            (illustrative ? " · 示意轨迹（本轮未抽中或关卡其它配置无效）" : clip.randomize ? " · 完整轨迹显示首次抽中的实例。" : "");
        previewCaption.text = "轨迹编辑与计划预览 · 第 " + (previewCycle + 1) + " 轮 · " + scrubber.value.ToString("0.0") + "s（不模拟击杀／预算排队）";
    }

    void CloneSelectedTrajectory()
    {
        var wave = EditingWave; var group = EditingGroup; var clip = SelectedClip();
        if (!wave || group == null || !group.Movement || trajectoryCanvas.IsDragging) return;
        string folder = System.IO.Path.GetDirectoryName(AssetDatabase.GetAssetPath(wave))?.Replace('\\', '/') ?? "Assets";
        if (folder != "Assets" && !folder.StartsWith("Assets/", StringComparison.Ordinal))
            folder = "Assets";
        int groupIndex = Mathf.Clamp(trajectoryGroupIndex, 0, wave.groups.Count - 1);
        int candidateIndex = clip.randomize ? Mathf.Clamp(trajectoryCandidateIndex, 0, clip.candidates.Count - 1) : 0;
        CloneTrajectoryAssets(clip, candidateIndex, groupIndex, folder + "/" + wave.name + "_独立.asset");
        authorizedSharedMovement = null;
        RefreshPlan(); ShowDetails();
    }

    void CloneTrajectoryAssets(EncounterTimelineClip clip, int candidate, int groupIndex, string path)
    {
        path = AssetDatabase.GenerateUniqueAssetPath(path);
        var source = clip.randomize ? clip.candidates[candidate].wave : clip.wave;
        var copy = Instantiate(source);
        copy.name = System.IO.Path.GetFileNameWithoutExtension(path);
        AssetDatabase.CreateAsset(copy, path);
        string sourcePath = AssetDatabase.GetAssetPath(source);
        for (int i = 0; i < copy.groups.Count; i++)
        {
            var group = copy.groups[i];
            if (group == null) continue;
            if (group.Movement && (i == groupIndex || AssetDatabase.GetAssetPath(group.Movement) == sourcePath))
                group.movementOverride = CopyStrategy(group.Movement, copy, "组 " + (i + 1) + " 移动");
            if (group.speedOverride && (i == groupIndex || AssetDatabase.GetAssetPath(group.speedOverride) == sourcePath))
                group.speedOverride = CopyStrategy(group.speedOverride, copy, "组 " + (i + 1) + " 速度");
        }
        EditorUtility.SetDirty(copy);
        AssetDatabase.SaveAssetIfDirty(copy);

        Undo.RecordObject(timeline, "使用独立波次与策略");
        if (clip.randomize) clip.candidates[candidate].wave = copy; else clip.wave = copy;
        EditorUtility.SetDirty(timeline);
    }

    static T CopyStrategy<T>(T strategy, EncounterDefinition wave, string name) where T : ScriptableObject
    {
        var copy = Instantiate(strategy);
        copy.name = name;
        AssetDatabase.AddObjectToAsset(copy, wave);
        return copy;
    }

    void Tick()
    {
        if (!playingPreview || scrubber == null) return;
        double now = EditorApplication.timeSinceStartup;
        scrubber.value = Mathf.Repeat(scrubber.value + (float)(now - previousTick), scrubber.highValue);
        previousTick = now;
    }

    void OnProjectChange() { if (lanes != null) { if (!timeline) Rebuild(); else RefreshPlan(); } }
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

    sealed class RatioSplitView : VisualElement
    {
        public VisualElement First { get; } = new VisualElement();
        public VisualElement Second { get; } = new VisualElement();
        public float Ratio { get; private set; }
        readonly bool vertical;
        readonly float minFirst, minSecond;
        readonly Action<float> changed;
        const float DividerSize = 6f;

        public RatioSplitView(bool vertical, float ratio, float minFirst, float minSecond, Action<float> changed)
        {
            this.vertical = vertical; this.minFirst = minFirst; this.minSecond = minSecond; this.changed = changed;
            Ratio = Mathf.Clamp(ratio, 0.05f, 0.95f);
            AddToClassList("ratio-split"); AddToClassList(vertical ? "split-vertical" : "split-horizontal");
            First.AddToClassList("split-first"); Second.AddToClassList("split-second");
            var divider = new VisualElement { name = "splitDivider", tooltip = "拖动调整分区比例" };
            divider.AddToClassList("split-divider");
            divider.AddManipulator(new DividerDrag(this));
            Add(First); Add(divider); Add(Second);
            RegisterCallback<GeometryChangedEvent>(_ => ApplyRatio());
        }

        public void SetRatio(float ratio, bool notify = false)
        {
            Ratio = Mathf.Clamp(ratio, 0.05f, 0.95f); ApplyRatio();
            if (notify) changed?.Invoke(Ratio);
        }

        float Available => Mathf.Max(0f, (vertical ? contentRect.height : contentRect.width) - DividerSize);
        float Dimension => vertical ? First.layout.height : First.layout.width;
        void ApplyRatio()
        {
            float available = Available;
            if (available <= 0f) return;
            float lower = Mathf.Min(minFirst, available * 0.45f);
            float upper = Mathf.Max(lower, available - Mathf.Min(minSecond, available * (vertical ? 0.75f : 0.45f)));
            First.style.flexBasis = Mathf.Clamp(available * Ratio, lower, upper);
        }

        sealed class DividerDrag : PointerManipulator
        {
            readonly RatioSplitView split;
            float start, dimension;
            bool dragging;
            public DividerDrag(RatioSplitView split) { this.split = split; }
            protected override void RegisterCallbacksOnTarget()
            {
                target.RegisterCallback<PointerDownEvent>(Down); target.RegisterCallback<PointerMoveEvent>(Move);
                target.RegisterCallback<PointerUpEvent>(Up); target.RegisterCallback<PointerCaptureOutEvent>(Lost);
            }
            protected override void UnregisterCallbacksFromTarget()
            {
                target.UnregisterCallback<PointerDownEvent>(Down); target.UnregisterCallback<PointerMoveEvent>(Move);
                target.UnregisterCallback<PointerUpEvent>(Up); target.UnregisterCallback<PointerCaptureOutEvent>(Lost);
            }
            void Down(PointerDownEvent e)
            {
                if (e.button != 0 || split.Available <= 0f) return;
                start = split.vertical ? e.position.y : e.position.x;
                dimension = split.Dimension; dragging = true;
                target.CapturePointer(e.pointerId); e.StopPropagation();
            }
            void Move(PointerMoveEvent e)
            {
                if (!dragging || split.Available <= 0f) return;
                float delta = (split.vertical ? e.position.y : e.position.x) - start;
                split.SetRatio((dimension + delta) / split.Available); e.StopPropagation();
            }
            void Up(PointerUpEvent e)
            {
                if (!dragging || e.button != 0) return;
                dragging = false; split.changed?.Invoke(split.Ratio); target.ReleasePointer(e.pointerId); e.StopPropagation();
            }
            void Lost(PointerCaptureOutEvent e)
            {
                if (dragging) split.changed?.Invoke(split.Ratio);
                dragging = false;
            }
        }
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
