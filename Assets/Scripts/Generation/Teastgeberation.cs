using UnityEngine;

public class Teastgeberation : MonoBehaviour
{
   [SerializeField] private ChunkDataObject[] DataObjects;
   [SerializeField] private Vector3Int[] Positions;
   [SerializeField] private ChunkManager chunkManager;


    [ContextMenu("Add Structure")]
    public void addStructure()
    {
        for(int i = 0; i < DataObjects.Length; i++)
        {
            chunkManager.AddStructure(Positions[i], DataObjects[i]);
        }
    }
}
