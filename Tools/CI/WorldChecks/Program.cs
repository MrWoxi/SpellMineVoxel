using System;

CheckDivision();
CheckMix();
CheckIntroductoryCrossings();

Console.WriteLine("World generation checks passed (cell division, seed mixing and introductory cave crossings).");

static void CheckDivision()
{
    int[] divisors = [1, 2, 3, 7, 31, 32, 33, 64, 127, 256, int.MaxValue];
    int[] limits = [int.MinValue, int.MinValue + 1, int.MaxValue - 1, int.MaxValue];

    foreach (int divisor in divisors)
    {
        foreach (int value in limits)
            CheckDivisionAt(value, divisor);

        for (int cell = -32; cell <= 32; cell++)
        {
            long boundary = (long)cell * divisor;
            for (int offset = -1; offset <= 1; offset++)
            {
                long value = boundary + offset;
                if (value >= int.MinValue && value <= int.MaxValue)
                    CheckDivisionAt((int)value, divisor);
            }
        }
    }
}

static void CheckDivisionAt(int value, int divisor)
{
    decimal quotient = (decimal)value / divisor;
    int expectedFloor = (int)Math.Floor(quotient);
    int expectedCeiling = (int)Math.Ceiling(quotient);

    Equal(expectedFloor, WorldGenerationMath.FloorDivide(value, divisor), $"FloorDivide({value}, {divisor})");
    Equal(expectedCeiling, WorldGenerationMath.CeilDivide(value, divisor), $"CeilDivide({value}, {divisor})");
}

static void CheckMix()
{
    // These values protect existing world seeds from changes to the hash function.
    (uint Input, uint Expected)[] vectors =
    [
        (0u, 0x00000000u),
        (1u, 0x514e28b7u),
        (2u, 0x30f4c306u),
        (31u, 0x4af6b95bu),
        (32u, 0xaa4aa778u),
        (0x12345678u, 0xe37cd1bcu),
        (0x7fffffffu, 0xf9cc0ea8u),
        (0x80000000u, 0x6d3c65a0u),
        (uint.MaxValue, 0x81f16f39u),
    ];

    foreach (var (input, expected) in vectors)
        Equal(expected, WorldGenerationMath.Mix(input), $"Mix(0x{input:X8})");
}

static void CheckIntroductoryCrossings()
{
    const int entranceX = -160;
    const int entranceZ = 32;
    const int floorY = -48;
    int[] seeds = [-123, 0, 123];
    (int X, int Z)[] crossings = [(122, 28), (246, 91)];

    foreach (int seed in seeds)
    {
        var relief = new CaveFloorRelief(seed, entranceX, entranceZ);
        foreach (var (offsetX, offsetZ) in crossings)
        {
            int x = entranceX + offsetX;
            int z = entranceZ + offsetZ;

            // The rift bed continues beneath the deck and just beyond it on either side.
            for (int offset = -4; offset <= 4; offset++)
            {
                int height = relief.Sample(x, z + offset, floorY, out bool bridge);
                string sample = $"seed {seed}, floor {floorY}, position ({x}, {z + offset})";
                Equal(Math.Abs(offset) <= 3, bridge, $"Bridge at {sample}");
                if (height < -16 || height > -12)
                    throw new InvalidOperationException($"Rift bed at {sample} should be within [-16, -12], got {height}.");
            }

            int abutment = relief.Sample(x + 14, z, floorY, out bool abutmentBridge);
            Equal(false, abutmentBridge, $"Bridge at abutment for seed {seed}, position ({x + 14}, {z})");
            Equal(0, abutment, $"Height at abutment for seed {seed}, position ({x + 14}, {z})");
        }
    }
}

static void Equal<T>(T expected, T actual, string sample) where T : IEquatable<T>
{
    if (!expected.Equals(actual))
        throw new InvalidOperationException($"{sample} expected {expected}, got {actual}.");
}
