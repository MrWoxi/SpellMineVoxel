using System;
using UnityEngine;

public class ExplosionParticles : MonoBehaviour
{
    public ParticleSystem ParticleFirePrefab;
    public ParticleSystem ParticleSmokePrefab;

    public GameObject SoundPrefab;

    const float DefaultRadius = 10f;
    const float DefaultFireParticleCount = 5000f;
    const float DefaultSmokeParticleCount = 50f;

    private FireBallData fireBallData;

    private float defaultVolume;
    private float defaultSurfaceArea;

    private void Awake()
    {
        fireBallData = GetComponent<FireBallData>();
        defaultVolume = 4f / 3f * Mathf.PI * Mathf.Pow(DefaultRadius, 3);
        defaultSurfaceArea = 4f * Mathf.PI * Mathf.Pow(DefaultRadius, 2);
    }

    public void CreateBoomParticle(Vector3 position, bool emitShards)
    {
        float radius = fireBallData.Radius;
        float volume = 4f / 3f * Mathf.PI * Mathf.Pow(radius, 3);
        float surfaceArea = 4f * Mathf.PI * Mathf.Pow(radius, 2);

        if (!(AudioManager.Instance?.PlayExplosion(position, radius > 4f) ?? false) && SoundPrefab != null)
            Instantiate(SoundPrefab, position, Quaternion.identity).GetComponent<AudioSource>()?.Play();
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
