using UnityEngine;

internal sealed class PlayerScanner
{
    private const float AimRange = 100f;
    private const float VoxelFaceInset = 0.01f;
    private readonly Transform player;
    private readonly Camera aimCamera;
    private readonly int aimMask;

    internal PlayerScanner(Transform player, Camera aimCamera)
    {
        this.player = player;
        this.aimCamera = aimCamera;
        aimMask = Physics.DefaultRaycastLayers & ~LayerMask.GetMask("Player", "Spells", "Particles");
    }

    internal bool HasCamera => aimCamera != null;
    internal bool HasExpedition => TerrainGenerator.Main != null && !ExpeditionFinale.Won;

    internal (int floor, Vector3 heading, int distance) Scan()
    {
        TerrainGenerator terrain = TerrainGenerator.Main;
        var position = player.position;
        var toCore = terrain.CorePosition - position;
        return (terrain.DepthFloor(position.y), player.InverseTransformDirection(toCore),
            Mathf.RoundToInt(toCore.magnitude));
    }

    internal float? GetAimedBreakChance(int power, out bool isCore)
    {
        isCore = false;
        Ray aim = aimCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f));
        if (!Physics.Raycast(aim, out RaycastHit hit, AimRange, aimMask, QueryTriggerInteraction.Ignore))
            return null;

        if (hit.collider.TryGetComponent<ExpeditionCore>(out _))
        {
            isCore = true;
            return power >= ExpeditionFinale.RequiredLevel ? 1f : 0f;
        }

        ChunkManager chunks = ChunkManager.Main;
        if (chunks == null || !hit.collider.TryGetComponent<ChunkRendererAsync>(out _)) return null;

        // Step inside the face to select the solid voxel even at a chunk boundary.
        Vector3 point = hit.point - hit.normal * VoxelFaceInset;
        if (!chunks.TryGetBlock(point, out var type)) return null;
        return type switch
        {
            BlockType.Air or BlockType.Error => null,
            BlockType.Bedrock => 0f,
            _ => ChunkManager.BreakChance(power, chunks.HardnessAt(Mathf.Floor(point.y)))
        };
    }
}
