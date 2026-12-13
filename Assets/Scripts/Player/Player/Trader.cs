using UnityEngine;

public sealed class Trader : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private static readonly Vector3 BodyCenter = Vector3.up * 0.41f;

    private Material material;
    private Vector3Int supportCell;

    public static Trader Create(Vector3 groundPosition, float lightIntensity, float lightRange)
    {
        // Cave spawn points sit just above the voxel surface.
        Vector3Int support = Vector3Int.FloorToInt(groundPosition - Vector3.up * 0.15f);
        groundPosition.y = support.y + 1f;
        var root = new GameObject("Goblin Trader");
        root.transform.position = groundPosition;
        var trader = root.AddComponent<Trader>();
        trader.supportCell = support;
        trader.BuildGoblin(lightIntensity, lightRange);
        return trader;
    }

    internal bool HasGround()
    {
        var chunks = ChunkManager.Main;
        return chunks != null && chunks.TryGetBlock(supportCell, out var type) && type != BlockType.Air;
    }

    internal float DistanceSquared(Vector3 position) =>
        (position - (transform.position + BodyCenter)).sqrMagnitude;

    internal bool CanInteract(PlayerStats player, float distance) =>
        isActiveAndEnabled && player != null && DistanceSquared(player.transform.position) <= distance * distance;

    private void BuildGoblin(float lightIntensity, float lightRange)
    {
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.GetComponent<Collider>().enabled = false;
        cube.transform.SetParent(transform, false);
        cube.transform.localPosition = BodyCenter;
        cube.transform.localScale = Vector3.one * 0.82f;

        var renderer = cube.GetComponent<MeshRenderer>();
        Color color = new Color32(84, 125, 62, 255);
        material = new Material(renderer.sharedMaterial) { name = "Goblin trader" };
        material.EnableKeyword("_EMISSION");
        material.SetColor(BaseColorId, color);
        material.SetColor(EmissionColorId, color * (lightIntensity * 0.45f));
        renderer.sharedMaterial = material;

        var glow = new GameObject("Trader glow").AddComponent<Light>();
        glow.transform.SetParent(transform, false);
        glow.transform.localPosition = Vector3.up * 0.95f;
        glow.type = LightType.Point;
        glow.shadows = LightShadows.None;
        glow.color = new Color32(172, 224, 120, 255);
        glow.range = lightRange;
        glow.intensity = lightIntensity;
    }

    private void OnDestroy()
    {
        if (material != null) Destroy(material);
    }
}
