using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(PlayerStats))]
[DisallowMultipleComponent]
public sealed class PlayerInteraction : MonoBehaviour, IBackHandler
{
    [Header("Goblin Trader")]
    [SerializeField, Min(0.1f)] private float traderSpawnInterval = 30f;
    [SerializeField, Min(1f)] private float traderMinSpawnDistance = 5f;
    [SerializeField, Min(1f)] private float traderMaxSpawnDistance = 12f;
    [SerializeField, Min(1f)] private float traderNearbyDistance = 20f;
    [SerializeField, Min(1f)] private float traderDespawnDistance = 48f;
    [SerializeField, Min(0.1f)] private float traderInteractionDistance = 4f;
    [SerializeField, Min(0f)] private float traderLightIntensity = 0.3f;
    [SerializeField, Min(0.1f)] private float traderLightRange = 2.8f;

    private InputSystem_Actions inputActions;
    private TraderSpawner spawner;
    private PlayerStats stats;
    private Trader activeTrader;
    private TraderMenu menu;
    private bool menuOpen;

    private void Awake()
    {
        inputActions = new InputSystem_Actions();
        stats = GetComponent<PlayerStats>();
        spawner = new TraderSpawner(traderSpawnInterval, traderMinSpawnDistance, traderMaxSpawnDistance,
            traderNearbyDistance, traderDespawnDistance, traderInteractionDistance,
            traderLightIntensity, traderLightRange);
    }

    private void Start() => spawner.ScheduleTraderSpawn();

    private void OnEnable()
    {
        inputActions.Player.Interact.started += Toggle;
        inputActions.Player.Interact.Enable();
    }

    private void OnDisable()
    {
        inputActions.Player.Interact.started -= Toggle;
        inputActions.Player.Interact.Disable();
        CloseTraderMenu();
        if (menu != null) menu.SetHintVisible(false);
    }

    private void OnDestroy()
    {
        if (menu != null) Destroy(menu.gameObject);
        spawner?.Dispose();
        inputActions?.Dispose();
    }

    private bool CanTrade() => stats != null && stats.Hp > 0f && activeTrader != null &&
        activeTrader.CanInteract(stats, spawner.InteractionDistance) && activeTrader.HasGround();

    private void Update()
    {
        bool playing = GameStateController.Current == GameState.Gameplay && stats.Hp > 0f;
        spawner.Tick(transform.position, playing);
        if (menuOpen && (GameStateController.Current != GameState.Trading || !CanTrade())) CloseTraderMenu();
        bool nearby = playing && spawner.FindNearbyTrader(transform.position) != null;
        if (nearby && menu == null)
            menu = TraderMenu.Create(stats, CanTrade, CloseTraderMenu);
        if (menu != null) menu.SetHintVisible(nearby);
    }

    private void Toggle(InputAction.CallbackContext context)
    {
        if (menuOpen)
        {
            CloseTraderMenu();
            return;
        }

        if (GameStateController.Current != GameState.Gameplay) return;
        activeTrader = spawner.FindNearbyTrader(transform.position);
        if (!CanTrade()) return;
        if (menu == null)
            menu = TraderMenu.Create(stats, CanTrade, CloseTraderMenu);
        if (!menu.isActiveAndEnabled || !GameStateController.TryTrade(this)) return;
        menuOpen = true;
        menu.Show();
    }

    void IBackHandler.HandleBack()
    {
        if (!CanTrade() || menu == null || !menu.TryBackFromTree())
            CloseTraderMenu();
    }

    private void CloseTraderMenu()
    {
        if (!menuOpen) return;
        menuOpen = false;
        activeTrader = null;
        if (menu != null) menu.Hide();
        GameStateController.EndTrade(this);
    }
}
