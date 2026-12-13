using System;
using System.Collections.Generic;
using static BlockType;

internal static class ResourceCatalog
{
    // Catalogue order is also the display order at the trader.
    private static readonly (BlockType type, string name, int price)[] Ores =
    {
        (Coal, "Уголь", 1),
        (Copper, "Медь", 2),
        (Tin, "Олово", 3),
        (Iron, "Железо", 4),
        (Silver, "Серебро", 6),
        (Gold, "Золото", 10),
        (Mithril, "Мифрил", 12),
        (Orichalcum, "Орихалк", 15),
        (Chlorophyte, "Хлорофит", 18),
        (Adamantine, "Адамантин", 22),
        (Demonite, "Демонит", 25),
        (Luminite, "Люминит", 30),
    };

    internal static IReadOnlyList<BlockType> OreTypes { get; } =
        Array.AsReadOnly(Array.ConvertAll(Ores, ore => ore.type));

    internal static int GetUnitPrice(BlockType type)
    {
        foreach (var ore in Ores)
            if (ore.type == type) return ore.price;
        return 0;
    }

    internal static string OreName(BlockType type)
    {
        foreach (var ore in Ores)
            if (ore.type == type) return ore.name;
        return type == Stone ? "Камень" : type.ToString();
    }

    internal static int IconIndex(BlockType type) => type.GetTextureIndex();
}
