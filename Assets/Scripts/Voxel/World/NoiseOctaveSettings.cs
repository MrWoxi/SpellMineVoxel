using System;

[Serializable]
public class NoiseOctaveSettings
{
    public FastNoiseLite.NoiseType NoiseType;
    public float Frequency = 0.2f;
    public float Amplitude = 1f;
}
