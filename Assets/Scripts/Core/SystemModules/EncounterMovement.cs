using System.Collections.Generic;
using UnityEngine;

namespace Core.SystemModules
{
    public enum EncounterMovementPhase { Transit, Entry, Residence, Exit, Complete }

    public readonly struct EncounterMovementContext
    {
        public readonly float Age, TravelDuration, Speed;
        public readonly int Seed;
        public readonly Vector2 Offset;
        public EncounterMovementContext(float age, float travelDuration, float speed, int seed, Vector2 offset)
        { Age = age; TravelDuration = travelDuration; Speed = speed; Seed = seed; Offset = offset; }
    }

    // Strategies are shared and stateless. Time, formation offset and random identity belong to each spawn.
    public abstract class EncounterMovement : ScriptableObject
    {
        public abstract Vector2 Sample(float progress);
        public virtual float GetDuration(float travelDuration, float speed) => travelDuration / speed;
        public virtual Vector2 Sample(EncounterMovementContext context) =>
            Sample(Mathf.Clamp01(context.Age / GetDuration(context.TravelDuration, context.Speed))) + context.Offset;
        public virtual float RemapAge(EncounterMovementContext context, SampledEncounterSpeed curve)
        {
            float duration = GetDuration(context.TravelDuration, context.Speed);
            return curve.Remap(context.Age / duration) * duration;
        }
        public virtual EncounterMovementPhase PhaseAtAge(EncounterMovementContext context) =>
            context.Age >= GetDuration(context.TravelDuration, context.Speed) ? EncounterMovementPhase.Complete : EncounterMovementPhase.Transit;
        public virtual float GetFirstShotAge(EncounterMovementContext context, float delay) => delay;
        public virtual IEnumerable<string> Validate() { yield break; }
    }
}
