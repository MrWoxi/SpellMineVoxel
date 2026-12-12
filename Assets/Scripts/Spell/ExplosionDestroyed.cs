using System.Collections.Generic;
using SpellMineVoxel.Enemies;
using UnityEngine;

public class ExplosionDestroyed : Explosion
{
    private readonly HashSet<EnemyHealth> damaged = new();

    public override void Explode() => ExplodeAt(transform.position);

    public override void ExplodeAt(Vector3 point)
    {
        Collider[] overlappedColliders = Physics.OverlapSphere(point, data.Radius);
        if (MainChunkManager != null)
        {
            _ = MainChunkManager.DestroyBlocksInChunks(data.Radius, point, data.Force);
        }

        damaged.Clear();
        var damage = new DamageInfo(1f, Faction.Player, point);
        foreach (Collider col in overlappedColliders)
        {
            Rigidbody rb = col.GetComponent<Rigidbody>();
            if (rb != null && rb.isKinematic != true)
                rb.AddExplosionForce(data.Force, point, data.Radius, 0);

            EnemyHealth enemy = col.GetComponentInParent<EnemyHealth>();
            if (enemy != null && damaged.Add(enemy))
                enemy.TakeDamage(damage);
        }
    }
}
