using System;
using System.Collections.Generic;
using Core.SystemModules;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

public sealed class EncounterTrajectoryCanvas : VisualElement
{
    public enum HandleKind { Start, End, Control1, Control2, AreaCenter, AreaMin, AreaMax, AreaTopLeft, AreaBottomRight, Offset, Spacing }
    public bool Snap = true, EditFormation;
    public bool ShowTimeMarkers = true;
    public float TimeMarkerInterval = 0.5f;
    public float EffectiveTimeMarkerInterval { get; private set; } = 0.5f;
    public readonly struct TimeMarker
    {
        public readonly int Ship;
        public readonly float Age, TimelineTime;
        public readonly Vector2 Position;
        public readonly EncounterMovementPhase Phase;
        public TimeMarker(int ship, float age, AuthoredEncounterSpawn spawn)
        { Ship = ship; Age = age; TimelineTime = spawn.SpawnAt + age; Position = spawn.PositionAtAge(age); Phase = spawn.PhaseAtAge(age); }
    }
    readonly List<TimeMarker> timeMarkers = new List<TimeMarker>();
    public IReadOnlyList<TimeMarker> TimeMarkers => timeMarkers;
    int hoveredTimeMarker = -1;
    public float Aspect = 16f / 9f;
    public float Time;
    public EncounterEnemyGroup Group { get; private set; }
    public EncounterDefinition Wave { get; private set; }
    public AuthoredEncounterSpawn[] Spawns = Array.Empty<AuthoredEncounterSpawn>();
    public AuthoredEncounterSpawn[] BackgroundSpawns = Array.Empty<AuthoredEncounterSpawn>();
    readonly Action changed, finished;
    readonly List<HandleKind> kinds = new List<HandleKind>();
    readonly List<Label> labels = new List<Label>();
    float zoom = 1f;
    Vector2 pan;
    HandleKind dragging;
    Vector2 original, dragOrigin;
    Rect originalArea;
    int undoGroup;
    bool editing;
    public bool IsDragging => editing;
    EncounterMovement Movement => Group?.Movement;
    public Rect ViewRect
    {
        get
        {
            float width = Mathf.Min(contentRect.width / 1.6f, contentRect.height / (1.6f / Aspect)) * zoom;
            var size = new Vector2(width, width / Aspect);
            return new Rect(contentRect.center + pan - size * 0.5f, size);
        }
    }
    public Vector2 ToCanvas(Vector2 p) { var r = ViewRect; return new Vector2(r.x + p.x * r.width, r.yMax - p.y * r.height); }
    public Vector2 ToViewport(Vector2 p) { var r = ViewRect; return new Vector2((p.x - r.x) / r.width, (r.yMax - p.y) / r.height); }

    public EncounterTrajectoryCanvas(Action changed, Action finished)
    {
        this.changed = changed; this.finished = finished;
        name = "trajectoryCanvas"; AddToClassList("trajectory-canvas"); focusable = true;
        generateVisualContent += Draw;
        RegisterCallback<GeometryChangedEvent>(_ => UpdateLabels());
        RegisterCallback<WheelEvent>(e =>
        {
            if (editing) return;
            var point = ToViewport(e.localMousePosition);
            zoom = Mathf.Clamp(zoom * Mathf.Exp(-e.delta.y * 0.08f), 0.3f, 8f);
            pan += e.localMousePosition - ToCanvas(point);
            UpdateLabels(); MarkDirtyRepaint(); e.StopPropagation();
        });
        RegisterCallback<PointerMoveEvent>(e =>
        {
            int hit = IsDragging || !ShowTimeMarkers ? -1 : FindTimeMarker(e.localPosition);
            if (hit != hoveredTimeMarker) { hoveredTimeMarker = hit; MarkDirtyRepaint(); }
            tooltip = hit >= 0 ? DescribeTimeMarker(hit) : "左键拖动手柄；滚轮缩放；中键／Alt+左键平移。";
        });
        RegisterCallback<PointerLeaveEvent>(_ => { hoveredTimeMarker = -1; MarkDirtyRepaint(); });
        this.AddManipulator(new CanvasDrag(this));
    }
    public void ResetView() { zoom = 1f; pan = Vector2.zero; UpdateLabels(); MarkDirtyRepaint(); }
    public void SetTarget(EncounterDefinition wave, EncounterEnemyGroup group, bool canEditMovement)
    {
        if (editing && (Wave != wave || Group != group)) EndEdit();
        Wave = wave; Group = group;
        kinds.Clear();
        if (Movement)
        {
            if (EditFormation) { kinds.Add(HandleKind.Offset); if (group.count > 1) kinds.Add(HandleKind.Spacing); }
            else if (canEditMovement && Movement is ResidentEncounterMovement)
                kinds.AddRange(new[] { HandleKind.Start, HandleKind.AreaCenter, HandleKind.AreaMin, HandleKind.AreaMax, HandleKind.AreaTopLeft, HandleKind.AreaBottomRight });
            else if (canEditMovement && Movement is LinearEncounterMovement)
            {
                kinds.Add(HandleKind.Start); kinds.Add(HandleKind.End);
                if (Movement is BezierEncounterMovement) { kinds.Add(HandleKind.Control1); kinds.Add(HandleKind.Control2); }
            }
        }
        Clear(); labels.Clear();
        foreach (var kind in kinds)
        {
            var label = new Label { pickingMode = PickingMode.Ignore }; label.AddToClassList("trajectory-handle-label");
            labels.Add(label); Add(label);
        }
        RebuildTimeMarkers(); UpdateLabels(); MarkDirtyRepaint();
    }
    public void RebuildTimeMarkers()
    {
        hoveredTimeMarker = -1; timeMarkers.Clear();
        float requested = float.IsNaN(TimeMarkerInterval) || float.IsInfinity(TimeMarkerInterval) ? 0.5f : Mathf.Max(0.05f, TimeMarkerInterval);
        float longest = 0f;
        foreach (var spawn in Spawns) longest = Mathf.Max(longest, spawn.Lifetime);
        // Bound marker cost for very long routes or large formations, with one common time step for every ship.
        int intervals = Mathf.Min(256, Mathf.Max(1, 4096 / Mathf.Max(1, Spawns.Length) - 1));
        EffectiveTimeMarkerInterval = Mathf.Max(requested, longest / intervals);
        if (!ShowTimeMarkers) return;
        for (int ship = 0; ship < Spawns.Length; ship++)
        {
            var spawn = Spawns[ship];
            int count = Mathf.Min(intervals, Mathf.FloorToInt(spawn.Lifetime / EffectiveTimeMarkerInterval));
            for (int i = 0; i <= count; i++) timeMarkers.Add(new TimeMarker(ship, i * EffectiveTimeMarkerInterval, spawn));
        }
    }
    public int FindTimeMarker(Vector2 point)
    {
        int nearest = -1; float distance = 64f;
        for (int i = 0; i < timeMarkers.Count; i++)
        {
            float d = (point - ToCanvas(timeMarkers[i].Position)).sqrMagnitude;
            if (d < distance) { nearest = i; distance = d; }
        }
        return nearest;
    }
    public string DescribeTimeMarker(int index)
    {
        var marker = timeMarkers[index]; float first = marker.Age, last = marker.Age; int overlapping = 0;
        foreach (var other in timeMarkers)
            if (other.Ship == marker.Ship && (other.Position - marker.Position).sqrMagnitude < 0.00000001f)
            { first = Mathf.Min(first, other.Age); last = Mathf.Max(last, other.Age); overlapping++; }
        string phase = marker.Phase == EncounterMovementPhase.Entry ? "入场" : marker.Phase == EncounterMovementPhase.Residence ? "驻留" : marker.Phase == EncounterMovementPhase.Exit ? "退场" : marker.Phase == EncounterMovementPhase.Complete ? "结束" : "穿场";
        return "第 " + (marker.Ship + 1) + " 架 · " + phase + "\n入场后 " + marker.Age.ToString("0.00") + " 秒 · 段落时间 " + marker.TimelineTime.ToString("0.00") + " 秒" +
            "\n位置 (" + marker.Position.x.ToString("0.000") + ", " + marker.Position.y.ToString("0.000") + ")" +
            (overlapping > 1 ? "\n同位置 " + overlapping + " 个采样点：入场后 " + first.ToString("0.00") + "–" + last.ToString("0.00") + " 秒（可能停顿或轨迹重访）" : "");
    }
    public Vector2 HandlePosition(HandleKind kind)
    {
        if (!Movement) return Vector2.zero;
        var resident = Movement as ResidentEncounterMovement;
        var linear = Movement as LinearEncounterMovement;
        var bezier = Movement as BezierEncounterMovement;
        var area = resident ? resident.patrolArea : new Rect();
        Vector2 value;
        switch (kind)
        {
            case HandleKind.Start: value = resident ? resident.start : linear.start; break;
            case HandleKind.End: value = linear.end; break;
            case HandleKind.Control1: value = bezier.control1; break;
            case HandleKind.Control2: value = bezier.control2; break;
            case HandleKind.AreaMin: value = area.min; break;
            case HandleKind.AreaMax: value = area.max; break;
            case HandleKind.AreaTopLeft: value = new Vector2(area.xMin, area.yMax); break;
            case HandleKind.AreaBottomRight: value = new Vector2(area.xMax, area.yMin); break;
            case HandleKind.AreaCenter: value = area.center; break;
            default:
                value = resident ? area.center : Movement.Sample(0.5f);
                if (kind == HandleKind.Spacing) value += Group.formationSpacing;
                break;
        }
        return value + Group.offset;
    }
    static string Title(HandleKind k)
    {
        switch (k)
        {
            case HandleKind.Start: return "起点"; case HandleKind.End: return "终点";
            case HandleKind.Control1: return "控制点 1"; case HandleKind.Control2: return "控制点 2";
            case HandleKind.AreaCenter: return "驻留范围"; case HandleKind.Offset: return "组偏移";
            case HandleKind.Spacing: return "第 2 架／编队间距"; default: return "";
        }
    }
    void UpdateLabels()
    {
        if (ViewRect.width <= 0f) return;
        for (int i = 0; i < labels.Count; i++)
        {
            var point = HandlePosition(kinds[i]); var pixel = ToCanvas(point);
            string title = Title(kinds[i]);
            labels[i].text = title.Length == 0 ? "" : title + " (" + point.x.ToString("0.00") + ", " + point.y.ToString("0.00") + ")";
            labels[i].style.left = pixel.x + 9f; labels[i].style.top = pixel.y - 18f;
        }
    }
    public void BeginEdit(HandleKind kind, Vector2 pointer)
    {
        if (!Wave || !Movement) return;
        editing = true; dragging = kind; dragOrigin = pointer; original = HandlePosition(kind);
        if (Movement is ResidentEncounterMovement resident) originalArea = resident.patrolArea;
        Undo.IncrementCurrentGroup(); undoGroup = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("编辑遭遇轨迹");
        Undo.RegisterCompleteObjectUndo(kind == HandleKind.Offset || kind == HandleKind.Spacing ? (UnityEngine.Object)Wave : Movement, "编辑遭遇轨迹");
    }
    public void MoveEdit(Vector2 pointer, bool disableSnap)
    {
        if (!editing) return;
        Vector2 point = original + pointer - dragOrigin;
        if (Snap && !disableSnap) point = new Vector2(Mathf.Round(point.x / 0.05f) * 0.05f, Mathf.Round(point.y / 0.05f) * 0.05f);
        var resident = Movement as ResidentEncounterMovement;
        Vector2 local = point - Group.offset;
        if (dragging == HandleKind.Offset) Group.offset += point - HandlePosition(dragging);
        else if (dragging == HandleKind.Spacing) Group.formationSpacing += point - HandlePosition(dragging);
        else if (dragging == HandleKind.Start) { if (resident) resident.start = local; else ((LinearEncounterMovement)Movement).start = local; }
        else if (dragging == HandleKind.End) ((LinearEncounterMovement)Movement).end = local;
        else if (dragging == HandleKind.Control1) ((BezierEncounterMovement)Movement).control1 = local;
        else if (dragging == HandleKind.Control2) ((BezierEncounterMovement)Movement).control2 = local;
        else if (resident)
        {
            var area = originalArea;
            if (dragging == HandleKind.AreaCenter) area.position += point - original;
            else
            {
                float xmin = area.xMin, xmax = area.xMax, ymin = area.yMin, ymax = area.yMax;
                if (dragging == HandleKind.AreaMin || dragging == HandleKind.AreaTopLeft) xmin = Mathf.Min(local.x, xmax - 0.02f);
                else xmax = Mathf.Max(local.x, xmin + 0.02f);
                if (dragging == HandleKind.AreaMin || dragging == HandleKind.AreaBottomRight) ymin = Mathf.Min(local.y, ymax - 0.02f);
                else ymax = Mathf.Max(local.y, ymin + 0.02f);
                area = Rect.MinMaxRect(xmin, ymin, xmax, ymax);
            }
            resident.patrolArea = ClampArea(area);
        }
        if (resident && (dragging == HandleKind.Offset || dragging == HandleKind.Spacing))
        {
            var area = resident.patrolArea;
            if (dragging == HandleKind.Offset)
            {
                var last = Group.formationSpacing * (Group.count - 1);
                Group.offset = new Vector2(Mathf.Clamp(Group.offset.x, -area.xMin - Mathf.Min(0f, last.x), 1f - area.xMax - Mathf.Max(0f, last.x)),
                    Mathf.Clamp(Group.offset.y, -area.yMin - Mathf.Min(0f, last.y), 1f - area.yMax - Mathf.Max(0f, last.y)));
            }
            else if (Group.count > 1)
                Group.formationSpacing = new Vector2(Mathf.Clamp(Group.formationSpacing.x, (-area.xMin - Group.offset.x) / (Group.count - 1), (1f - area.xMax - Group.offset.x) / (Group.count - 1)),
                    Mathf.Clamp(Group.formationSpacing.y, (-area.yMin - Group.offset.y) / (Group.count - 1), (1f - area.yMax - Group.offset.y) / (Group.count - 1)));
        }
        EditorUtility.SetDirty(dragging == HandleKind.Offset || dragging == HandleKind.Spacing ? (UnityEngine.Object)Wave : Movement);
        UpdateLabels(); MarkDirtyRepaint(); changed?.Invoke();
    }
    Rect ClampArea(Rect area)
    {
        var last = Group.offset + Group.formationSpacing * (Group.count - 1);
        Vector2 min = Vector2.Max(Vector2.zero, -Vector2.Min(Group.offset, last));
        Vector2 max = Vector2.Min(Vector2.one, Vector2.one - Vector2.Max(Group.offset, last));
        var size = Vector2.Min(area.size, max - min);
        return new Rect(new Vector2(Mathf.Clamp(area.x, min.x, max.x - size.x), Mathf.Clamp(area.y, min.y, max.y - size.y)), size);
    }
    public void EndEdit()
    {
        if (!editing) return;
        editing = false; Undo.CollapseUndoOperations(undoGroup); finished?.Invoke();
    }
    void Draw(MeshGenerationContext context)
    {
        if (contentRect.width < 1f || contentRect.height < 1f) return;
        var p = context.painter2D;
        Action<Vector2, Vector2, Color, float> line = (a, b, color, thickness) => { p.strokeColor = color; p.lineWidth = thickness; p.BeginPath(); p.MoveTo(a); p.LineTo(b); p.Stroke(); };
        Action<Rect, Color> box = (r, color) => { p.strokeColor = color; p.lineWidth = 1f; p.BeginPath(); p.MoveTo(r.min); p.LineTo(new Vector2(r.xMax, r.yMin)); p.LineTo(r.max); p.LineTo(new Vector2(r.xMin, r.yMax)); p.ClosePath(); p.Stroke(); };
        Color grid = new Color(0.25f, 0.32f, 0.4f, 0.4f);
        for (int i = 0; i <= 20; i++) { float t = i / 20f; line(ToCanvas(new Vector2(t, 0)), ToCanvas(new Vector2(t, 1)), grid, 1f); line(ToCanvas(new Vector2(0, t)), ToCanvas(new Vector2(1, t)), grid, 1f); }
        var view = ViewRect; box(view, new Color(0.6f, 0.75f, 0.9f));
        foreach (var spawn in Spawns)
        {
            p.strokeColor = new Color(0.35f, 0.85f, 0.7f, 0.7f); p.lineWidth = 1.5f; p.BeginPath();
            for (int i = 0; i <= 160; i++) { var point = ToCanvas(spawn.PositionAtAge(spawn.Lifetime * i / 160f)); if (i == 0) p.MoveTo(point); else p.LineTo(point); }
            p.Stroke();
            for (int i = 1; i < 5; i++)
            {
                float t = i / 5f; var a = ToCanvas(spawn.PositionAtAge(spawn.Lifetime * t)); var b = ToCanvas(spawn.PositionAtAge(spawn.Lifetime * (t - 0.003f)));
                if ((a - b).sqrMagnitude < 0.01f) continue;
                var d = (a - b).normalized; var n = new Vector2(-d.y, d.x);
                line(a, a - d * 7f + n * 3f, Color.cyan, 1f); line(a, a - d * 7f - n * 3f, Color.cyan, 1f);
            }
        }
        if (ShowTimeMarkers)
            for (int i = 0; i < timeMarkers.Count; i++)
            {
                var marker = timeMarkers[i]; var point = ToCanvas(marker.Position);
                p.fillColor = i == hoveredTimeMarker ? Color.white : marker.Phase == EncounterMovementPhase.Entry ? new Color(0.5f, 0.75f, 1f) :
                    marker.Phase == EncounterMovementPhase.Residence ? new Color(0.6f, 1f, 0.65f) : marker.Phase == EncounterMovementPhase.Exit ? new Color(1f, 0.65f, 0.4f) : new Color(0.9f, 0.8f, 1f);
                p.BeginPath(); p.Arc(point, i == hoveredTimeMarker ? 5f : 2.7f, 0f, 360f); p.Fill();
            }
        foreach (var spawn in BackgroundSpawns)
        {
            float age = Time - spawn.SpawnAt; if (age < 0f || age >= spawn.Lifetime) continue;
            var point = ToCanvas(spawn.PositionAtAge(age));
            box(new Rect(point - Vector2.one * 3f, Vector2.one * 6f), new Color(1f, 0.8f, 0.4f));
        }
        if (Movement is BezierEncounterMovement bezier)
        {
            line(ToCanvas(bezier.start + Group.offset), ToCanvas(bezier.control1 + Group.offset), Color.gray, 1f);
            line(ToCanvas(bezier.end + Group.offset), ToCanvas(bezier.control2 + Group.offset), Color.gray, 1f);
        }
        if (Movement is ResidentEncounterMovement resident)
        {
            var area = resident.PatrolBounds(Group.offset);
            box(new Rect(ToCanvas(new Vector2(area.xMin, area.yMax)), new Vector2(area.width * view.width, area.height * view.height)), Color.green);
        }
        foreach (var kind in kinds)
        {
            var point = ToCanvas(HandlePosition(kind));
            box(new Rect(point - Vector2.one * 5f, Vector2.one * 10f), kind == HandleKind.Control1 || kind == HandleKind.Control2 ? Color.yellow : Color.white);
        }
    }
    sealed class CanvasDrag : PointerManipulator
    {
        readonly EncounterTrajectoryCanvas canvas;
        bool active, panDrag;
        Vector2 last;
        public CanvasDrag(EncounterTrajectoryCanvas canvas) { this.canvas = canvas; }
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
            if (e.button != 0 && e.button != 2) return;
            target.Focus(); last = e.localPosition;
            panDrag = e.button == 2 || e.altKey;
            if (!panDrag)
            {
                float distance = 14f; int hit = -1;
                for (int i = 0; i < canvas.kinds.Count; i++)
                {
                    float d = Vector2.Distance(last, canvas.ToCanvas(canvas.HandlePosition(canvas.kinds[i])));
                    if (d < distance) { distance = d; hit = i; }
                }
                if (hit < 0) return;
                canvas.BeginEdit(canvas.kinds[hit], canvas.ToViewport(last));
            }
            active = true; target.CapturePointer(e.pointerId); e.StopPropagation();
        }
        void Move(PointerMoveEvent e)
        {
            if (!active) return;
            Vector2 point = e.localPosition;
            if (panDrag) { canvas.pan += point - last; canvas.UpdateLabels(); canvas.MarkDirtyRepaint(); }
            else canvas.MoveEdit(canvas.ToViewport(point), e.shiftKey);
            last = point; e.StopPropagation();
        }
        void Up(PointerUpEvent e)
        {
            if (!active || (e.button != 0 && e.button != 2)) return;
            active = false; target.ReleasePointer(e.pointerId); canvas.EndEdit(); e.StopPropagation();
        }
        void Lost(PointerCaptureOutEvent e) { active = false; canvas.EndEdit(); }
    }
}
