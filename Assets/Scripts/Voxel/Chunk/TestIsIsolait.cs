using System.Collections.Generic;
using static Index;
public static class TestIsIsolait
{
    public static Int3[] neighbor = new Int3[]
{
        new Int3(1,0,0),
        new Int3(-1,0,0),
        new Int3(0,1,0),
        new Int3(0,-1,0),
        new Int3(0,0,1),
        new Int3(0,0,-1),

};

    public static bool[] TestIsIsolate(ChunkData chunkData)
    {
        bool[] BlocksIsolate = new bool[ChunkData.CountBloks];
        bool[] visited = new bool[ChunkData.CountBloks];


        Queue<int> queue = new Queue<int>();
        for (int z = 0; z < ChunkData.ChunkSize; z++)
        {
            for (int x = 0; x < ChunkData.ChunkSize; x++)
            {
                int index = GetIndex(x, 0, z);
                if (chunkData.Blocks[index] != BlockType.Air && !visited[index])
                {
                    visited[index] = true;
                    queue.Enqueue(index);

                }
            }
        }

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            XYZ(current, out int xL, out int yL, out int zL);

            foreach(Int3 vector in neighbor)
     
                    {
                        int xN = xL + vector.x;
                        int yN = yL + vector.y;
                        int zN = zL + vector.z;


                        if (xN < 0 || xN >= ChunkData.ChunkSize ||
                            yN < 0 || yN >= ChunkData.ChunkSize ||
                            zN < 0 || zN >= ChunkData.ChunkSize)
                            continue;

                        int index = GetIndex(xN, yN, zN);

                        if (chunkData.Blocks[index] != BlockType.Air && !visited[index])
                        {
                            visited[index] = true;
                            queue.Enqueue(index);
                        }
                    }
        }

        for (int x = 0; x < ChunkData.ChunkSize; x++)
            for (int y = 0; y < ChunkData.ChunkSize; y++)
                for (int z = 0; z < ChunkData.ChunkSize; z++)
                {
                    int index = GetIndex(x, y, z);

                    if (chunkData.Blocks[index] != BlockType.Air && !visited[index])
                    {
                        BlocksIsolate[index] = true;
                    }
                }

        return BlocksIsolate;
    }


}



public struct Int3
{
    public int x;
    public int y;
    public int z;

    public Int3(int _x, int _y, int _z)
    {
        x = _x;
        y = _y;
        z = _z;
    }
}

