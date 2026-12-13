using UnityEngine;

// The scene owns the surface look. Only the gameplay camera blends it into the mine.
[DisallowMultipleComponent, RequireComponent(typeof(Camera))]
public sealed class MineLighting : MonoBehaviour
{
    [Header("Underground gradient")]
    [SerializeField] private Color caveSky = new Color32(87, 111, 150, 255);
    [SerializeField] private Color caveHorizon = new Color32(65, 78, 109, 255);
    [SerializeField] private Color caveGround = new Color32(48, 42, 59, 255);
    [SerializeField] private Color caveFog = new Color32(52, 70, 101, 255);
    [SerializeField, Min(0)] private float caveFogDensity = 0.026f;

    [Header("Lantern")]
    [SerializeField] private Color lanternColor = new Color32(255, 209, 150, 255);
    [SerializeField, Min(0)] private float lanternIntensity = 16f;
    [SerializeField, Min(1)] private float lanternRange = 18f;
    [SerializeField, Min(0.1f)] private float transitionSeconds = 0.85f;

    private Light lantern, sun;
    private float sunlight, sunOcclusion, targetOcclusion;
    private Color sky, horizon, ground, fog;
    private float density, target;
    private double nextProbe;
    public float UndergroundBlend { get; private set; }

    private void Awake()
    {
        lantern = new GameObject("Mine Lantern").AddComponent<Light>();
        lantern.enabled = false;
        lantern.transform.SetParent(transform, false);
        // Deferred rendering also lights the first-person model. Keep it outside the brightest zone.
        lantern.transform.localPosition = new Vector3(-0.65f, 0.25f, -2.2f);
        lantern.type = LightType.Point;
        lantern.shadows = LightShadows.None;
        lantern.cullingMask = LayerMask.GetMask("Default", "Enemy");
    }

    private void OnEnable()
    {
        sun = RenderSettings.sun;
        if (sun != null) sunlight = sun.intensity;
        sky = RenderSettings.ambientSkyColor;
        horizon = RenderSettings.ambientEquatorColor;
        ground = RenderSettings.ambientGroundColor;
        fog = RenderSettings.fogColor;
        density = RenderSettings.fogDensity;
        nextProbe = 0;
        Apply(UndergroundBlend, sunOcclusion);
    }

    private void LateUpdate()
    {
        if (Time.deltaTime <= 0f) return;
        if (Time.timeAsDouble >= nextProbe)
        {
            nextProbe = Time.timeAsDouble + 0.12;
            var terrain = TerrainGenerator.Main;
            var chunks = ChunkSpawner.Main;
            if (terrain != null && chunks != null && chunks.IsWorldReady)
                target = SampleCover(terrain, transform.position, out targetOcclusion);
        }

        if (UndergroundBlend == target && sunOcclusion == targetOcclusion) return;
        float step = Time.deltaTime / transitionSeconds;
        UndergroundBlend = Mathf.MoveTowards(UndergroundBlend, target, step);
        sunOcclusion = Mathf.MoveTowards(sunOcclusion, targetOcclusion, step);
        Apply(UndergroundBlend, sunOcclusion);
    }

    private static float SampleCover(TerrainGenerator terrain, Vector3 eye, out float occlusion)
    {
        occlusion = 0f;
        float depth = terrain.GetSurfaceHeight(eye.x, eye.z) - eye.y;
        if (depth <= 0f) return 0f; // Tree canopies and workshop roofs are above the terrain.

        // The procedural height is unchanged when the player opens a shaft to the sky.
        // Probe the actual voxel collider, but keep a little light in deep open shafts.
        float daylightLoss = Mathf.InverseLerp(4f, 30f, depth);
        bool covered = Physics.Raycast(eye, Vector3.up, depth + 1f, 1, QueryTriggerInteraction.Ignore);
        // A cave roof beyond the shadow cascades cannot block direct sunlight in URP.
        if (covered) occlusion = Mathf.InverseLerp(4f, 20f, depth);
        return covered ? Mathf.InverseLerp(0f, 4f, depth) : daylightLoss * 0.65f;
    }

    private void Apply(float blend, float occlusion)
    {
        if (sun != null) sun.intensity = sunlight * (1f - occlusion);
        RenderSettings.ambientSkyColor = Color.Lerp(sky, caveSky, blend);
        RenderSettings.ambientEquatorColor = Color.Lerp(horizon, caveHorizon, blend);
        RenderSettings.ambientGroundColor = Color.Lerp(ground, caveGround, blend);
        RenderSettings.fogColor = Color.Lerp(fog, caveFog, blend);
        RenderSettings.fogDensity = Mathf.Lerp(density, caveFogDensity, blend);
        if (lantern == null) return;
        lantern.color = lanternColor;
        lantern.range = lanternRange;
        lantern.intensity = lanternIntensity * blend;
        lantern.enabled = lantern.intensity > 0f;
    }

    private void OnDisable()
    {
        // Chunk streaming can temporarily disable the entire player. Preserve the blend for reactivation.
        Apply(0f, 0f);
    }
}
