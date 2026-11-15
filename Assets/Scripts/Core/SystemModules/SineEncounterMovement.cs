using UnityEngine;

namespace Core.SystemModules
{
    [CreateAssetMenu(menuName = "ShootStar/Encounters/Movement/Sine Pass")]
    public class SineEncounterMovement : LinearEncounterMovement
    {
        [Range(0f, 0.5f)] public float amplitude = 0.12f;
        [Min(0f)] public float cycles = 1f;
        public override Vector2 Sample(float progress) => base.Sample(progress) +
            Vector2.up * (Mathf.Sin(progress * cycles * Mathf.PI * 2f) * amplitude);
    }
}
