using System;
using System.Collections.Generic;
using SpellMineVoxel.Enemies;
using UnityEngine;

public class DestructionExplosion : Explosion
{
    [SerializeField, Min(0f)] private float maximumSelfDamage = 20f;
    [SerializeField] private LayerMask selfDamageCover = 1;

    private readonly HashSet<EnemyHealth> damaged = new();
    private PlayerStats caster;
    private PlayerCombatTarget casterTarget;
    private bool exploded;

    protected override void Awake()
    {
        base.Awake();
        SetCaster(PlayerStats.MainPlayerStats);
    }

    internal void SetCaster(PlayerStats player)
    {
        caster = player;
        casterTarget = player != null ? player.GetComponent<PlayerCombatTarget>() : null;
    }

    public override void Explode() => Explode(transform.position);

    // A ricochet uses the same effects and caster, but each impact is a separate blast.
    internal override bool TryExplodeForRicochet(Vector3 point)
    {
        Explode(point);
        exploded = false;
        return true;
    }

    public override void Explode(Vector3 point)
    {
        if (exploded || ExpeditionFinale.Won) return;
        exploded = true;

        float radius = data.Radius;
        if (!float.IsFinite(radius) || radius <= 0f) return;
        if (casterTarget != null && caster != null)
        {
            casterTarget.NotifyBlast(point, radius);
            DamageCaster(point, radius);
        }
        if (ExpeditionFinale.TryBreak(caster, point, radius)) return;
        ChunkManager chunks = MainChunkManager != null ? MainChunkManager : ChunkManager.Main;
        if (chunks != null) DestroyTerrain(chunks, radius, point);

        damaged.Clear();
        int floor = caster != null ? CaveSpawn.Floor(caster.transform.position) : 0;
        float attackPower = 1f + 0.25f * Mathf.Clamp(floor - 1, 0, 4);
        var damage = new DamageInfo(attackPower, Faction.Player, point);
        foreach (Collider col in Physics.OverlapSphere(point, radius, Physics.AllLayers, QueryTriggerInteraction.Collide))
        {
            Rigidbody body = col.GetComponent<Rigidbody>();
            // Secondary projectiles can start inside a blast, so its debris impulse must not
            // redirect them (or accumulate on the same projectile during a ricochet).
            if (body != null && !body.isKinematic && !body.TryGetComponent<FireBallEffect>(out _) &&
                body.GetComponentInParent<PlayerStats>() == null)
                body.AddExplosionForce(data.Force, point, radius, 0);

            EnemyHealth enemy = col.GetComponentInParent<EnemyHealth>();
            if (enemy != null && damaged.Add(enemy))
                enemy.TakeDamage(damage);
        }
    }

    private void DamageCaster(Vector3 point, float radius)
    {
        if (maximumSelfDamage <= 0f) return;

        Vector3 nearest = casterTarget.ClosestBodyPoint(point);
        float distance = Vector3.Distance(nearest, point);
        // Cast toward the blast so cover also shields from detonations inside terrain.
        if (distance >= radius ||
            Physics.Linecast(nearest, point, selfDamageCover, QueryTriggerInteraction.Ignore)) return;

        casterTarget.TakeSelfDamage(maximumSelfDamage * (1f - distance / radius), point);
    }

    private async void DestroyTerrain(ChunkManager chunks, float radius, Vector3 point)
    {
        try
        {
            await chunks.DestroyBlocksInChunks(radius, point, data.Force, caster);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception, chunks);
        }
    }
}
