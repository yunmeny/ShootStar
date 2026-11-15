using System.Collections.Generic;
using UnityEngine;

namespace Core.SystemModules
{
    [CreateAssetMenu(menuName = "ShootStar/Encounters/Attack/Projectile Volley")]
    public class VolleyEncounterAttack : EncounterAttackPattern
    {
        [Tooltip("为空时使用敌人预制体自带的弹丸。弹丸自身决定直射、追踪等飞行方式。")]
        public GameObject[] projectiles = new GameObject[0];
        [Range(0f, 180f)] public float spread;
        public bool aimAtPlayer;

        public override bool TryFire(EncounterAttackContext context) =>
            context.TryVolley(projectiles.Length == 0 ? context.NativeProjectiles : projectiles, spread, aimAtPlayer);

        public override IEnumerable<string> Validate()
        {
            foreach (var prefab in projectiles)
                if (!prefab || !prefab.GetComponent<Projectile>())
                    yield return name + "：弹丸必须引用含 Projectile 组件的预制体。";
        }
    }
}
