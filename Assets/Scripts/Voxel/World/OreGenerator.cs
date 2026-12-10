using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

public class OreGenerator : Singleton<OreGenerator>
{

    [SerializeField] Ore[] ores;
    private FastNoiseLite[] NoisesOre;

    int worldSeed = 182;

    protected override void Awake()
    {
        base.Awake();
        if (OreGenerator.Main != this) return;

        UpdateNoise();
    }
    [ContextMenu("SpawnBedrok")]
    private async void SpawnOres()
    {
        for (int i = 0; i < ores.Length; i++)
        {
            int oreIndex = i;
            Ore ore = ores[oreIndex];
            Vector3Int[] posOres = GetAllPosSpawnOre(ores[i]);
            Task<OreData>[] tasksOresData = new Task<OreData>[posOres.Length];

            for (int j = 0; j < posOres.Length; j++)
            {
                Vector3Int position = posOres[j];
                tasksOresData[j] = Task.Run(() => GetDataOre(position, ore, oreIndex));
            }

            OreData[] results = await Task.WhenAll(tasksOresData);

            for (int j = 0; j < posOres.Length; j++)
            {
                Vector3Int SpawnPos = posOres[j] - Vector3Int.one * (results[j].Size_X / 2);
                OreData result = results[j];
                await ChunkManager.Main.SpawnOres(SpawnPos, result);
            }
        }
    }


    private OreData GetDataOre(Vector3Int pos, Ore ore, int indexOre)
    {
        System.Random random = new System.Random();
        int radius = random.Next(ore.MinRadius, ore.MaxRadius);
        int minPos = -1 * radius;
        int maxPos = 1 * radius;

        OreData oreData = new OreData(radius);
        FastNoiseLite noise = NoisesOre[indexOre];

        int i = 0;
        for (int z = minPos; z < maxPos; z++)
            for (int y = minPos; y < maxPos; y++)
                for (int x = minPos; x < maxPos; x++)
                {
                    float distance = (float)System.Math.Sqrt(x * x + y * y + z * z);
                    float falloff = System.Math.Max(0f, 1f - distance / radius);
                    float isOre = (noise.GetNoise(pos.x + x, pos.y + y, pos.z + z) + 1) / 2 * falloff;

                    if (isOre > ore.PlotnostiOre)
                        oreData.Blocks[i] = ore.BlockType;

                    i++;
                }
        return oreData;

    }
    private Vector3Int[] GetAllPosSpawnOre(Ore ore)
    {
        int seed = worldSeed;
        int minPos = -32*4;
        int maxPos = 32*4;

        List<Vector3Int> posOre = new();
        System.Random random = new System.Random(seed);
        for (int z = minPos; z < maxPos; z += ore.SellSize)
        {
            for (int y = minPos; y < maxPos; y += ore.SellSize)
            {
                if (y < ore.MinHeight || y >= ore.MaxHeight) continue;

                for (int x = minPos; x < maxPos; x += ore.SellSize)
                {

                    if (random.Next(0, 100) < ore.Chance)
                    {
                        posOre.Add(GetRandomPositionInSell(new Vector3Int(x, y, z), seed, ore));
                    }
                }
            }
        }
        return posOre.ToArray();
    }
    private Vector3Int GetRandomPositionInSell(Vector3Int posSell, int seed, Ore ore)
    {
        System.Random random = new System.Random(GetHashSeedSell(ore, posSell));
        return posSell + new Vector3Int(random.Next(0, ore.SellSize), random.Next(0, ore.SellSize), random.Next(0, ore.SellSize));
    }
    private int GetHashSeedSell(Ore ore, Vector3Int posSell)
    {
        return UnityEngine.Random.Range(0, int.MaxValue);
    }
    private void UpdateNoise()
    {

        NoisesOre = new FastNoiseLite[ores.Length];
        for (int i = 0; i < ores.Length; i++)
        {
            NoisesOre[i] = new FastNoiseLite();
            NoisesOre[i].SetNoiseType(ores[i].NoiseSettings.NoiseType);
            NoisesOre[i].SetFrequency(ores[i].NoiseSettings.Frequency);

        }
    }
}
[Serializable]
public class NoiseOctaveSettings
{
    public FastNoiseLite.NoiseType NoiseType;
    public float Frequency = 0.2f;
    public float Amplitude = 1f;
}

