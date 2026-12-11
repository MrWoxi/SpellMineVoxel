using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed class Workshop : MonoBehaviour
{
    private const float InteractionDistance = 4f;
    private const float GroundSearchHeight = 16f;
    private static readonly Vector3 TabletopCenter = new Vector3(0f, 0.95f, 0f);
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    public static IReadOnlyList<BlockType> OreTypes { get; } = Array.AsReadOnly(new[]
    {
        BlockType.Coal, BlockType.Copper, BlockType.Tin, BlockType.Iron, BlockType.Silver,
        BlockType.Gold, BlockType.Mithril, BlockType.Orichalcum, BlockType.Adamantine,
        BlockType.Chlorophyte, BlockType.Demonite, BlockType.Luminite
    });

    private bool placedOnGround;

    public static Workshop Create(Vector3 playerSpawnPosition)
    {
        GameObject root = new GameObject("Workshop");
        root.transform.position = playerSpawnPosition + new Vector3(-1.5f, 0f, 2.75f);
        Workshop workshop = root.AddComponent<Workshop>();
        workshop.StartCoroutine(workshop.PlaceOnGround());
        return workshop;
    }

    public bool CanInteract(PlayerStats player)
    {
        if (!placedOnGround || !isActiveAndEnabled || player == null) return false;

        Vector3 offset = player.transform.position - transform.TransformPoint(TabletopCenter);
        return offset.sqrMagnitude <= InteractionDistance * InteractionDistance;
    }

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
        BlockType.Adamantine => 18,
        BlockType.Chlorophyte => 22,
        BlockType.Demonite => 25,
        BlockType.Luminite => 30,
        _ => 0
    };

    public bool TrySell(PlayerStats player, BlockType type, int amount)
    {
        return CanInteract(player) && player.TrySellBlocks(type, amount, GetUnitPrice(type));
    }

    private IEnumerator PlaceOnGround()
    {
        Vector3 origin = transform.position + Vector3.up * GroundSearchHeight;
        var retryDelay = new WaitForSecondsRealtime(0.2f);
        float groundHeight;
        while (!TryFindGround(origin, out groundHeight))
            yield return retryDelay;

        Vector3 position = transform.position;
        position.y = groundHeight;
        transform.position = position;
        BuildBench();
        placedOnGround = true;
    }

    private static bool TryFindGround(Vector3 origin, out float groundHeight)
    {
        groundHeight = float.NegativeInfinity;
        foreach (RaycastHit hit in Physics.RaycastAll(origin, Vector3.down, GroundSearchHeight * 2f,
                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.normal.y > 0.5f && hit.collider.TryGetComponent<ChunkRendererAsync>(out _))
                groundHeight = Mathf.Max(groundHeight, hit.point.y);
        }

        return float.IsFinite(groundHeight);
    }

    private void BuildBench()
    {
        var wood = new Color32(68, 44, 59, 255);
        var brass = new Color32(250, 163, 62, 255);
        var teal = new Color32(36, 211, 191, 255);
        var properties = new MaterialPropertyBlock();

        AddPart("Tabletop", TabletopCenter, new Vector3(1.5f, 0.18f, 0.92f), brass, properties);
        AddPart("Shelf", new Vector3(0f, 0.28f, 0f), new Vector3(1.27f, 0.1f, 0.68f), wood, properties);
        for (int x = -1; x <= 1; x += 2)
        {
            for (int z = -1; z <= 1; z += 2)
            {
                AddPart("Leg", new Vector3(x * 0.59f, 0.42f, z * 0.33f),
                    new Vector3(0.16f, 0.9f, 0.16f), wood, properties);
            }
        }

        Transform marker = AddPart("Ore marker", new Vector3(0f, 1.27f, 0f),
            new Vector3(0.38f, 0.38f, 0.38f), teal, properties);
        marker.localRotation = Quaternion.Euler(0f, 18f, 45f);
    }

    private Transform AddPart(string partName, Vector3 center, Vector3 scale, Color color,
        MaterialPropertyBlock properties)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = partName;
        part.GetComponent<Collider>().enabled = false;
        part.transform.SetParent(transform, false);
        part.transform.localPosition = center;
        part.transform.localScale = scale;
        properties.SetColor(BaseColorId, color);
        part.GetComponent<MeshRenderer>().SetPropertyBlock(properties);
        return part.transform;
    }
}
