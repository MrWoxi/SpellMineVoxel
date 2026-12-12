using TMPro;
using UnityEngine;

[DefaultExecutionOrder(1)]
[RequireComponent(typeof(PlayerStats))]
public class PlayerUI : MonoBehaviour
{
    [SerializeField] private TMP_FontAsset hudFont;

    private PlayerStats playerStats;
    private PlayerHudView hud;

    private void Awake()
    {
        playerStats = GetComponent<PlayerStats>();
    }

    private void OnEnable()
    {
        hud ??= new PlayerHudView(hudFont, GetComponent<PlayerController>() != null);
        hud.SetActive(true);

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

    private void UpdateInventory() => hud.SetInventory(playerStats);
}
