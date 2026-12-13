using System;
using UnityEngine;

internal sealed class CaveGenerator
{
    internal static readonly Vector2Int ApproachOffset = new Vector2Int(-12, -9);

    private const int ChunkSize = ChunkData.ChunkSize;
    private const int CellSpacing = 164;
    private const int LayerSpacing = 64;
    private const int LastLayer = 2; // Deep layers 0..2 are floors 3..5.
    private const int HorizontalJitter = 9;
    private const int VerticalJitter = 5;
    private const int ChamberReach = 49;
    private const int ChamberHeight = 42;
    private const int PassageReach = 33;
    private const int PassageHeight = 14;
    private const float CeilingVariation = 0.42f;
    private const float WallVariation = 0.25f;

    private readonly uint seed;
    private readonly FastNoiseLite wallNoise;
    private readonly Volume[] entryChambers;
    private readonly Route[] entryRoutes;
    private readonly Vector3Int deepAnchor;
    private readonly Vector3Int coreLanding;
    internal Vector3 CorePosition => coreLanding + new Vector3(0.5f, 2f, 0.5f);
    internal int BedrockTop => deepAnchor.y - LastLayer * LayerSpacing - LayerSpacing / 2;
    private readonly float entryBoundary, lowerBoundary, deepBoundary;

    // Change floor halfway along the vertical drop between successive halls.
    internal int FloorAt(float y)
    {
        if (y > entryBoundary) return 0;
        if (y > lowerBoundary) return 1;
        if (y > deepBoundary) return 2;
        if (y > FloorBoundary(4)) return 3;
        return y > FloorBoundary(5) ? 4 : 5;
    }

    internal float FloorBoundary(int floor) => floor switch
    {
        1 => entryBoundary,
        2 => lowerBoundary,
        3 => deepBoundary,
        4 or 5 => deepAnchor.y - (floor - 3.5f) * LayerSpacing,
        _ => throw new ArgumentOutOfRangeException(nameof(floor))
    };

    internal CaveGenerator(int worldSeed, Vector3Int entranceSurface, int approachSurfaceY)
    {
        seed = unchecked((uint)worldSeed);
        wallNoise = new FastNoiseLite(unchecked((int)Mix(seed)));
        wallNoise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
        wallNoise.SetFrequency(0.078f);

        int entranceX = entranceSurface.x + ApproachOffset.x;
        int entranceZ = entranceSurface.z + ApproachOffset.y;
        int firstFloor = Math.Clamp(entranceSurface.y, approachSurfaceY - 12, approachSurfaceY) - 58;
        int drop = approachSurfaceY - firstFloor;
        Vector3Int At(int x, int depth, int z) => new Vector3Int(entranceX + x, firstFloor + depth, entranceZ + z);
        Vector3Int Approach(int x, int z) => At(x, drop - drop * Math.Min(x, 78) / 78, z);

        Vector3Int hall = At(122, 0, 28);
        Vector3Int lowerHall = At(246, -38, 91);
        Vector3Int westPocket = At(99, -4, -59);
        Vector3Int lowerPocket = At(228, -44, 163);
        deepAnchor = At(390, -99, 34);
        // Follow the same two downhill edges as the player leaving the third hall.
        Vector2Int cell = Vector2Int.zero;
        for (int layer = 0; layer < LastLayer; layer++)
            cell = DownhillCell(cell.x, cell.y, layer, NodeKey(cell.x, cell.y, layer));
        coreLanding = NodeFloor(cell.x, cell.y, LastLayer, NodeKey(cell.x, cell.y, LastLayer));
        entryBoundary = (approachSurfaceY + hall.y) * 0.5f;
        lowerBoundary = (hall.y + lowerHall.y) * 0.5f;
        deepBoundary = (lowerHall.y + deepAnchor.y) * 0.5f;

        uint shape = Mix(seed ^ 0x7f4a7c15u);
        float angle = 0.23f + Next(ref shape, -12, 12) * 0.011f;
        Vector3Int pillar = Offset(hall, 8, 0, 10);
        entryChambers = new[]
        {
            new Volume(Offset(hall, -5, 15, -3), 38, 24, 25, angle, hall.y, pillar),
            new Volume(Offset(hall, 29, 20, 13), 34, 24, 28, angle + 0.23f, hall.y, pillar),
            new Volume(Offset(hall, -26, 13, -11), 32, 19, 20, angle - 0.36f, hall.y, pillar),
            new Volume(Offset(hall, -21, 12, 25), 21, 16, 20, angle + 0.91f, hall.y, pillar),
            new Volume(Offset(hall, 24, 8, -24), 19, 13, 17, angle - 0.52f, hall.y, pillar),
            new Volume(Offset(lowerHall, 0, 12, 0), 30, 19, 28, angle + 1.12f, lowerHall.y),
            new Volume(Offset(lowerHall, 15, 11, 14), 20, 16, 24, angle + 1.49f, lowerHall.y),
            new Volume(Offset(lowerHall, -21, 7, -9), 20, 13, 17, angle - 0.40f, lowerHall.y),
            new Volume(Offset(westPocket, 0, 5, 0), 11, 10, 10, angle, westPocket.y),
            new Volume(Offset(lowerPocket, 0, 6, 0), 15, 12, 10, angle + 0.66f, lowerPocket.y)
        };

        // The north and south routes share chambers, with rock separating their middle sections.
        entryRoutes = new[]
        {
            new Route(true, Mix(seed), true,
                Approach(0, 0), Approach(10, 2), Approach(23, 8), Approach(39, 2),
                Approach(52, -10), Approach(63, -4), Approach(78, -13), At(94, 0, 0), At(111, 0, 25)),
            new Route(true, Mix(seed ^ 1u), false,
                At(145, 0, 46), At(162, 0, 48), At(179, -13, 50), At(190, -23, 76),
                At(201, -33, 68), At(207, -38, 75), At(225, -38, 99), At(234, -38, 91), lowerHall),
            new Route(true, Mix(seed ^ 2u), false,
                At(144, 0, 9), At(169, 0, -9), At(191, -5, -2), At(212, -16, -24),
                At(228, -28, -7), At(238, -38, 15)),
            new Route(false, Mix(seed ^ 7u), false,
                At(233, -37, 10), At(238, -38, 15), At(233, -38, 38), At(247, -38, 57), At(249, -38, 77)),
            new Route(false, Mix(seed ^ 3u), false,
                At(101, 0, 17), At(103, 0, -5), At(91, 0, -21), At(110, -4, -38), westPocket),
            new Route(false, Mix(seed ^ 4u), false,
                At(235, -38, 99), At(243, -38, 118), At(216, -42, 139), lowerPocket),
            new Route(true, Mix(seed ^ 5u), false,
                At(264, -38, 94), At(276, -38, 89), At(292, -54, 100), At(311, -72, 81),
                At(330, -91, 86), At(338, -99, 67), At(361, -99, 57), At(375, -99, 45), deepAnchor)
        };
    }

    internal int CarveChunk(BlockType[] blocks, Vector3Int origin, int solidCount)
    {
        if (solidCount == 0) return 0;

        foreach (Volume chamber in entryChambers)
            CarveVolume(blocks, origin, chamber, ref solidCount);
        foreach (Route route in entryRoutes)
        {
            if (route.Bounds.Overlaps(origin))
                CarveRoute(blocks, origin, route.Points, route.AlongX, route.Key, route.IsEntrance, ref solidCount);
        }

        // Each cell owns its outgoing tunnels. Include sources whose neighbours may be inside the chunk.
        const int horizontalReach = CellSpacing + HorizontalJitter + PassageReach;
        int lastY = origin.y + ChunkSize - 1;
        int firstLayer = Math.Max(0, CeilDivide(deepAnchor.y - lastY - LayerSpacing - VerticalJitter, LayerSpacing));
        int lastLayer = Math.Min(LastLayer, FloorDivide(deepAnchor.y - origin.y + VerticalJitter + ChamberHeight, LayerSpacing));
        if (firstLayer > lastLayer) return solidCount;

        int firstX = CeilDivide(origin.x - deepAnchor.x - horizontalReach, CellSpacing);
        int lastX = FloorDivide(origin.x + ChunkSize - 1 - deepAnchor.x + horizontalReach, CellSpacing);
        int firstZ = CeilDivide(origin.z - deepAnchor.z - horizontalReach, CellSpacing);
        int lastZ = FloorDivide(origin.z + ChunkSize - 1 - deepAnchor.z + horizontalReach, CellSpacing);

        for (int layer = firstLayer; layer <= lastLayer; layer++)
        for (int z = firstZ; z <= lastZ; z++)
        for (int x = firstX; x <= lastX; x++)
        {
            // Reserve the approach to the deep entrance from intersecting shallow tunnels.
            if (layer == 0 && x < 0) continue;

            uint key = NodeKey(x, z, layer);
            Vector3Int floor = NodeFloor(x, z, layer, key);
            if (new Bounds(Offset(floor, -ChamberReach, 0, -ChamberReach),
                Offset(floor, ChamberReach, ChamberHeight, ChamberReach)).Overlaps(origin))
                CarveDeepChamber(blocks, origin, floor, key, ref solidCount);

            if (layer < LastLayer)
            {
                var next = DownhillCell(x, z, layer, key);
                Vector3Int lowerFloor = NodeFloor(next.x, next.y, layer + 1, NodeKey(next.x, next.y, layer + 1));
                CarveDeepRoute(blocks, origin, floor, lowerFloor, Mix(key ^ 0xe7dcb16fu), ref solidCount);
            }

            // Only own edges in one horizontal direction to avoid drawing two tunnels for the same pair.
            if ((key >> 8) % 100 < 53)
            {
                var side = Displacement((int)((key >> 16) % 4));
                Vector3Int sideFloor = NodeFloor(x + side.x, z + side.y, layer,
                    NodeKey(x + side.x, z + side.y, layer));
                CarveDeepRoute(blocks, origin, floor, sideFloor, Mix(key ^ 0x65d200ceu), ref solidCount);
            }
        }

        // Protect the landing even where another tunnel crosses underneath it.
        Vector3Int local = coreLanding - origin;
        for (int z = Math.Max(0, local.z - 3); z <= Math.Min(ChunkSize - 1, local.z + 3); z++)
        for (int y = Math.Max(0, local.y - 1); y <= Math.Min(ChunkSize - 1, local.y + 5); y++)
        for (int x = Math.Max(0, local.x - 3); x <= Math.Min(ChunkSize - 1, local.x + 3); x++)
        {
            int index = x + ChunkSize * (y + ChunkSize * z);
            if (blocks[index] != BlockType.Air) solidCount--;
            blocks[index] = y < local.y ? BlockType.Bedrock : BlockType.Air;
            if (blocks[index] != BlockType.Air) solidCount++;
        }
        return solidCount;
    }

    private static Vector2Int DownhillCell(int x, int z, int layer, uint key) =>
        new Vector2Int(x, z) + Displacement((int)(key % (layer == 0 && x == 0 ? 4 : 8)));

    private uint NodeKey(int x, int z, int layer) => unchecked(Mix(seed ^
        (uint)x * 0x9e3779b9u ^ (uint)z * 0xc2b2ae35u ^ (uint)layer * 0x85ebca6bu));

    private Vector3Int NodeFloor(int x, int z, int layer, uint key)
    {
        if (x == 0 && z == 0 && layer == 0) return deepAnchor;

        return Offset(deepAnchor,
            x * CellSpacing + Next(ref key, -HorizontalJitter, HorizontalJitter),
            -layer * LayerSpacing + Next(ref key, -VerticalJitter, VerticalJitter),
            z * CellSpacing + Next(ref key, -HorizontalJitter, HorizontalJitter));
    }

    private static Vector2Int Displacement(int index) => index switch
    {
        0 => new Vector2Int(1, 0),
        1 => new Vector2Int(0, 1),
        2 => new Vector2Int(1, 1),
        3 => new Vector2Int(1, -1),
        4 => new Vector2Int(-1, 0),
        5 => new Vector2Int(0, -1),
        6 => new Vector2Int(-1, 1),
        _ => new Vector2Int(-1, -1)
    };

    private void CarveDeepChamber(BlockType[] blocks, Vector3Int origin, Vector3Int floor, uint key,
        ref int solidCount)
    {
        float angle = Next(ref key, 0, 628) * 0.01f;
        float cos = MathF.Cos(angle);
        float sin = MathF.Sin(angle);
        int radius = Next(ref key, 19, 30);
        int height = Next(ref key, 12, 22);
        int wingOffset = Next(ref key, 14, 21);
        Vector3Int? pillar = (key & 3) == 0
            ? Offset(floor, 7, 0, 8)
            : null;
        var center = new Volume(Offset(floor, 0, height / 2, 0),
            radius, height, Next(ref key, 17, 26), angle, floor.y, pillar);
        var wing = new Volume(Offset(floor, (int)(cos * wingOffset), Next(ref key, 6, 13), (int)(sin * wingOffset)),
            Next(ref key, 14, 23), Next(ref key, 12, 20), Next(ref key, 12, 20), angle + 0.31f, floor.y, pillar);
        var pocket = new Volume(Offset(floor, (int)(sin * wingOffset), Next(ref key, 5, 9), (int)(-cos * wingOffset)),
            Next(ref key, 12, 18), Next(ref key, 9, 14), Next(ref key, 10, 17), angle - 0.61f, floor.y, pillar);

        CarveVolume(blocks, origin, center, ref solidCount);
        CarveVolume(blocks, origin, wing, ref solidCount);
        CarveVolume(blocks, origin, pocket, ref solidCount);
    }

    private void CarveVolume(BlockType[] blocks, Vector3Int origin, Volume volume, ref int solidCount)
    {
        if (!volume.Bounds.Overlaps(origin)) return;

        int minX = Math.Max(0, volume.Bounds.Min.x - origin.x);
        int maxX = Math.Min(ChunkSize - 1, volume.Bounds.Max.x - origin.x);
        int minY = Math.Max(0, volume.Bounds.Min.y - origin.y);
        int maxY = Math.Min(ChunkSize - 1, volume.Bounds.Max.y - origin.y);
        int minZ = Math.Max(0, volume.Bounds.Min.z - origin.z);
        int maxZ = Math.Min(ChunkSize - 1, volume.Bounds.Max.z - origin.z);
        Vector3Int? pillar = volume.Pillar;

        for (int z = minZ; z <= maxZ; z++)
        {
            int worldZ = origin.z + z;
            int dz = worldZ - volume.Center.z;
            float zTerm = dz * dz * volume.ZWeight;
            float cross = dz * volume.CrossWeight;
            for (int y = minY; y <= maxY; y++)
            {
                int worldY = origin.y + y;
                int dy = worldY - volume.Center.y;
                float yzTerm = zTerm + dy * dy * volume.YWeight;
                float variation = dy > 0 ? CeilingVariation : WallVariation;
                float maxDistance = 1f + variation;
                float innerDistance = 1f - variation;
                float pillarShift = Math.Clamp((worldY - volume.Bounds.Min.y) * 0.12f - 2f, -2f, 4f);
                bool nearPillar = pillar.HasValue && Math.Abs(worldZ - pillar.Value.z) <= 12;
                float pillarZ = nearPillar ? (worldZ - pillar.Value.z + pillarShift * 0.4f) / 10f : 0f;
                float pillarWidth = 6f + Math.Max(0, 9 - (worldY - volume.Bounds.Min.y)) * 0.32f;
                int index = Index.GetIndex(minX, y, z);
                for (int x = minX; x <= maxX; x++, index++)
                {
                    if (blocks[index] != BlockType.Stone) continue;

                    int worldX = origin.x + x;
                    int dx = worldX - volume.Center.x;
                    float distance = yzTerm + dx * (dx * volume.XWeight + cross);
                    if (distance >= maxDistance) continue;
                    if (nearPillar)
                    {
                        float pillarX = (worldX - pillar.Value.x - pillarShift) / pillarWidth;
                        if (pillarX * pillarX + pillarZ * pillarZ < 1f) continue;
                    }
                    if (distance > innerDistance &&
                        distance >= 1f + variation * wallNoise.GetNoise(worldX, worldY, worldZ))
                        continue;

                    blocks[index] = BlockType.Air;
                    solidCount--;
                }
            }
        }
    }

    private static void CarveDeepRoute(BlockType[] blocks, Vector3Int origin, Vector3Int start, Vector3Int end,
        uint key, ref int solidCount)
    {
        if (!new Bounds(start, end).Expanded(PassageReach, 0, PassageHeight).Overlaps(origin)) return;

        bool alongX = Math.Abs(end.x - start.x) >= Math.Abs(end.z - start.z);
        int alongStart = Along(start, alongX);
        int acrossStart = Across(start, alongX);
        int run = Along(end, alongX) - alongStart;
        int length = Math.Abs(run);
        int acrossRun = Across(end, alongX) - acrossStart;
        int side = (key & 1) == 0 ? 1 : -1;
        int rise = end.y - start.y;
        int change = Math.Abs(rise);
        int direction = Math.Sign(rise);
        // Leave level landings at both rooms and vary the grade within one voxel per slice.
        int earlyRun = length * 2 / 5 - length / 5;
        int middleRun = length * 3 / 5 - length * 2 / 5;
        int lateRun = length * 4 / 5 - length * 3 / 5;
        int early = Math.Clamp(change / 3 + Next(ref key, -4, 4),
            Math.Max(0, change - middleRun - lateRun), Math.Min(change, earlyRun));
        int late = Math.Clamp(change * 2 / 3 + Next(ref key, -4, 4),
            Math.Max(early, change - lateRun), Math.Min(change, early + middleRun));
        Span<Vector3Int> knots = stackalloc Vector3Int[6];
        knots[0] = start;
        knots[5] = end;
        for (int i = 1; i < 5; i++)
        {
            int bend = side * Next(ref key, 12, 24);
            int along = alongStart + run * i / 5;
            int across = acrossStart + acrossRun * i / 5 + bend;
            int y = start.y + direction * (i == 1 ? 0 : i == 2 ? early : i == 3 ? late : change);
            knots[i] = alongX ? new Vector3Int(along, y, across) : new Vector3Int(across, y, along);
            side = -side;
        }

        CarveRoute(blocks, origin, knots, alongX, key, false, ref solidCount);
    }

    private static void CarveRoute(BlockType[] blocks, Vector3Int origin, ReadOnlySpan<Vector3Int> points,
        bool alongX, uint key, bool entrance, ref int solidCount)
    {
        int originAlong = Along(origin, alongX);
        int originAcross = Across(origin, alongX);
        int pathStart = Along(points[0], alongX);
        for (int i = 1; i < points.Length; i++)
        {
            Vector3Int start = points[i - 1];
            Vector3Int end = points[i];
            int startAlong = Along(start, alongX);
            int endAlong = Along(end, alongX);
            int startAcross = Across(start, alongX);
            int endAcross = Across(end, alongX);
            int first = Math.Max(originAlong, Math.Min(startAlong, endAlong));
            int last = Math.Min(originAlong + ChunkSize - 1, Math.Max(startAlong, endAlong));
            int length = Math.Abs(endAlong - startAlong);
            if (first > last || Math.Max(startAcross, endAcross) + 8 < originAcross ||
                Math.Min(startAcross, endAcross) - 8 >= originAcross + ChunkSize ||
                Math.Min(start.y, end.y) >= origin.y + ChunkSize ||
                Math.Max(start.y, end.y) + PassageHeight + (entrance ? 12 : 0) < origin.y)
                continue;

            for (int along = first; along <= last; along++)
            {
                int step = Math.Abs(along - startAlong);
                float t = (float)step / length;
                int floor = start.y + FloorDivide((end.y - start.y) * step, length);
                int localStart = startAcross - originAcross;
                float center = (endAcross - startAcross) * t;
                int distance = Math.Abs(along - pathStart);
                int widthWave = (distance + (int)(key & 15)) % 33;
                int heightWave = (distance + (int)((key >> 8) & 31)) % 43;
                float radius = 4f + Math.Min(widthWave, 33 - widthWave) * 0.20f;
                int height = 7 + Math.Min(heightWave, 43 - heightWave) / 3;
                int openCut = entrance ? Math.Max(0, 12 - (distance + 1) / 2) : 0;
                int minAcross = Math.Max(0, localStart + (int)Math.Ceiling(center - radius));
                int maxAcross = Math.Min(ChunkSize - 1, localStart + (int)Math.Floor(center + radius));
                int minY = Math.Max(0, floor - origin.y);

                for (int across = minAcross; across <= maxAcross; across++)
                {
                    float sideways = (across - localStart - center) / radius;
                    int arch = height - (int)(height * 0.61f * sideways * sideways);
                    int maxY = Math.Min(ChunkSize - 1, floor - origin.y + arch + openCut - 1);
                    int x = alongX ? along - originAlong : across;
                    int z = alongX ? across : along - originAlong;
                    for (int y = minY; y <= maxY; y++)
                    {
                        int index = Index.GetIndex(x, y, z);
                        BlockType block = blocks[index];
                        if (block != BlockType.Stone && (!entrance ||
                            (block != BlockType.Grass && block != BlockType.Ground && block != BlockType.Snow)))
                            continue;

                        blocks[index] = BlockType.Air;
                        solidCount--;
                    }
                }
            }
        }
    }

    private readonly struct Volume
    {
        internal readonly Vector3Int Center;
        internal readonly Vector3Int? Pillar;
        internal readonly Bounds Bounds;
        internal readonly float XWeight;
        internal readonly float YWeight;
        internal readonly float ZWeight;
        internal readonly float CrossWeight;

        internal Volume(Vector3Int center, int rx, int ry, int rz, float angle, int floor, Vector3Int? pillar = null)
        {
            Center = center;
            Pillar = pillar;
            float cos = MathF.Cos(angle);
            float sin = MathF.Sin(angle);
            float xWeight = 1f / (rx * rx);
            float zWeight = 1f / (rz * rz);
            XWeight = cos * cos * xWeight + sin * sin * zWeight;
            ZWeight = sin * sin * xWeight + cos * cos * zWeight;
            CrossWeight = 2f * cos * sin * (xWeight - zWeight);
            YWeight = 1f / (ry * ry);

            // The interval includes the maximum positive noise displacement and the horizontal rotation.
            float expansion = MathF.Sqrt(1f + CeilingVariation);
            int x = (int)Math.Ceiling(expansion * MathF.Sqrt(rx * rx * cos * cos + rz * rz * sin * sin));
            int z = (int)Math.Ceiling(expansion * MathF.Sqrt(rx * rx * sin * sin + rz * rz * cos * cos));
            int y = (int)Math.Ceiling(expansion * ry);
            Bounds = new Bounds(Offset(center, -x, Math.Max(floor - center.y, -y), -z), Offset(center, x, y, z));
        }
    }

    private sealed class Route
    {
        internal readonly bool AlongX;
        internal readonly uint Key;
        internal readonly bool IsEntrance;
        internal readonly Vector3Int[] Points;
        internal readonly Bounds Bounds;

        internal Route(bool alongX, uint key, bool isEntrance, params Vector3Int[] points)
        {
            AlongX = alongX;
            Key = key;
            Points = points;
            IsEntrance = isEntrance;
            var bounds = new Bounds(points[0], points[0]);
            foreach (Vector3Int point in points)
                bounds = new Bounds(bounds.Min, point, bounds.Max);
            Bounds = bounds.Expanded(8, 0, PassageHeight + (isEntrance ? 12 : 0));
        }
    }

    private readonly struct Bounds
    {
        internal readonly Vector3Int Min;
        internal readonly Vector3Int Max;

        internal Bounds(Vector3Int a, Vector3Int b)
        {
            Min = new Vector3Int(Math.Min(a.x, b.x), Math.Min(a.y, b.y), Math.Min(a.z, b.z));
            Max = new Vector3Int(Math.Max(a.x, b.x), Math.Max(a.y, b.y), Math.Max(a.z, b.z));
        }

        internal Bounds(Vector3Int min, Vector3Int point, Vector3Int max)
        {
            Min = new Vector3Int(Math.Min(min.x, point.x), Math.Min(min.y, point.y), Math.Min(min.z, point.z));
            Max = new Vector3Int(Math.Max(max.x, point.x), Math.Max(max.y, point.y), Math.Max(max.z, point.z));
        }

        internal Bounds Expanded(int sides, int below, int above) =>
            new Bounds(Offset(Min, -sides, -below, -sides), Offset(Max, sides, above, sides));

        internal bool Overlaps(Vector3Int origin) =>
            Max.x >= origin.x && Min.x < origin.x + ChunkSize &&
            Max.y >= origin.y && Min.y < origin.y + ChunkSize &&
            Max.z >= origin.z && Min.z < origin.z + ChunkSize;
    }

    private static int Along(Vector3Int point, bool alongX) => alongX ? point.x : point.z;
    private static int Across(Vector3Int point, bool alongX) => alongX ? point.z : point.x;
    private static Vector3Int Offset(Vector3Int point, int x, int y, int z) =>
        new Vector3Int(point.x + x, point.y + y, point.z + z);
    private static int FloorDivide(int value, int divisor) =>
        value / divisor - (value % divisor < 0 ? 1 : 0);
    private static int CeilDivide(int value, int divisor) =>
        value / divisor + (value % divisor > 0 ? 1 : 0);

    private static int Next(ref uint state, int min, int max)
    {
        state = unchecked(state + 0x9e3779b9u);
        return min + (int)(Mix(state) % (uint)(max - min + 1));
    }

    private static uint Mix(uint value)
    {
        unchecked
        {
            value = (value ^ (value >> 16)) * 0x85ebca6bu;
            value = (value ^ (value >> 13)) * 0xc2b2ae35u;
            return value ^ (value >> 16);
        }
    }
}
