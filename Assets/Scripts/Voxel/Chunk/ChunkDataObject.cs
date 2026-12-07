using UnityEngine;

[CreateAssetMenu(fileName = "ChunkDataObject", menuName = "Scriptable Objects/ChunkDataObject")]
public class ChunkDataObject : ScriptableObject
{
    public BlockType[] Blocks;

    public int Size_X , Size_Y, Size_Z;

}
