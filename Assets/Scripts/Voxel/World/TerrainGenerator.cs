using System;
using UnityEngine;

public class TerrainGenerator : Singleton<TerrainGenerator>
{
    public float BaseHeight;
    public NoiseOctaveSettings[] Octaves;

    [Serializable]
    public class NoiseOctaveSettings
    {
        public FastNoiseLite.NoiseType NoiseType;
        public float Frequency = 0.2f;
        public float Amplitude = 1f;
    }
    BlockType[] solidChunkVoxelData = new BlockType[ChunkData.CountBloks];
    float SumAmplitude = 0;
    int MinHeight = -1 * 8 * 32;
    private FastNoiseLite[] noiseOctaves;

    protected override void Awake()
    {
        base.Awake();
        if (Main != this) return;
        UpdateNoise();
    }

    public void UpdateNoise()
    {
        SumAmplitude = 0;
        noiseOctaves = new FastNoiseLite[Octaves.Length];
        for (int i = 0; i < Octaves.Length; i++)
        {
            noiseOctaves[i] = new FastNoiseLite();
            noiseOctaves[i].SetNoiseType(Octaves[i].NoiseType);
            noiseOctaves[i].SetFrequency(Octaves[i].Frequency);

        }

        for (int i = 0; i < Octaves.Length; i++)
        {
            SumAmplitude += Octaves[i].Amplitude;
        }
    }

    private void Start()
    {
        for (int i = 0; i < ChunkData.CountBloks; i++)
            solidChunkVoxelData[i] = BlockType.Stone;
    }

    public ChunkData GenerateChunkData(Vector3Int chunkPosition)
    {

        if (chunkPosition.y  > (SumAmplitude + 1) )
        {
            var ChunkAir = new BlockType[ChunkData.CountBloks];
            return new ChunkData(ChunkAir, chunkPosition, 0);
        }

        if (chunkPosition.y  < (SumAmplitude + 1) * -1 && chunkPosition.y > MinHeight)
        {
            var solidVoxels = new BlockType[ChunkData.CountBloks];
            Array.Copy(solidChunkVoxelData, solidVoxels, solidChunkVoxelData.Length);
            return new ChunkData(solidVoxels, chunkPosition, ChunkData.CountBloks);
        }

        float[,] worldHeightXZ = new float[ChunkData.ChunkSize, ChunkData.ChunkSize];
        for (int localX = 0; localX < ChunkData.ChunkSize; localX++)
        {
            float worldX = chunkPosition.x + localX;

            for (int localZ = 0; localZ < ChunkData.ChunkSize; localZ++)
            {
                float worldZ = chunkPosition.z + localZ;

                worldHeightXZ[localX, localZ] = GetHeight(worldX, worldZ);
            }
        }

        int CountNotAir = ChunkData.CountBloks;
        BlockType[] chunkBlocksData = new BlockType[ChunkData.CountBloks];
        int index = -1;
        for (int localZ = 0; localZ < ChunkData.ChunkSize; localZ++)
        {
            for (int localY = 0; localY < ChunkData.ChunkSize; localY++)
            {
                float worldY = chunkPosition.y + localY;

                for (int localX = 0; localX < ChunkData.ChunkSize; localX++)
                {
                    index++;
                    float worldHeight = worldHeightXZ[localX, localZ];

                    if (worldHeight > 32 && worldHeight - worldY > -1 && worldHeight - worldY < 0)
                    {
                        chunkBlocksData[index] = BlockType.Snow;

                    }
                    else if (worldHeight - worldY <= 1 && worldHeight - worldY > 0)
                    {
                        chunkBlocksData[index] = BlockType.Grass;

                    }
                    else if (worldHeight - worldY <= 4 && worldHeight - worldY > 0)
                    {
                        chunkBlocksData[index] = BlockType.Ground;

                    }
                    else if (worldY < worldHeight && worldY > MinHeight)
                    {
                        chunkBlocksData[index] = BlockType.Stone;

                    }
                    else if (worldY == MinHeight)
                    {
                        chunkBlocksData[index] = BlockType.Bedrock;
                    }
                    else
                    {
                        CountNotAir--;
                        chunkBlocksData[index] = BlockType.Air;
                    }
                }
            }
        }
        return new ChunkData(chunkBlocksData, chunkPosition, CountNotAir);
    }

    private float GetHeight(float worldX, float worldZ)
    {
        float height = 0;
        for (int i = 0; i < Octaves.Length; i++)
        {
            float noise = noiseOctaves[i].GetNoise(worldX, worldZ);
            height +=  noise * noise * Octaves[i].Amplitude / 2;
        }
        return height + BaseHeight;
    }
}


