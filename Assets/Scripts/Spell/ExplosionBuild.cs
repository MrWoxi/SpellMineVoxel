using System;
using System.Collections.Generic;
using UnityEngine;

public class ExplosionBuild : Explosion
{

    public override void Explode()
    {
        Collider[] overlappedColliders = Physics.OverlapSphere(transform.position, data.Radius);
        if (MainChunkManager != null) 
        {
            float worldRadius = data.Radius;
            Vector3 worldHitPoint = transform.position;
            MainChunkManager.BuildBlocksInChunks(worldRadius, worldHitPoint);
        }

        
        foreach (Collider col in overlappedColliders)
        {
            Rigidbody rb = col.GetComponent<Rigidbody>();
            if (rb != null && rb.isKinematic != true)
                rb.AddExplosionForce(data.Force, transform.position, data.Radius, 0);
        }
    }
}
