using System.Collections.Generic;
using UnityEngine;

public class WandEffectDestroyed : WandEffect
{
    [SerializeField] GameObject fireBallPrefab;
    [SerializeField] float forwardOffset = 1f;
    [SerializeField] PlayerStats playerStats;

    readonly List<FireBallEffect> activeFireBalls = new List<FireBallEffect>();
    double nextShotTime;

    protected override void Awake()
    {
        base.Awake();
        if (playerStats == null)
            playerStats = GetComponentInParent<PlayerStats>();
    }

    public override bool CanUseLeft()
    {
        return TryGetReadyProjectile(out _);
    }

    bool TryGetReadyProjectile(out FireBallData prefabData)
    {
        prefabData = null;
        return Time.timeAsDouble >= nextShotTime && playerStats != null && playerStats.Hp > 0f && mainCamera != null && muzzle != null
            && IsPositiveFinite(playerStats.SpeedAttackInSecond) && IsPositiveFinite(playerStats.SpeedBulletInSecond)
            && IsPositiveFinite(playerStats.RadiusAttack) && float.IsFinite(forwardOffset)
            && fireBallPrefab != null && fireBallPrefab.activeSelf && fireBallPrefab.TryGetComponent(out prefabData)
            && playerStats.CanSpendMana(prefabData.Cost);
    }

    static bool IsPositiveFinite(float value) => value > 0f && float.IsFinite(value);

    public override void EffectLeft() => TryEffectLeft();

    public override bool TryEffectLeft()
    {
        if (!TryGetReadyProjectile(out var prefabData)
            || !fireBallPrefab.TryGetComponent<Rigidbody>(out var prefabBody) || prefabBody.isKinematic
            || !fireBallPrefab.TryGetComponent<FireBallEffect>(out var prefabEffect) || !prefabEffect.enabled
            || !fireBallPrefab.TryGetComponent<ExplosionDestroyed>(out _)
            || !fireBallPrefab.TryGetComponent<ExplosionParticles>(out var particles)
            || particles.ParticleFirePrefab == null || particles.ParticleSmokePrefab == null
            || particles.SoundPrefab == null || !particles.SoundPrefab.TryGetComponent<AudioSource>(out _))
            return false;

        Ray ray = mainCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f));
        Vector3 aimPoint = Physics.Raycast(ray, out RaycastHit hit, 100f) ? hit.point : ray.GetPoint(100f);
        Vector3 spawnPosition = muzzle.position + muzzle.forward * forwardOffset;
        Vector3 direction = (aimPoint - spawnPosition).normalized;
        if (Vector3.Dot(direction, ray.direction) <= 0f)
            direction = ray.direction;

        FireBallData data = Instantiate(prefabData, spawnPosition, Quaternion.LookRotation(direction));
        data.Radius = playerStats.RadiusAttack;
        data.Speed = playerStats.SpeedBulletInSecond;
        var fireball = data.GetComponent<FireBallEffect>();
        bool hitAtLaunch = fireball.TryGetLaunchImpact(mainCamera.transform.position, out var launchHit);

        // ManaUpdate listeners can synchronously call back into the wand.
        nextShotTime = Time.timeAsDouble + 1.0 / playerStats.SpeedAttackInSecond;
        if (!playerStats.TrySpendMana(prefabData.Cost))
        {
            nextShotTime = Time.timeAsDouble;
            data.gameObject.SetActive(false);
            Destroy(data.gameObject);
            return false;
        }

        activeFireBalls.RemoveAll(ball => ball == null);
        if (hitAtLaunch)
        {
            fireball.ExplodeAndDestroy(launchHit.point, true);
        }
        else
        {
            data.GetComponent<Rigidbody>().linearVelocity = direction * data.Speed;
            activeFireBalls.Add(fireball);
        }
        return true;
    }

    public override void EffectRight()
    {
        for (int i = 0; i < activeFireBalls.Count; i++)
        {
            if (activeFireBalls[i] != null)
                activeFireBalls[i].ExplodeAndDestroy(activeFireBalls[i].transform.position, false);
        }
        activeFireBalls.Clear();
    }
}
