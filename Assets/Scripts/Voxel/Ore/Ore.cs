using System;
using UnityEngine;

[CreateAssetMenu(fileName = "Ore", menuName = "Scriptable Objects/Ore")]
public class Ore : ScriptableObject
{
        public BlockType BlockType;
        public int SellSize = 16;
        public int MinHeight = -100;
        public bool ExtendsToDepth;
        public int MaxHeight = 0;
        public int MinRadius = 1;
        public int MaxRadius = 10;
        public int Chance = 20;
        public float PlotnostiOre = 0.2f;
        public NoiseOctaveSettings NoiseSettings;
    
}
