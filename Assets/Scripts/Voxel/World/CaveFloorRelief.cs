using System;

internal sealed class CaveFloorRelief
{
    private readonly int seed;

    private readonly int gridX;
    private readonly int gridZ;

    internal CaveFloorRelief(int seed, int entranceX, int entranceZ)
    {
        this.seed = seed;
        gridX = entranceX + 122 - 32;
        gridZ = entranceZ + 28 - 32;
    }

    // Sample in world space so overlapping chamber lobes and adjacent chunks agree.
    internal int Sample(int worldX, int worldZ, int floorY, out bool bridge)
    {
        int layer = unchecked(seed * 397 ^ floorY * 7919);
        float u = worldX + (layer & 1023);
        float v = worldZ + ((layer >> 10) & 1023);
        float folds = MathF.Sin(u * 0.145f + v * 0.067f)
                    + MathF.Sin(v * 0.184f - u * 0.052f)
                    + 0.45f * MathF.Sin((u - v) * 0.31f);
        int relief = (int)MathF.Round(folds * 2f);
        if (folds > 1.35f) relief += 2; // Rock shelves
        if (folds < -1.55f) relief -= 4; // Sinkholes

        // Each tapered rift and its approaches fit inside a 64-block cell.
        int cellX = (worldX - gridX) >> 6;
        int cellZ = (worldZ - gridZ) >> 6;
        int x = ((worldX - gridX) & 63) - 32;
        int z = ((worldZ - gridZ) & 63) - 32;
        uint key = unchecked((uint)(layer ^ cellX * 73856093 ^ cellZ * 19349663));
        key = unchecked((key ^ (key >> 16)) * 0x7feb352du);
        key ^= key >> 15;

        bridge = false;
        bool crossing = true;
        float width = 9f;
        float taper = 0.017f;
        // Keep both introductory crossings aligned with their tunnel mouths.
        if (cellX == 2 && cellZ == 1)
        {
            x += 4;
            z += 1;
        }
        else if (cellX != 0 || cellZ != 0)
        {
            if (key % 5 >= 2) return relief;
            crossing = ((key >> 7) & 3) != 0;
            width = 7 + ((key >> 9) & 3);
            float length = 17 + ((key >> 11) & 7);
            taper = width / (length * length);
            if ((key & 1) != 0) (x, z) = (z, x);
            x += (int)((key >> 1) & 7) - 4;
            z += (int)((key >> 4) & 7) - 4;
        }

        float bend = MathF.Sin(z * 0.23f + (key & 255)) * 2f;
        float across = MathF.Abs(x - bend);
        float distance = across + z * z * taper;
        if (distance < width)
        {
            // Return the bed even under the deck so the void continues through it.
            bridge = crossing && Math.Abs(z) <= 3;
            return -16 + (int)(distance * 0.48f);
        }

        if (!crossing) return relief;
        // Level both abutments and ease back into the surrounding hills.
        float ramp = Math.Max(Math.Abs(x) - 14, Math.Abs(z) - 4);
        return (int)MathF.Round(relief * Math.Clamp(ramp / 12f, 0f, 1f));
    }
}
