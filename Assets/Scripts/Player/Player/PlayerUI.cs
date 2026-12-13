using System.Threading;
using TMPro;
using UnityEngine;

[DefaultExecutionOrder(1)]
[RequireComponent(typeof(PlayerStats))]
public class PlayerUI : MonoBehaviour
{
    private const float ExpeditionRefreshInterval = 0.08f;
    private const float AimRange = 100f;
    private const float VoxelFaceInset = 0.01f;

    [SerializeField] private TMP_FontAsset hudFont;

    private PlayerStats playerStats;
    private PlayerController playerController;
    private PlayerHudView hud;
    private Camera aimCamera;
    private int aimMask;
    private float nextExpeditionRefresh;

    private void Awake()
    {
        playerStats = GetComponent<PlayerStats>();
        playerController = GetComponent<PlayerController>();
        aimCamera = GetComponentInChildren<Camera>(true);
        aimMask = Physics.DefaultRaycastLayers & ~LayerMask.GetMask("Player", "Spells", "Particles");
    }

    private void OnEnable()
    {
        hud ??= new PlayerHudView(hudFont, playerController != null);
        hud.SetActive(true);
        nextExpeditionRefresh = 0f;

        playerStats.BlockCountsChanged += UpdateInventory;
        playerStats.CountCoinsUpdate += hud.SetCoins;
        playerStats.HpUpdate += hud.SetHealth;
        playerStats.ManaUpdate += hud.SetMana;
        playerStats.FlightStaminaUpdate += hud.SetFlightStamina;
        hud.SetFlightStamina(playerStats.FlightStamina, playerStats.MaxFlightStamina);

        UpdateInventory();
        hud.SetCoins(playerStats.SumCoins);
        hud.SetHealth(playerStats.Hp, playerStats.MaxHp);
        hud.SetMana(playerStats.Mana, playerStats.MaxMana);
    }

    private void LateUpdate()
    {
        TerrainGenerator terrain = TerrainGenerator.Main;
        bool showExpedition = playerController != null && terrain != null && !ExpeditionFinale.Won;
        hud.SetExpeditionActive(showExpedition);
        if (!showExpedition) return;

        bool showAim = aimCamera != null && playerController.isActiveAndEnabled && playerStats.Hp > 0f &&
            Time.timeScale > 0f && Cursor.lockState == CursorLockMode.Locked;
        hud.SetAimActive(showAim);
        if (Time.unscaledTime < nextExpeditionRefresh) return;
        nextExpeditionRefresh = Time.unscaledTime + ExpeditionRefreshInterval;

        int floor = terrain.DepthFloor(transform.position.y);
        int power = playerStats.DestructionLevel;
        hud.SetExpeditionStatus(floor, power);
        Vector3 toCore = terrain.CorePosition - transform.position;
        Vector3 heading = transform.InverseTransformDirection(toCore);
        hud.SetCoreBearing(heading, Mathf.RoundToInt(toCore.magnitude));

        if (showAim)
        {
            float? chance = GetAimedBreakChance(power, out bool isCore);
            hud.SetBreakChance(chance, isCore);
        }
    }

    private float? GetAimedBreakChance(int power, out bool isCore)
    {
        isCore = false;
        Ray aim = aimCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f));
        if (!Physics.Raycast(aim, out RaycastHit hit, AimRange, aimMask, QueryTriggerInteraction.Ignore))
            return null;

        if (hit.collider.TryGetComponent<ExpeditionFinale>(out _))
        {
            isCore = true;
            return power >= ExpeditionFinale.RequiredLevel ? 1f : 0f;
        }

        ChunkManager chunks = ChunkManager.Main;
        if (chunks == null || !hit.collider.TryGetComponent<ChunkRendererAsync>(out var chunk))
            return null;

        // The hit lies on the mesh face. Step inward to address the actual voxel.
        Vector3 localPoint = chunk.transform.InverseTransformPoint(hit.point - hit.normal * VoxelFaceInset);
        Vector3Int voxel = Vector3Int.FloorToInt(localPoint);
        if (voxel.x < 0 || voxel.y < 0 || voxel.z < 0 ||
            voxel.x >= ChunkData.ChunkSize || voxel.y >= ChunkData.ChunkSize || voxel.z >= ChunkData.ChunkSize)
            return null;

        ChunkData data = chunk.chunkData;
        if (data == null) return null;
        BlockType[] blocks = Volatile.Read(ref data.Blocks);
        if (blocks == null) return null;

        BlockType type = blocks[Index.GetIndex(voxel)];
        return type switch
        {
            BlockType.Air or BlockType.Error => null,
            BlockType.Bedrock => 0f,
            _ => ChunkManager.BreakChance(power, chunks.HardnessAt(data.ChunkPosition.y + voxel.y))
        };
    }

    private void OnDisable()
    {
        if (hud == null) return;
        playerStats.BlockCountsChanged -= UpdateInventory;
        playerStats.CountCoinsUpdate -= hud.SetCoins;
        playerStats.HpUpdate -= hud.SetHealth;
        playerStats.ManaUpdate -= hud.SetMana;
        playerStats.FlightStaminaUpdate -= hud.SetFlightStamina;
        hud.SetActive(false);
    }

    private void OnDestroy() => hud?.Destroy();

    private void UpdateInventory()
    {
        hud.SetInventory(playerStats);
        hud.SetMiningProgress(playerStats);
    }
}
