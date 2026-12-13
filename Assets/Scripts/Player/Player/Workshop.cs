using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class Workshop : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private static readonly Vector3 BodyCenter = Vector3.up * 0.41f;

    public static IReadOnlyList<BlockType> OreTypes { get; } = Array.AsReadOnly(new[]
    {
        BlockType.Coal, BlockType.Copper, BlockType.Tin, BlockType.Iron, BlockType.Silver,
        BlockType.Gold, BlockType.Mithril, BlockType.Orichalcum, BlockType.Chlorophyte,
        BlockType.Adamantine, BlockType.Demonite, BlockType.Luminite
    });

    private Material material;
    private Vector3Int supportCell;

    public static Workshop Create(Vector3 groundPosition, float lightIntensity, float lightRange)
    {
        // Cave spawn points sit just above the voxel surface.
        Vector3Int support = Vector3Int.FloorToInt(groundPosition - Vector3.up * 0.15f);
        groundPosition.y = support.y + 1f;
        var root = new GameObject("Goblin Trader");
        root.transform.position = groundPosition;
        var trader = root.AddComponent<Workshop>();
        trader.supportCell = support;
        trader.BuildGoblin(lightIntensity, lightRange);
        return trader;
    }

    internal bool HasGround()
    {
        var chunks = ChunkManager.Main;
        if (chunks == null) return false;
        int mask = ~(ChunkData.ChunkSize - 1);
        var origin = new Vector3Int(supportCell.x & mask, supportCell.y & mask, supportCell.z & mask);
        return chunks.ChunksData.TryGetValue(origin, out ChunkData chunk) &&
            chunk.Blocks != null && chunk.Blocks[Index.GetIndex(supportCell - origin)] != BlockType.Air;
    }

    internal float DistanceSquared(Vector3 position) =>
        (position - (transform.position + BodyCenter)).sqrMagnitude;

    internal bool CanInteract(PlayerStats player, float distance) =>
        isActiveAndEnabled && player != null && DistanceSquared(player.transform.position) <= distance * distance;

    public static int GetUnitPrice(BlockType type) => type switch
    {
        BlockType.Coal => 1,
        BlockType.Copper => 2,
        BlockType.Tin => 3,
        BlockType.Iron => 4,
        BlockType.Silver => 6,
        BlockType.Gold => 10,
        BlockType.Mithril => 12,
        BlockType.Orichalcum => 15,
        BlockType.Chlorophyte => 18,
        BlockType.Adamantine => 22,
        BlockType.Demonite => 25,
        BlockType.Luminite => 30,
        _ => 0
    };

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
