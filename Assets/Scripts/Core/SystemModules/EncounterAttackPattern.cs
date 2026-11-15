using System.Collections.Generic;
using UnityEngine;

namespace Core.SystemModules
{
    public interface IEncounterRuntime
    {
        float EncounterElapsed { get; }
        bool TryEncounterVolley(int projectileCount);
        void TrackEncounterProjectile(GameObject projectile);
        void RemoveEscapedEnemy(GameObject enemy);
    }

    public sealed class EncounterAttackContext
    {
        public readonly Transform Muzzle;
        public readonly GameObject[] NativeProjectiles;
        public readonly float DamageMultiplier;
        public IEncounterRuntime Runtime => runtime;
        public float Age { get; internal set; }
        public int VolleyIndex { get; internal set; }
        readonly IEncounterRuntime runtime;

        public EncounterAttackContext(Transform muzzle, GameObject[] nativeProjectiles,
            float damageMultiplier, IEncounterRuntime runtime)
        {
            Muzzle = muzzle;
            NativeProjectiles = nativeProjectiles;
            DamageMultiplier = damageMultiplier;
            this.runtime = runtime;
        }

        public bool TryVolley(IReadOnlyList<GameObject> prefabs, float spread = 0f, bool aimAtPlayer = false)
        {
            if (prefabs == null || prefabs.Count == 0 || !Muzzle) return false;
            int count = 0;
            foreach (var prefab in prefabs) if (prefab) count++;
            if (count == 0 || !runtime.TryEncounterVolley(count)) return false;
            float angle = 0f;
            var player = aimAtPlayer ? GameObject.FindGameObjectWithTag("Player") : null;
            if (player)
            {
                var direction = player.transform.position - Muzzle.position;
                angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 180f;
            }
            int index = 0;
            foreach (var prefab in prefabs)
            {
                if (!prefab) continue;
                float offset = count <= 1 ? 0f : Mathf.Lerp(-spread / 2f, spread / 2f, (float)index / (count - 1));
                var shot = PoolManger.Release(prefab, Muzzle.position, Quaternion.Euler(0f, 0f, angle + offset), instance =>
                {
                    if (instance.TryGetComponent<Projectile>(out var projectile))
                        projectile.ConfigureEncounterDamage(DamageMultiplier);
                });
                runtime.TrackEncounterProjectile(shot);
                index++;
            }
            return true;
        }
    }

    public abstract class EncounterAttackPattern : ScriptableObject
    {
        public abstract bool TryFire(EncounterAttackContext context);
        public virtual IEnumerable<string> Validate() { yield break; }
    }
}
