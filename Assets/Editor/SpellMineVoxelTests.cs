using System;
using System.Collections;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

[Category("SpellMine")]
public sealed class SpellMineVoxelTests
{
    private GameObject root;

    [SetUp]
    public void SetUp()
    {
        root = new GameObject("Voxel test") { hideFlags = HideFlags.HideAndDontSave };
        root.SetActive(false); // Do not register test components as the world's singletons.
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(root);

    private BlockType[] GenerateSurface(int seed, Vector3Int origin)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/Chunks/ChunkManager.prefab");
        var terrain = Object.Instantiate(prefab, root.transform).GetComponent<TerrainGenerator>();
        // The inactive copy skips Awake's random seed and solid-chunk cache. Sample the surface path.
        typeof(TerrainGenerator).GetProperty(nameof(TerrainGenerator.WorldSeed)).SetValue(terrain, seed);
        terrain.UpdateNoise();
        return terrain.GenerateChunkData(origin).Blocks;
    }

    [TestCase(-64, 32)]
    [TestCase(96, -32)]
    public void WorldSeedReproducesSurface(int x, int z)
    {
        var origin = new Vector3Int(x, 0, z);
        var first = GenerateSurface(182, origin);
        Assert.That(first.Length, Is.EqualTo(ChunkData.BlockCount));
        Assert.That(first.SequenceEqual(GenerateSurface(183, origin)), Is.False);
        Assert.That(first.SequenceEqual(GenerateSurface(182, origin)), Is.True);
    }

    private static ChunkData Solid(Vector3Int origin, BlockType type)
    {
        var blocks = new BlockType[ChunkData.BlockCount];
        Array.Fill(blocks, type);
        return new ChunkData(blocks, origin, blocks.Length);
    }

    [UnityTest]
    public IEnumerator ConcurrentBlastsAcrossZeroCollectEachVoxelOnce()
    {
        var manager = root.AddComponent<ChunkManager>();
        var left = Solid(Vector3Int.left * ChunkData.ChunkSize, BlockType.Copper);
        var right = Solid(Vector3Int.zero, BlockType.Stone);
        foreach (var chunk in new[] { left, right })
        {
            var child = new GameObject("Test chunk");
            child.transform.SetParent(root.transform, false);
            var renderer = child.AddComponent<ChunkRendererAsync>();
            renderer.chunkData = chunk;
            manager.RegisterChunk(renderer);
        }

        int copper = 0, stone = 0, destroyed = 0;
        manager.BlocksMined += counts =>
        {
            if (counts.TryGetValue(BlockType.Copper, out int c)) copper += c;
            if (counts.TryGetValue(BlockType.Stone, out int s)) stone += s;
        };
        manager.BlocksDestroyed += count => destroyed += count;
        var center = new Vector3(0, 16.5f, 16.5f);
        Task Blast() => manager.DestroyBlocksInChunks(1f, center, 0f, null);
        var both = Task.WhenAll(Blast(), Blast());
        while (!both.IsCompleted) yield return null;
        both.GetAwaiter().GetResult();

        Assert.That((copper, stone, destroyed), Is.EqualTo((1, 1, 2)));
        foreach (var chunk in new[] { left, right })
            Assert.That(chunk.ActiveBlockCount, Is.EqualTo(ChunkData.BlockCount - 1));
        foreach (float x in new[] { -.5f, .5f })
        {
            Assert.That(manager.TryGetBlock(center + Vector3.right * x, out var block), Is.True);
            Assert.That(block, Is.EqualTo(BlockType.Air));
            Assert.That(manager.TryGetBlock(center + Vector3.right * (3 * x), out block), Is.True);
            Assert.That(block, Is.EqualTo(x < 0 ? BlockType.Copper : BlockType.Stone));
        }
    }

    [UnityTest]
    public IEnumerator ActualBlastRollsMatchDistanceWeightedProbabilities()
    {
        const int radius = 15, repeats = 16;
        var center = Vector3.one * 16;
        foreach (float peak in new[] { .5f, .25f, .125f })
        {
            var chances = new float[ChunkData.ChunkSize];
            Array.Fill(chances, peak);
            var samples = new ChunkData[repeats];
            var tasks = new Task[repeats];
            for (int i = 0; i < repeats; i++)
            {
                samples[i] = Solid(Vector3Int.zero, BlockType.Stone);
                tasks[i] = ChunkDestruction.DeleteBlocksAsync(samples[i], center, radius, 0, chances, false);
            }
            var done = Task.WhenAll(tasks);
            while (!done.IsCompleted) yield return null;
            done.GetAwaiter().GetResult();

            // Separate shells catch a wrong falloff even when the total happens to match.
            var expected = new double[3];
            var variance = new double[3];
            var observed = new int[4];
            for (int index = 0; index < ChunkData.BlockCount; index++)
            {
                VoxelIndex.XYZ(index, out int x, out int y, out int z);
                double distance = (new Vector3(x + .5f, y + .5f, z + .5f) - center).magnitude;
                int shell = Math.Min(3, (int)(distance * 3 / radius));
                foreach (var sample in samples)
                    if (sample.Blocks[index] == BlockType.Air) observed[shell]++;
                if (shell == 3) continue;
                double p = peak * (1 - distance / radius);
                expected[shell] += repeats * p;
                variance[shell] += repeats * p * (1 - p);
            }

            Assert.That(observed[3], Is.Zero, "A block outside the radius was removed.");
            for (int shell = 0; shell < 3; shell++)
            {
                // Eight standard deviations keep random failures negligible across repeated runs.
                double tolerance = 8 * Math.Sqrt(variance[shell]) + 1;
                Assert.That((double)observed[shell], Is.EqualTo(expected[shell]).Within(tolerance),
                    $"Peak {peak}, shell {shell}");
            }
        }
    }
}
