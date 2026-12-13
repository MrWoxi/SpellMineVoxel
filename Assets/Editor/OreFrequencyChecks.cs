using System;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Edit Mode. The preview prefab keeps the live scene, world seed and ore assets untouched.
public static class OreFrequencyChecks
{
    private const string Prefab = "Assets/Game/Prefabs/Chunks/ChunkManager.prefab";
    private const int Size = ChunkData.ChunkSize;
    private const int Depth = 4 * Size;
    private static readonly int[] Seeds = { 182, 719, 2026, 4813, 9719 };

    [MenuItem("Tools/SpellMineVoxel/Measure ore frequency")]
    private static void Measure() => Debug.Log(Run());

    public static string Run() => Sample(false);

    public static string Compare() => "7657b9c vein parameters\n" + Sample(true) + "Current\n" + Run();

    private static string Sample(bool baseline)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Run ore checks in Edit Mode.");

        GameObject root = PrefabUtility.LoadPrefabContents(Prefab);
        Ore[] copies = null;
        try
        {
            TerrainGenerator terrain = root.GetComponent<TerrainGenerator>();
            OreGenerator generator = root.GetComponent<OreGenerator>();
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
            var oreField = typeof(OreGenerator).GetField("ores", fields);
            var ores = (Ore[])oreField.GetValue(generator);
            if (baseline)
            {
                copies = new Ore[ores.Length];
                for (int i = 0; i < ores.Length; i++)
                {
                    copies[i] = Object.Instantiate(ores[i]);
                    SetOriginalVein(copies[i]);
                }
                oreField.SetValue(generator, ores = copies);
            }

            var byType = new Ore[(int)BlockType.Luminite + 1];
            foreach (Ore ore in ores) byType[(int)ore.BlockType] = ore;

            // Mirror the two assignments in Awake without registering a gameplay singleton.
            var solid = typeof(TerrainGenerator).GetField("solidChunkVoxelData", fields);
            Array.Fill((BlockType[])solid.GetValue(terrain), BlockType.Stone);
            var worldSeed = typeof(TerrainGenerator).GetProperty(nameof(TerrainGenerator.WorldSeed));
            int[,] counts = new int[byType.Length, Seeds.Length];
            int[] rock = new int[Depth];
            for (int i = 0; i < Seeds.Length; i++)
            {
                worldSeed.SetValue(terrain, Seeds[i]);
                terrain.UpdateNoise();
                var chunks = new ChunkData[64];
                Parallel.For(0, chunks.Length, n =>
                {
                    var origin = new Vector3Int(n % 4 - 2, n / 16 - 4, n / 4 % 4 - 2) * Size;
                    chunks[n] = terrain.GenerateChunkData(origin);
                });
                foreach (ChunkData chunk in chunks)
                for (int j = 0; j < chunk.Blocks.Length; j++)
                {
                    BlockType type = chunk.Blocks[j];
                    if (type != BlockType.Stone && type < BlockType.Coal) continue;
                    int y = chunk.ChunkPosition.y + j / Size % Size;
                    rock[-1 - y]++;
                    if (type == BlockType.Stone) continue;
                    if (!Allowed(byType[(int)type], y))
                        throw new InvalidOperationException($"{type} outside its depth range at y={y}");
                    counts[(int)type, i]++;
                }
            }

            var report = new StringBuilder($"Ore blocks per seed ({string.Join(", ", Seeds)}), total / eligible stone + ore, %\n");
            for (int t = (int)BlockType.Coal; t < byType.Length; t++)
            {
                int eligible = 0, total = 0;
                for (int d = 0; d < Depth; d++)
                    if (Allowed(byType[t], -1 - d)) eligible += rock[d];
                report.Append((BlockType)t);
                for (int i = 0; i < Seeds.Length; i++)
                {
                    total += counts[t, i];
                    report.Append(' ').Append(counts[t, i]);
                }
                report.AppendLine($" | {total}/{eligible} {100.0 * total / eligible:F5}%");
            }
            return report.ToString();
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
            if (copies != null)
                foreach (Ore ore in copies) if (ore != null) Object.DestroyImmediate(ore);
        }
    }

    private static bool Allowed(Ore ore, int y) =>
        y < ore.MaxHeight && (ore.ExtendsToDepth || y >= ore.MinHeight);

    // Keep depths, noise and terrain identical to isolate the effect of vein tuning.
    private static void SetOriginalVein(Ore ore)
    {
        (ore.SellSize, ore.MinRadius, ore.MaxRadius, ore.Chance, ore.PlotnostiOre) = ore.BlockType switch
        {
            BlockType.Coal => (16, 3, 8, 60, .45f),
            BlockType.Copper => (16, 5, 20, 100, .4f),
            BlockType.Tin => (16, 2, 5, 45, .35f),
            BlockType.Iron => (32, 20, 40, 50, .35f),
            BlockType.Silver => (16, 2, 4, 30, .3f),
            BlockType.Gold => (16, 4, 10, 25, .25f),
            BlockType.Mithril => (16, 2, 5, 20, .25f),
            BlockType.Orichalcum => (16, 2, 4, 16, .25f),
            BlockType.Adamantine => (16, 1, 4, 10, .2f),
            BlockType.Chlorophyte => (16, 2, 5, 14, .3f),
            BlockType.Demonite => (16, 1, 3, 7, .15f),
            BlockType.Luminite => (16, 1, 3, 3, .1f),
            _ => throw new InvalidOperationException(ore.name)
        };
    }
}
