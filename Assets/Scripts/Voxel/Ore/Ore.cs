using UnityEngine;

[CreateAssetMenu(fileName = "Ore", menuName = "Scriptable Objects/Ore")]
public class Ore : ScriptableObject
{
        public BlockType BlockType;
        public int SellSize = 16;
        [Min(1)]
        [Tooltip("The first cave floor where this ore can appear. It remains available on every deeper floor.")]
        public int FirstCaveFloor = 1;
        public int MinRadius = 1;
        public int MaxRadius = 10;
        public int Chance = 20;
        public float PlotnostiOre = 0.2f;
        public NoiseOctaveSettings NoiseSettings;
    
}
