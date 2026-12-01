using System.Collections.Generic;
using UnityEngine;

namespace Core.SystemModules
{
    public enum ResidentExitDirection
    {
        [InspectorName("向前穿场（左侧）")] Forward,
        [InspectorName("向上退场")] Up,
        [InspectorName("向下退场")] Down,
        [InspectorName("向后退场（右侧）")] Backward
    }

    [CreateAssetMenu(menuName = "ShootStar/Encounters/Movement/Resident Patrol")]
    public sealed class ResidentEncounterMovement : EncounterMovement
    {
        [Header("入场与驻留")]
        public Vector2 start = new Vector2(1.2f, 0.6f);
        [Tooltip("视口中的驻留范围，左下为 (0,0)、右上为 (1,1)，会叠加敌人组编队偏移。")]
        public Rect patrolArea = new Rect(0.5f, 0.25f, 0.35f, 0.5f);
        [Range(0.05f, 0.95f), Tooltip("敌人组 lifetime 为入场与退场的合计移动时间，此比例分给入场。")]
        public float entryFraction = 0.4f;
        [Min(0.1f), Tooltip("驻留秒数，额外加到移动时间上，不随无尽移速倍率缩短。")]
        public float residenceDuration = 8f;
        [Min(0.1f), Tooltip("基础游荡换点间隔（秒），随无尽移速加快；目标点按种子逐架确定。")]
        public float wanderInterval = 1.5f;
        [Header("退场")]
        public ResidentExitDirection exitDirection;
        [Range(0.05f, 1f)] public float exitMargin = 0.2f;

        public override float GetDuration(float travelDuration, float speed) => travelDuration / speed + residenceDuration;
        public float EntryDuration(EncounterMovementContext context) => context.TravelDuration / context.Speed * entryFraction;
        public float DepartureAge(EncounterMovementContext context) => EntryDuration(context) + residenceDuration;
        public Rect PatrolBounds(Vector2 offset) => new Rect(patrolArea.position + offset, patrolArea.size);

        public override EncounterMovementPhase PhaseAtAge(EncounterMovementContext context)
        {
            if (context.Age < EntryDuration(context)) return EncounterMovementPhase.Entry;
            if (context.Age < DepartureAge(context)) return EncounterMovementPhase.Residence;
            return context.Age < GetDuration(context.TravelDuration, context.Speed) ? EncounterMovementPhase.Exit : EncounterMovementPhase.Complete;
        }

        public override float RemapAge(EncounterMovementContext context, SampledEncounterSpeed curve)
        {
            float entry = EntryDuration(context), departure = DepartureAge(context);
            if (context.Age < entry) return curve.Remap(context.Age / entry) * entry;
            if (context.Age < departure) return entry + curve.Remap((context.Age - entry) / residenceDuration) * residenceDuration;
            float exit = context.TravelDuration / context.Speed * (1f - entryFraction);
            return departure + curve.Remap((context.Age - departure) / exit) * exit;
        }

        public override float GetFirstShotAge(EncounterMovementContext context, float delay) => EntryDuration(context) + delay;

        public override Vector2 Sample(float progress) => Sample(new EncounterMovementContext(
            Mathf.Clamp01(progress) * GetDuration(1f, 1f), 1f, 1f, 0, Vector2.zero));

        public override Vector2 Sample(EncounterMovementContext context)
        {
            float entry = EntryDuration(context);
            float departure = entry + residenceDuration;
            if (context.Age < entry)
                return Vector2.LerpUnclamped(start + context.Offset, Waypoint(context, 0), Smooth(context.Age / entry));
            if (context.Age < departure) return Wander(context, context.Age - entry);
            var origin = Wander(context, residenceDuration);
            var destination = origin;
            switch (exitDirection)
            {
                case ResidentExitDirection.Forward: destination.x = -exitMargin; break;
                case ResidentExitDirection.Backward: destination.x = 1f + exitMargin; break;
                case ResidentExitDirection.Up: destination.y = 1f + exitMargin; break;
                case ResidentExitDirection.Down: destination.y = -exitMargin; break;
            }
            float duration = context.TravelDuration / context.Speed * (1f - entryFraction);
            return Vector2.LerpUnclamped(origin, destination, Smooth((context.Age - departure) / duration));
        }

        Vector2 Wander(EncounterMovementContext context, float age)
        {
            float leg = age / (wanderInterval / context.Speed);
            int index = Mathf.FloorToInt(leg);
            return Vector2.LerpUnclamped(Waypoint(context, index), Waypoint(context, index + 1), Smooth(leg - index));
        }

        Vector2 Waypoint(EncounterMovementContext context, int index)
        {
            uint value = unchecked((uint)context.Seed + (uint)index * 0x9e3779b9u);
            return new Vector2(patrolArea.xMin + patrolArea.width * Unit(value ^ 0x68bc21ebu),
                patrolArea.yMin + patrolArea.height * Unit(value ^ 0x02e5be93u)) + context.Offset;
        }

        static float Unit(uint value)
        {
            value ^= value >> 16; value = unchecked(value * 0x7feb352du); value ^= value >> 15; value = unchecked(value * 0x846ca68bu); value ^= value >> 16;
            return (value & 0x00ffffffu) / 16777216f;
        }
        static float Smooth(float value) { float t = Mathf.Clamp01(value); return t * t * (3f - 2f * t); }

        public override IEnumerable<string> Validate()
        {
            if (!Finite(start.x) || !Finite(start.y)) yield return "驻留策略入场坐标无效。";
            if (!Finite(patrolArea.x) || !Finite(patrolArea.y) || !Finite(patrolArea.width) || !Finite(patrolArea.height) ||
                patrolArea.width <= 0f || patrolArea.height <= 0f || patrolArea.xMin < 0f || patrolArea.yMin < 0f || patrolArea.xMax > 1f || patrolArea.yMax > 1f)
                yield return "驻留范围需为视口内的有效矩形。";
            if (!Finite(entryFraction) || entryFraction < 0.05f || entryFraction > 0.95f ||
                !EncounterDefinition.Valid(residenceDuration, 0.1f) || !EncounterDefinition.Valid(wanderInterval, 0.1f) ||
                !Finite(exitMargin) || exitMargin < 0.05f || exitMargin > 1f || (int)exitDirection < 0 || (int)exitDirection > 3)
                yield return "驻留时长、入场比例、游荡间隔或退场配置无效。";
        }
        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
