using UnityEngine;

public class TreeCreater : MonoBehaviour
{
    BlockType[] Blocks;

    public int Size_X, Size_Y, Size_Z;
    public Vector3Int position;
    public ChunkManager chunkManager;



    public void GenerateTree()
    {
        Blocks = new BlockType[Size_X * Size_Y * Size_Z];
        int index;
        int MedianX = Mathf.CeilToInt(Size_X/2);
        int MedianZ = Mathf.CeilToInt(Size_Z / 2);
        int MaxY = (int)(Mathf.CeilToInt(Size_Z / 2) * 1.5f);


        for (int y = 0; y < MaxY; y++)
        {
            index = MedianX + y * Size_X + MedianZ * Size_X * Size_Y;
            Blocks[index] = BlockType.Wood;
        }
        int radius = Size_Y - MaxY;

        for (int y = Mathf.FloorToInt(MaxY / 2); y < MaxY + radius; y++)
        {
            for (int x = MedianX - radius; x < MedianX + radius; x++)
            {
                for (int z = MedianZ - radius; z < MedianZ + radius; z++)
                {
                    index = x + y * Size_X + z * Size_X * Size_Y;

                    if (Blocks[index] != BlockType.Wood)
                    {
                        Blocks[index] = BlockType.Leaves;
                    }
                }
            }
        }
        Create();

    }

    [ContextMenu("test AddTestStructure()")]

    void Create()
    {
        ChunkDataObject TreeData = ScriptableObject.CreateInstance<ChunkDataObject>();

        TreeData.Blocks = Blocks;
        TreeData.Size_X = Size_X;
        TreeData.Size_Y = Size_Y;
        TreeData.Size_Z = Size_Z;
        chunkManager.AddStructure(position, TreeData);
    }

    public Vector3 endRay;
    public Vector3 startRay;
    public float radius;

    [ContextMenu("test AddTestStructure()")]
    public void GenerateRay()
    {
        Blocks = new BlockType[Size_X * Size_Y * Size_Z];
        int index;
        bool[] IsIntersectionRay = IntersectionFigure.IsIntersectionRayAndAllBlocksOnStructure(Size_X, Size_Y, Size_Z, startRay, endRay, radius);
        for (int z =  0; z < Size_Z; z++)
        {
            for (int y = 0; y < Size_Y; y++)
            {
                for (int x = 0; x < Size_X; x++)
                {
                    index = x + y * Size_X + z * Size_X * Size_Y;
                    if (IsIntersectionRay[index])
                        Blocks[index] = BlockType.Stone;
                }
            }
        }
        Create();

    }

}
