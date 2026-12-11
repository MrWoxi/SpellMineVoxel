using System;
using UnityEngine;

public class ExplosionParticles : MonoBehaviour
{
    public ParticleSystem ParticleFirePrefab;
    public ParticleSystem ParticleSmokePrefab;

    const float DefaultRadius = 10f;
    const float DefaultFireParticleCount = 5000f;
    const float DefaultSmokeParticleCount = 50f;

    private FireBallData fireBallData;

    private float radius;
    private float defaultVolume;
    private float defaultSurfaceArea;

    private void Awake()
    {
        fireBallData = GetComponent<FireBallData>();
        radius = fireBallData.Radius;
        defaultVolume = 4f / 3f * Mathf.PI * Mathf.Pow(DefaultRadius, 3);
        defaultSurfaceArea = 4f * Mathf.PI * Mathf.Pow(DefaultRadius, 2);
    }

    public void CreateBoomParticle(Vector3 position, bool emitShards)
    {
        float volume = 4f / 3f * Mathf.PI * Mathf.Pow(radius, 3);
        float surfaceArea = 4f * Mathf.PI * Mathf.Pow(radius, 2);

        bool isBigExplosion = radius > 4f; 
        
        if (SfxManager.Instance != null)
        {
            SfxManager.Instance.PlayExplosion(position, isBigExplosion);
        }

        var fireParticles = Instantiate(ParticleFirePrefab, position, Quaternion.identity).GetComponent<ParticleSystem>();
        var smokeParticles = Instantiate(ParticleSmokePrefab, position, Quaternion.identity).GetComponent<ParticleSystem>();

        var shapeFire = fireParticles.shape;
        shapeFire.radius = radius;

        var shapeSmoke = smokeParticles.shape;
        shapeSmoke.radius = radius;

        int fireCount = Convert.ToInt32(DefaultFireParticleCount * (volume / defaultVolume));
        int smokeCount = Convert.ToInt32(DefaultSmokeParticleCount * (surfaceArea / defaultSurfaceArea));

        fireParticles.Play();
        smokeParticles.Play();

        fireParticles.Emit(fireCount);
        smokeParticles.Emit(smokeCount);
    }
}