using UnityEngine;

namespace Core.SystemModules
{
    // Strategies are shared, stateless assets. All per-enemy progress lives in the context.
    public abstract class EncounterMovement : ScriptableObject
    {
        public abstract Vector2 Sample(float progress);
    }
}
