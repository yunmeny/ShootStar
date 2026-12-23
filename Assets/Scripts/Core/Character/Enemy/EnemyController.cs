using System.Collections;
using Core.SystemModules;
using UnityEngine;

public class EnemyController : MonoBehaviour
{
    protected float paddingX;
    protected float paddingY;
    
    [Header("--------攻击--------")]
    [SerializeField] protected GameObject[] projectiles;
    [SerializeField] protected AudioData[] projectileLunchSFX;
    [SerializeField] protected Transform muzzle;
    [SerializeField] protected ParticleSystem fireVfx;
    
    private AuthoredEncounterSpawn authoredSpawn;
    private IEncounterRuntime authoredRuntime;
    private float authoredStartedAt;

    public void ConfigureAuthoredEncounter(AuthoredEncounterSpawn spawn, IEncounterRuntime runtime)
    {
        authoredSpawn = spawn;
        authoredRuntime = runtime;
        authoredStartedAt = runtime.EncounterElapsed;
        GetComponent<Enemy>().ConfigureEncounterHealth(spawn.HealthMultiplier);
    }
    protected virtual void Awake()
    {
        var modelExtents = transform.GetChild(0).GetComponentInChildren<Renderer>(true).bounds.extents;
        paddingX = modelExtents.x;
        paddingY = modelExtents.y;
    }
    
    protected virtual void OnEnable() 
    {
        if (authoredSpawn != null)
        {
            StartCoroutine(AuthoredEncounterCoroutine());
            return;
        }
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        authoredSpawn = null;
        authoredRuntime = null;
        if (fireVfx) fireVfx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        transform.rotation = Quaternion.identity;
    }

    private IEnumerator AuthoredEncounterCoroutine()
    {
        var spawn = authoredSpawn;
        var runtime = authoredRuntime;
        var attack = new EncounterAttackContext(muzzle, projectiles, spawn.DamageMultiplier, runtime);
        float nextShot = spawn.FirstShotAge;
        while (gameObject.activeSelf && GameManager.GameState != GameState.GameOver)
        {
            float age = runtime.EncounterElapsed - authoredStartedAt;
            var position = spawn.PositionAtAge(age);
            var view = Viewport.Instance;
            transform.SetPositionAndRotation(new Vector3(
                Mathf.LerpUnclamped(view.MinX, view.MaxX, position.x),
                Mathf.LerpUnclamped(view.MinY, view.MaxY, position.y)), Quaternion.identity);
            if (GameManager.GameState != GameState.Play) { yield return null; continue; }
            if (age >= spawn.Lifetime)
            {
                runtime.RemoveEscapedEnemy(gameObject);
                gameObject.SetActive(false);
                yield break;
            }
            if (spawn.CanFireAtAge(age) && age >= nextShot && position.x >= 0f && position.x <= 1f && position.y >= 0f && position.y <= 1f)
            {
                attack.Age = age;
                bool fired = spawn.Attack ? spawn.Attack.TryFire(attack) : attack.TryVolley(projectiles);
                if (fired)
                {
                    attack.VolleyIndex++;
                    if (fireVfx) fireVfx.Play();
                    AudioManager.Instance.PlayRanSfx(projectileLunchSFX);
                    nextShot = age + spawn.FireInterval;
                }
                // A denied budget retries next frame, without accumulating missed volleys.
            }
            yield return null;
        }
    }

}
