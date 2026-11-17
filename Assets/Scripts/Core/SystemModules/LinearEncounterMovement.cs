using UnityEngine;

namespace Core.SystemModules
{
    [CreateAssetMenu(menuName = "ShootStar/Encounters/Movement/Linear Pass")]
    public class LinearEncounterMovement : EncounterMovement
    {
        public Vector2 start = new Vector2(1.2f, 0.7f);
        public Vector2 end = new Vector2(-0.2f, 0.7f);
        public override Vector2 Sample(float progress) => Vector2.LerpUnclamped(start, end, progress);
    }
}
