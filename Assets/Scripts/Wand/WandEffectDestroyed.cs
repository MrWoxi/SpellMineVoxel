using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class WandEffectDestroyed : WandEffect
{
    [SerializeField] GameObject fireBallPrefab;
    [SerializeField] float forwardOffset = 1f;

    [Header("Stone Shot")]
    [SerializeField] private RockBall rockBallPrefab;
    [SerializeField, Min(0f)] private float rockManaCostMultiplier = 0.25f;
    [SerializeField, Min(1f)] private float rockAimDistance = 100f;

    readonly List<FireBallEffect> activeFireBalls = new List<FireBallEffect>();
    bool castingRock;
    int paidShotsSinceNova;
    int novaLife;
    const float BurstDelay = 0.2f;
    const float EchoDelay = 0.3f;

    public override bool CanPrepareLeft()
    {
        return TryGetReadyProjectile(out _);
    }

    bool TryGetReadyProjectile(out FireBallData prefabData)
    {
        prefabData = null;
        return isActiveAndEnabled && playerStats != null && playerStats.isActiveAndEnabled && playerStats.Hp > 0f && mainCamera != null && muzzle != null
            && IsPositiveFinite(playerStats.SpeedAttackInSecond) && IsPositiveFinite(playerStats.SpeedBulletInSecond)
            && IsPositiveFinite(playerStats.RadiusAttack) && float.IsFinite(forwardOffset)
            && fireBallPrefab != null && fireBallPrefab.activeSelf && fireBallPrefab.TryGetComponent(out prefabData)
            && playerStats.CanSpendMana(prefabData.Cost);
    }

    static bool IsPositiveFinite(float value) => value > 0f && float.IsFinite(value);

    public override void EffectLeft() => TryEffectLeft();

    public override bool TryEffectLeft()
    {
        if (Time.timeAsDouble < NextLeftShotTime || !TryGetReadyProjectile(out var prefabData)
            || !fireBallPrefab.TryGetComponent<Rigidbody>(out var prefabBody) || prefabBody.isKinematic
            || !fireBallPrefab.TryGetComponent<FireBallEffect>(out var prefabEffect) || !prefabEffect.enabled
            || !fireBallPrefab.TryGetComponent<SphereCollider>(out var prefabCollider)
            || !fireBallPrefab.TryGetComponent<ExplosionDestroyed>(out _)
            || !fireBallPrefab.TryGetComponent<ExplosionParticles>(out var particles)
            || particles.ParticleFirePrefab == null || particles.ParticleSmokePrefab == null
            || particles.SoundPrefab == null || !particles.SoundPrefab.TryGetComponent<AudioSource>(out _))
            return false;

        // ManaUpdate listeners can synchronously call back into the wand.
        NextLeftShotTime = Time.timeAsDouble + LeftShotInterval;
        int castingLife = playerStats.LifeVersion;
        if (!playerStats.TrySpendMana(prefabData.Cost))
        {
            NextLeftShotTime = Time.timeAsDouble;
            return false;
        }
        if (!SameLife(castingLife)) return true;

        int nova = playerStats.AstralRank("nova");
        float radius = playerStats.RadiusAttack;
        if (novaLife != castingLife)
        {
            novaLife = castingLife;
            paidShotsSinceNova = 0;
        }
        if (nova > 0 && ++paidShotsSinceNova >= 12 - 2 * nova)
        {
            paidShotsSinceNova = 0;
            radius += 5f;
        }

        float speed = playerStats.SpeedBulletInSecond;
        int acceleration = playerStats.AstralRank("acceleration");
        float accelerationStep = acceleration > 0 ? 25f - 5f * acceleration : 0f;
        int echoes = playerStats.AstralRank("echo");
        int shards = 2 * playerStats.AstralRank("cluster");
        int bounces = playerStats.AstralRank("ricochet");
        int pairs = playerStats.AstralRank("multi");
        int bursts = playerStats.AstralRank("burst");
        float projectileRadius = GetProjectileRadius(prefabCollider);
        int impactMask = prefabEffect.ImpactMask;
        Action<Vector3, Vector3, float> firstImpact = null;
        if (echoes > 0 || shards > 0)
        {
            firstImpact = (point, normal, blastRadius) =>
            {
                if (this == null || !gameObject.activeInHierarchy || !SameLife(castingLife)) return;
                if (shards > 0) SpawnShards(prefabData, point, normal, blastRadius, speed, projectileRadius, shards);
                if (echoes > 0) StartCoroutine(RepeatExplosion(prefabData, point, normal, blastRadius, echoes, castingLife));
            };
        }

        LaunchAimed(prefabData, projectileRadius, impactMask, radius, speed, accelerationStep, bounces, 0f, firstImpact);
        for (int pair = 1; pair <= pairs; pair++)
        {
            if (!SameLife(castingLife)) break;
            LaunchAimed(prefabData, projectileRadius, impactMask, radius, speed, accelerationStep, 0, -6f * pair);
            if (!SameLife(castingLife)) break;
            LaunchAimed(prefabData, projectileRadius, impactMask, radius, speed, accelerationStep, 0, 6f * pair);
        }
        if (bursts > 0 && SameLife(castingLife))
            StartCoroutine(FireBurst(prefabData, projectileRadius, impactMask, playerStats.RadiusAttack, speed, bursts, castingLife));
        return true;
    }

    private bool SameLife(int castingLife) =>
        playerStats != null && playerStats.isActiveAndEnabled && playerStats.Hp > 0f && playerStats.LifeVersion == castingLife;

    private void LaunchAimed(FireBallData prefabData, float projectileRadius, int impactMask, float radius,
        float speed, float accelerationStep, int bounces, float yaw, Action<Vector3, Vector3, float> firstImpact = null)
    {
        Ray ray = mainCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f));
        if (yaw != 0f) ray.direction = Quaternion.AngleAxis(yaw, mainCamera.transform.up) * ray.direction;
        bool aimHit = Physics.Raycast(ray, out RaycastHit hit, 100f, impactMask, QueryTriggerInteraction.Ignore);
        Vector3 aimPoint = aimHit ? hit.point : ray.GetPoint(100f);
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

        var effect = SpawnProjectile(prefabData, spawnPosition, direction, radius, speed, accelerationStep, bounces, firstImpact);
        if (burstOnLaunch)
            effect.HitSurface(launchHit.point, launchHit.normal);
    }

    private FireBallEffect SpawnProjectile(FireBallData prefabData, Vector3 position, Vector3 direction, float radius,
        float speed, float accelerationStep = 0f, int bounces = 0, Action<Vector3, Vector3, float> firstImpact = null,
        float scale = 1f)
    {
        FireBallData data = Instantiate(prefabData, position, Quaternion.LookRotation(direction));
        data.transform.localScale *= scale;
        data.Radius = radius;
        data.Speed = speed;
        data.GetComponent<ExplosionDestroyed>().SetCaster(playerStats);
        var effect = data.GetComponent<FireBallEffect>();
        var projectile = data.GetComponent<SphereCollider>();
        foreach (Collider ownCollider in playerStats.GetComponentsInChildren<Collider>())
            Physics.IgnoreCollision(projectile, ownCollider);

        Vector3 velocity = direction * speed;
        data.GetComponent<Rigidbody>().linearVelocity = velocity;
        effect.ConfigureAstral(accelerationStep, bounces, velocity, playerStats, firstImpact);

        activeFireBalls.RemoveAll(ball => ball == null);
        // The extra shots share a muzzle and must not knock each other off course.
        foreach (var other in activeFireBalls)
        {
            if (other.TryGetComponent(out SphereCollider otherCollider) && otherCollider.enabled)
                Physics.IgnoreCollision(projectile, otherCollider);
        }
        activeFireBalls.Add(effect);
        return effect;
    }

    private IEnumerator FireBurst(FireBallData prefabData, float projectileRadius, int impactMask,
        float radius, float speed, int count, int castingLife)
    {
        var delay = new WaitForSeconds(BurstDelay);
        for (int i = 0; i < count; i++)
        {
            yield return delay;
            if (!SameLife(castingLife) || muzzle == null || mainCamera == null)
                yield break;
            LaunchAimed(prefabData, projectileRadius, impactMask, radius, speed, 0f, 0, 0f);
        }
    }

    private IEnumerator RepeatExplosion(FireBallData prefabData, Vector3 point, Vector3 normal, float radius,
        int count, int castingLife)
    {
        var delay = new WaitForSeconds(EchoDelay);
        for (int i = 1; i <= count; i++)
        {
            yield return delay;
            if (!SameLife(castingLife)) yield break;

            var center = point - normal * (3f * i);
            // Instantiate only for the existing damage/terrain/particles path; never launch a live echo projectile.
            var data = Instantiate(prefabData, center, Quaternion.identity);
            data.Radius = radius;
            data.GetComponent<ExplosionDestroyed>().SetCaster(playerStats);
            data.GetComponent<FireBallEffect>().ExplodeAndDestroy(center, true);
        }
    }

    private void SpawnShards(FireBallData prefabData, Vector3 point, Vector3 normal, float radius, float speed,
        float projectileRadius, int count)
    {
        Vector3 tangent = Vector3.Cross(normal, Mathf.Abs(normal.y) > 0.9f ? Vector3.forward : Vector3.up).normalized;
        Vector3 origin = point + normal * (projectileRadius * 0.5f + FireBallEffect.ContactOffset);
        for (int i = 0; i < count; i++)
        {
            Vector3 around = Quaternion.AngleAxis(360f * i / count, normal) * tangent;
            Vector3 direction = (normal + 1.25f * around).normalized;
            SpawnProjectile(prefabData, origin, direction, Mathf.Max(1f, 0.45f * radius), 0.65f * speed, scale: 0.5f)
                .Lifetime = 1.25f;
        }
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

    public override bool CanPrepareRight() => TryGetRockManaCost(out _);

    private bool TryGetRockManaCost(out float manaCost)
    {
        manaCost = 0f;
        if (!isActiveAndEnabled || castingRock || playerStats == null || !playerStats.isActiveAndEnabled || playerStats.Hp <= 0f
            || mainCamera == null || muzzle == null || !IsPositiveFinite(rockAimDistance) || !float.IsFinite(forwardOffset)
            || rockBallPrefab == null || !rockBallPrefab.CanLaunch
            || fireBallPrefab == null || !fireBallPrefab.TryGetComponent(out FireBallData fireBallData)
            || !float.IsFinite(fireBallData.Cost) || fireBallData.Cost < 0f
            || !float.IsFinite(rockManaCostMultiplier) || rockManaCostMultiplier < 0f)
            return false;

        manaCost = fireBallData.Cost * rockManaCostMultiplier;
        return playerStats.CanSpendMana(manaCost);
    }

    public override void EffectRight() => TryEffectRight();

    public override bool TryEffectRight()
    {
        if (Time.timeAsDouble < NextRightShotTime || !TryGetRockManaCost(out float manaCost)) return false;

        int castingLife = playerStats.LifeVersion;
        NextRightShotTime = Time.timeAsDouble + RightShotInterval;
        castingRock = true;
        try
        {
            if (!playerStats.TrySpendMana(manaCost))
            {
                NextRightShotTime = Time.timeAsDouble;
                return false;
            }
            if (isActiveAndEnabled && SameLife(castingLife) && mainCamera != null && muzzle != null)
                LaunchRock();
            return true;
        }
        finally
        {
            castingRock = false;
        }
    }

    private void LaunchRock()
    {
        Ray ray = mainCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f));
        int impactMask = rockBallPrefab.ImpactMask;
        float projectileRadius = rockBallPrefab.WorldRadius;
        bool aimHit = Physics.Raycast(ray, out RaycastHit target, rockAimDistance, impactMask, QueryTriggerInteraction.Ignore);
        Vector3 aimPoint = aimHit ? target.point : ray.GetPoint(rockAimDistance);
        Vector3 launchOffset = muzzle.forward * forwardOffset;
        Vector3 spawnPosition = muzzle.position + launchOffset;
        Vector3 direction = (aimPoint - spawnPosition).normalized;
        if (Vector3.Dot(direction, ray.direction) <= 0f)
            direction = ray.direction;

        RockBall rock = Instantiate(rockBallPrefab, spawnPosition, Quaternion.LookRotation(direction));
        if (rock.TryHitOverlap(muzzle.position)) return;
        if (TryGetMuzzleImpact(launchOffset, projectileRadius, impactMask, out RaycastHit muzzleHit))
            rock.Hit(muzzleHit.collider, muzzleHit.point);
        else if (aimHit && Vector3.Dot(aimPoint - spawnPosition, ray.direction) <= projectileRadius)
            rock.Hit(target.collider, target.point);
        else
            rock.Launch(direction);
    }
}
