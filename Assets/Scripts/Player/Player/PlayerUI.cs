using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(1)]
[RequireComponent(typeof(PlayerStats))]
public class PlayerUI : MonoBehaviour
{
    private const float ExpeditionRefreshInterval = 0.08f;

    [SerializeField] private TMP_FontAsset hudFont;

    private PlayerStats playerStats;
    private PlayerController playerController;
    private PlayerHudView hud;
    private PlayerScanner scanner;
    private float nextExpeditionRefresh;
    private bool inventoryVisible;

    private void Awake()
    {
        playerStats = GetComponent<PlayerStats>();
        playerController = GetComponent<PlayerController>();
        scanner = new PlayerScanner(transform, GetComponentInChildren<Camera>(true));
    }

    private void OnEnable()
    {
        hud ??= new PlayerHudView(hudFont, playerController != null);
        hud.SetActive(true);
        nextExpeditionRefresh = 0f;

        playerStats.BlockCountsChanged += UpdateInventory;
        playerStats.CoinsChanged += hud.SetCoins;
        playerStats.HealthChanged += hud.SetHealth;
        playerStats.ManaChanged += hud.SetMana;
        playerStats.FlightStaminaChanged += hud.SetFlightStamina;
        hud.SetFlightStamina(playerStats.FlightStamina, playerStats.MaxFlightStamina);

        UpdateInventory();
        hud.SetCoins(playerStats.SumCoins);
        hud.SetHealth(playerStats.Hp, playerStats.MaxHp);
        hud.SetMana(playerStats.Mana, playerStats.MaxMana);
    }

    private void LateUpdate()
    {
        if (GameStateController.Current != GameState.Gameplay || playerStats.Hp <= 0f)
            SetInventoryVisible(false);
        else if (Keyboard.current?.rKey.wasPressedThisFrame == true)
            SetInventoryVisible(!inventoryVisible);

        bool showExpedition = playerController != null && scanner.HasExpedition;
        hud.SetExpeditionActive(showExpedition);
        if (!showExpedition) return;

        bool showAim = scanner.HasCamera && playerController.isActiveAndEnabled && playerStats.Hp > 0f &&
            Time.timeScale > 0f && Cursor.lockState == CursorLockMode.Locked;
        hud.SetAimActive(showAim);
        if (Time.unscaledTime < nextExpeditionRefresh) return;
        nextExpeditionRefresh = Time.unscaledTime + ExpeditionRefreshInterval;

        var (floor, heading, distance) = scanner.Scan();
        int power = playerStats.DestructionLevel;
        hud.SetExpeditionStatus(floor, power);
        hud.SetCoreBearing(heading, distance);

        if (showAim)
        {
            float? chance = scanner.GetAimedBreakChance(power, out bool isCore);
            hud.SetBreakChance(chance, isCore);
        }
    }

    private void OnDisable()
    {
        if (hud == null) return;
        SetInventoryVisible(false);
        playerStats.BlockCountsChanged -= UpdateInventory;
        playerStats.CoinsChanged -= hud.SetCoins;
        playerStats.HealthChanged -= hud.SetHealth;
        playerStats.ManaChanged -= hud.SetMana;
        playerStats.FlightStaminaChanged -= hud.SetFlightStamina;
        hud.SetActive(false);
    }

    private void OnDestroy() => hud?.Destroy();

    private void SetInventoryVisible(bool visible)
    {
        if (inventoryVisible == visible) return;
        inventoryVisible = visible;
        hud.SetInventoryVisible(visible);
    }

    private void UpdateInventory()
    {
        hud.SetInventory(playerStats);
        hud.SetMiningProgress(playerStats);
    }
}
