using System.Collections.Generic;
using UnityEngine;

public sealed class PlayerGrave : MonoBehaviour
{
    internal IReadOnlyDictionary<BlockType, int> Ores { get; private set; }
    internal int Coins { get; private set; }

    internal static PlayerGrave Create(Vector3 origin, Quaternion facing,
        IReadOnlyDictionary<BlockType, int> ores, int coins)
    {
        var grave = new GameObject("PlayerGrave").AddComponent<PlayerGrave>();
        grave.Ores = ores;
        grave.Coins = Mathf.Max(0, coins);
        grave.transform.SetPositionAndRotation(origin - Vector3.up * 0.9f, Quaternion.Euler(0, facing.eulerAngles.y, 0));
        grave.BuildMarker();
        // A lethal explosion rebuilds the voxel colliders after death.
        grave.Settle();
        grave.InvokeRepeating(nameof(Settle), 0.3f, 0.6f);
        return grave;
    }

    private void Settle()
    {
        Vector3 origin = transform.position + Vector3.up * 0.9f;
        if (Physics.Raycast(origin, Vector3.down, out var floor, 64f, 1, QueryTriggerInteraction.Ignore))
            transform.position = floor.point;
    }

    private void BuildMarker()
    {
        var stone = new Color32(130, 139, 171, 255);
        var slate = new Color32(58, 60, 92, 255);
        var gold = new Color32(255, 190, 68, 255);
        var properties = new MaterialPropertyBlock();
        Part("Plinth", 0.09f, new Vector3(1f, 0.18f, 0.58f), slate);
        Part("Slab", 0.63f, new Vector3(0.78f, 0.9f, 0.32f), stone);
        Part("Crown", 1.15f, new Vector3(0.60f, 0.14f, 0.32f), stone);
        Part("Band", 0.28f, new Vector3(0.82f, 0.06f, 0.36f), gold);
        Part("Inlay", 0.75f, new Vector3(0.38f, 0.38f, 0.34f), slate, 45f);
        Part("Gem", 0.75f, new Vector3(0.24f, 0.24f, 0.37f), gold, 45f);
        Part("Inscription", 0.41f, new Vector3(0.36f, 0.04f, 0.34f), slate);

        void Part(string partName, float height, Vector3 size, Color color, float roll = 0f)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = partName;
            part.GetComponent<Collider>().enabled = false;
            part.transform.SetParent(transform, false);
            part.transform.localPosition = Vector3.up * height;
            part.transform.localRotation = Quaternion.Euler(0, 0, roll);
            part.transform.localScale = size;
            properties.SetColor("_BaseColor", color);
            part.GetComponent<MeshRenderer>().SetPropertyBlock(properties);
        }
    }
}
