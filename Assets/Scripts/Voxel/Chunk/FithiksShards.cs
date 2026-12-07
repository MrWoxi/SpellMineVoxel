using UnityEngine;

public class FithiksShards : MonoBehaviour
{
    public ChunkData chunkData = new ChunkData();

    ChunkData[,,] neighborChunkDatas = new ChunkData[3, 3, 3];
    uint[] Maski = new uint[ChunkData.ChunkSize * ChunkData.ChunkSize];

    private void Start()
    {
        GenerationBitMask();
    }
    void GenerationBitMask()
    {
        int index = -1;
        for(int z  = 0; z < ChunkData.ChunkSize; z++)
        {
            for (int y = 0; y < ChunkData.ChunkSize; y++)
            {
                uint mask = 0;
                for (int x = 0; x < ChunkData.ChunkSize; x++)
                {
                    index++;

                    if (chunkData.Blocks[index] != BlockType.Air)
                    {
                        mask |= 1u << x;
                    }

                }
                Maski[y + z * ChunkData.ChunkSize] = mask;
            }
        }
        Maski[0] = ~0u;

    }

    void ReGenerationBitMask()
    {

        for (int y = 0; y < ChunkData.ChunkSize - 1; y++)
        {
            uint mask = Maski[y];
            Maski[y + 1] &= mask;
        }

        for (int z = 0; z < ChunkData.ChunkSize - 1; z++)
        {
            for (int y = 0; y < ChunkData.ChunkSize; y++)
            {
                uint mask = Maski[y + z * ChunkData.ChunkSize];
                Maski[y + z * ChunkData.ChunkSize + ChunkData.ChunkSize] &= mask;
            }
        }

    }

}
