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
            || !fireBallPrefab.TryGetComponent<SphereCollider>(out var prefabCollider)
            || !fireBallPrefab.TryGetComponent<ExplosionDestroyed>(out _)
            || !fireBallPrefab.TryGetComponent<ExplosionParticles>(out var particles)
            || particles.ParticleFirePrefab == null || particles.ParticleSmokePrefab == null
            || particles.SoundPrefab == null || !particles.SoundPrefab.TryGetComponent<AudioSource>(out _))
            return false;

        Ray ray = mainCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f));
        int impactMask = prefabEffect.ImpactMask;
        bool aimHit = Physics.Raycast(ray, out RaycastHit hit, 100f, impactMask, QueryTriggerInteraction.Ignore);
        Vector3 aimPoint = aimHit ? hit.point : ray.GetPoint(100f);
        float projectileRadius = GetProjectileRadius(prefabCollider);
        Vector3 launchOffset = muzzle.forward * forwardOffset;
        Vector3 spawnPosition = muzzle.position + launchOffset;
        // At point-blank range the offset muzzle may already be past the aimed surface.
        var launchHit = hit;
        bool burstOnLaunch = (aimHit && Vector3.Dot(aimPoint - spawnPosition, ray.direction) <= projectileRadius)
            || TryGetMuzzleImpact(launchOffset, projectileRadius, impactMask, out launchHit);
        if (burstOnLaunch)
            spawnPosition = launchHit.point + launchHit.normal * FireBallEffect.ContactOffset;

        Vector3 direction = (aimPoint - spawnPosition).normalized;
        if (Vector3.Dot(direction, ray.direction) <= 0f)
            direction = ray.direction;

        FireBallData data = Instantiate(prefabData, spawnPosition, Quaternion.LookRotation(direction));
        var effect = data.GetComponent<FireBallEffect>();
        data.Radius = playerStats.RadiusAttack;
        data.Speed = playerStats.SpeedBulletInSecond;
        data.GetComponent<ExplosionDestroyed>().SetCaster(playerStats);
        if (!burstOnLaunch)
        {
            Collider projectile = data.GetComponent<SphereCollider>();
            foreach (Collider ownCollider in playerStats.GetComponentsInChildren<Collider>())
                Physics.IgnoreCollision(projectile, ownCollider);
            data.GetComponent<Rigidbody>().linearVelocity = direction * data.Speed;
        }

        // ManaUpdate listeners can synchronously call back into the wand.
        nextShotTime = Time.timeAsDouble + 1.0 / playerStats.SpeedAttackInSecond;
        if (!playerStats.TrySpendMana(prefabData.Cost))
        {
            nextShotTime = Time.timeAsDouble;
            data.gameObject.SetActive(false);
            Destroy(data.gameObject);
            return false;
        }

        if (burstOnLaunch)
        {
            effect.ExplodeAndDestroy(spawnPosition, true);
            return true;
        }

        activeFireBalls.RemoveAll(ball => ball == null);
        activeFireBalls.Add(effect);
        return true;
    }

    private bool TryGetMuzzleImpact(Vector3 launchOffset, float radius, int mask, out RaycastHit hit)
    {
        hit = default;
        float distance = launchOffset.magnitude;
        if (distance <= 0f) return false;
        Vector3 direction = launchOffset / distance;
        return Physics.SphereCast(muzzle.position, radius, direction, out hit, distance, mask, QueryTriggerInteraction.Ignore)
            || Physics.Raycast(muzzle.position, direction, out hit, distance, mask, QueryTriggerInteraction.Ignore);
    }

    private static float GetProjectileRadius(SphereCollider collider)
    {
        Vector3 scale = collider.transform.lossyScale;
        return collider.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Max(Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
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
