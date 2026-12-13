internal static class WorldGenerationMath
{
    internal static int FloorDivide(int value, int divisor) =>
        value / divisor - (value % divisor < 0 ? 1 : 0);

    internal static int CeilDivide(int value, int divisor) =>
        value / divisor + (value % divisor > 0 ? 1 : 0);

    // 32-bit avalanche finalizer. Unsigned arithmetic is independent of the runtime's hash seed.
    internal static uint Mix(uint value)
    {
        unchecked
        {
            value = (value ^ (value >> 16)) * 0x85ebca6bu;
            value = (value ^ (value >> 13)) * 0xc2b2ae35u;
            return value ^ (value >> 16);
        }
    }
}
