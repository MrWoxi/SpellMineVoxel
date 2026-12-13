internal readonly struct OreLine
{
    internal readonly BlockType Ore;
    internal readonly int Cost;
    internal readonly int Owned;

    internal OreLine(BlockType ore, int cost, int owned)
        => (Ore, Cost, Owned) = (ore, cost, owned);
}
