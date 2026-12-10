using UnityEngine;

[CreateAssetMenu(fileName = "ChunkDataObject", menuName = "Scriptable Objects/ChunkDataObject")]
public class ChunkDataObject : ScriptableObject
{
    public BlockType[] Blocks;

    public int Size_X , Size_Y, Size_Z;

    public void UpdateData(int radius)
    {
        int size = radius * 2;
        Size_X = size;
        Size_Y = size;
        Size_Z = size;
        Blocks = new BlockType[size * size * size];
    }
}
public class OreData 
{
    public BlockType[] Blocks;

    public int Size_X, Size_Y, Size_Z;

    public OreData(int radius)
    {
        int size = radius * 2;
        Size_X = size;
        Size_Y = size;
        Size_Z = size;
        Blocks = new BlockType[size * size * size];
    }
}