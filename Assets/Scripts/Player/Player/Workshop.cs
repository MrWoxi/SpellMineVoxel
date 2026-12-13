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
        BlockType.Gold, BlockType.Mithril, BlockType.Orichalcum, BlockType.Chlorophyte,
        BlockType.Adamantine, BlockType.Demonite, BlockType.Luminite
    });

    private bool placedOnGround;
    private Transform crystal;
    private Mesh crystalMesh;
    private Material crystalMaterial;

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
        BlockType.Chlorophyte => 18,
        BlockType.Adamantine => 22,
        BlockType.Demonite => 25,
        BlockType.Luminite => 30,
        _ => 0
    };

    public bool TrySell(PlayerStats player, BlockType type, int amount)
    {
        return CanInteract(player) && player.TrySellBlocks(type, amount);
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
        var walnut = new Color32(127, 70, 49, 255);
        var brass = new Color32(250, 163, 62, 255);
        var properties = new MaterialPropertyBlock();

        var top = AddPart("Tabletop", TabletopCenter, new Vector3(1.5f, 0.18f, 0.92f), walnut, properties);
        AddPart("Shelf", new Vector3(0f, 0.28f, 0f), new Vector3(1.27f, 0.1f, 0.68f), wood, properties);
        for (int x = -1; x <= 1; x += 2)
        {
            AddPart("Brass strap", new Vector3(x * 0.59f, 0.95f, 0f),
                new Vector3(0.068f, 0.194f, 0.934f), brass, properties);
            AddPart("Apron", new Vector3(0f, 0.79f, x * 0.33f),
                new Vector3(1.02f, 0.14f, 0.09f), wood, properties);
            AddPart("Inlay", new Vector3(0f, 0.79f, x * 0.33f),
                new Vector3(0.11f, 0.11f, 0.102f), brass, properties).localRotation = Quaternion.Euler(0, 0, 45);
            for (int z = -1; z <= 1; z += 2)
            {
                AddPart("Leg", new Vector3(x * 0.59f, 0.42f, z * 0.33f),
                    new Vector3(0.16f, 0.9f, 0.16f), wood, properties);
                AddPart("Ferrule", new Vector3(x * 0.59f, 0.12f, z * 0.33f),
                    new Vector3(0.174f, 0.075f, 0.174f), brass, properties);
            }
        }

        AddPart("Socket", Vector3.up * 1.054f, new Vector3(0.42f, 0.028f, 0.42f), brass, properties);
        AddPart("Socket inset", Vector3.up * 1.076f, new Vector3(0.35f, 0.016f, 0.35f), wood, properties);
        BuildCrystal(top.GetComponent<MeshRenderer>().sharedMaterial);

        // Offset the source towards the approach to avoid a hotspot directly beneath the gem.
        var glow = new GameObject("Crystal light").AddComponent<Light>();
        glow.transform.SetParent(transform, false);
        glow.transform.localPosition = new Vector3(0.24f, 1.63f, -0.32f);
        glow.type = LightType.Point;
        glow.shadows = LightShadows.None;
        glow.color = new Color32(77, 255, 227, 255);
        glow.range = 4.8f;
        glow.intensity = 0.46f;
    }

    private void BuildCrystal(Material surface)
    {
        crystal = new GameObject("Ore marker").transform;
        crystal.SetParent(transform, false);
        crystal.localPosition = Vector3.up * 1.33f;

        // Separate vertices keep the twelve facets flat under the moving highlight.
        const int sides = 6;
        var vertices = new Vector3[sides * 6];
        var indices = new int[vertices.Length];
        Vector3 Rim(int i)
        {
            float angle = i * (2f * Mathf.PI / sides);
            return new Vector3(0.158f * Mathf.Cos(angle), 0.028f, 0.158f * Mathf.Sin(angle));
        }
        for (int side = 0; side < sides; side++)
        {
            int i = side * 6;
            vertices[i] = Vector3.up * 0.19f;
            vertices[i + 1] = vertices[i + 5] = Rim(side + 1);
            vertices[i + 2] = vertices[i + 4] = Rim(side);
            vertices[i + 3] = Vector3.down * 0.19f;
        }
        for (int i = 0; i < indices.Length; i++) indices[i] = i;
        crystalMesh = new Mesh { name = "Workshop crystal", vertices = vertices, triangles = indices };
        crystalMesh.RecalculateNormals();
        crystalMesh.UploadMeshData(true);
        crystal.gameObject.AddComponent<MeshFilter>().sharedMesh = crystalMesh;
        crystalMaterial = new Material(surface) { name = "Workshop crystal" };
        crystalMaterial.SetColor(BaseColorId, new Color(0.018f, 0.29f, 0.24f));
        crystalMaterial.SetColor("_EmissionColor", new Color(0.035f, 0.86f, 0.65f));
        crystalMaterial.EnableKeyword("_EMISSION");
        var renderer = crystal.gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = crystalMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private void Update()
    {
        if (crystal == null) return;
        crystal.SetLocalPositionAndRotation(Vector3.up * (1.33f + 0.018f * Mathf.Sin(Time.time * 2.4f)),
            Quaternion.Euler(0f, Time.time * 19f, 0f));
    }

    private void OnDestroy()
    {
        if (crystalMesh != null) Destroy(crystalMesh);
        if (crystalMaterial != null) Destroy(crystalMaterial);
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
