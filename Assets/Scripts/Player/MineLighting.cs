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

    [Header("Deep floor palettes")]
    [SerializeField, ColorUsage(false)] private Color floor2 = new Color32(68, 232, 214, 255);
    [SerializeField, ColorUsage(false)] private Color floor3 = new Color32(255, 177, 69, 255);
    [SerializeField, ColorUsage(false)] private Color floor4 = new Color32(185, 106, 255, 255);
    [SerializeField, ColorUsage(false)] private Color floor5 = new Color32(255, 80, 46, 255);
    [SerializeField, Range(0, 1)] private float textureTint = 0.39f;
    [SerializeField, Min(0.1f)] private float transitionHeight = 8f;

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
    private Color palette, targetPalette;
    private Vector4 boundaries;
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
        UpdatePalette();
        Apply(UndergroundBlend, sunOcclusion);
    }

    private void UpdatePalette()
    {
        var terrain = TerrainGenerator.Main;
        if (terrain == null) return;
        Vector4 heights = new Vector4(terrain.FloorBoundary(2), terrain.FloorBoundary(3),
            terrain.FloorBoundary(4), terrain.FloorBoundary(5));
        if (boundaries != heights)
        {
            boundaries = heights;
            Shader.SetGlobalVector("_MineBoundaries", heights);
            Shader.SetGlobalVector("_MineTint2", floor2);
            Shader.SetGlobalVector("_MineTint3", floor3);
            Shader.SetGlobalVector("_MineTint4", floor4);
            Shader.SetGlobalVector("_MineTint5", floor5);
            Shader.SetGlobalFloat("_MineTintStrength", textureTint);
        }

        float Weight(float height) => Mathf.SmoothStep(0f, 1f,
            0.5f + (height - transform.position.y) / transitionHeight);
        targetPalette = Color.Lerp(Color.clear, floor2, Weight(heights.x));
        targetPalette = Color.Lerp(targetPalette, floor3, Weight(heights.y));
        targetPalette = Color.Lerp(targetPalette, floor4, Weight(heights.z));
        targetPalette = Color.Lerp(targetPalette, floor5, Weight(heights.w));
    }

    private void OnValidate() => boundaries = default;

    private void LateUpdate()
    {
        if (Time.deltaTime <= 0f) return;
        if (Time.timeAsDouble >= nextProbe)
        {
            nextProbe = Time.timeAsDouble + 0.12;
            UpdatePalette();
            var terrain = TerrainGenerator.Main;
            var chunks = ChunkSpawner.Main;
            if (terrain != null && chunks != null && chunks.IsWorldReady)
                target = SampleCover(terrain, transform.position, out targetOcclusion);
        }

        if (UndergroundBlend == target && sunOcclusion == targetOcclusion && palette == targetPalette) return;
        float step = Time.deltaTime / transitionSeconds;
        palette = Vector4.MoveTowards(palette, targetPalette, step);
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
        RenderSettings.ambientSkyColor = Color.Lerp(sky, Tint(caveSky, 0.7f), blend);
        RenderSettings.ambientEquatorColor = Color.Lerp(horizon, Tint(caveHorizon, 0.8f), blend);
        RenderSettings.ambientGroundColor = Color.Lerp(ground, Tint(caveGround, 0.6f), blend);
        RenderSettings.fogColor = Color.Lerp(fog, Tint(caveFog, 0.9f), blend);
        RenderSettings.fogDensity = Mathf.Lerp(density, caveFogDensity, blend);
        if (lantern == null) return;
        lantern.color = Tint(lanternColor, 0.32f);
        lantern.range = lanternRange;
        lantern.intensity = lanternIntensity * blend;
        lantern.enabled = lantern.intensity > 0f;
    }

    private Color Tint(Color original, float amount)
    {
        // The palette fades from transparent black, so RGB already includes the fade weight.
        Color result = original * (1f - palette.a * amount) + palette * (original.maxColorComponent * amount);
        result.a = original.a;
        return result;
    }

    private void OnDisable()
    {
        // Chunk streaming can temporarily disable the entire player. Preserve the blend for reactivation.
        Apply(0f, 0f);
        Shader.SetGlobalFloat("_MineTintStrength", 0f);
        boundaries = default;
    }
}
