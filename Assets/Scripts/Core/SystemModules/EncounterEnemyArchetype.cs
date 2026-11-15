using UnityEngine;

namespace Core.SystemModules
{
    [CreateAssetMenu(menuName = "ShootStar/Encounters/Enemy Archetype")]
    public sealed class EncounterEnemyArchetype : ScriptableObject
    {
        public GameObject prefab;
        public EncounterMovement movement;
        public EncounterAttackPattern attack;
        [Min(0.01f)] public float healthMultiplier = 1f;
        [Min(0.01f)] public float damageMultiplier = 1f;
    }
}
