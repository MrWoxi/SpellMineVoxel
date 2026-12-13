using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(PlayerStats))]
public class PlayerWandInput : MonoBehaviour
{
    [SerializeField] private WandAnimator wandAnimator;

    [Header("Spell Cast")]
    [SerializeField, Min(0f)] private float fireballCastDelay = 0.08f;
    [SerializeField, Min(0f)] private float stoneCastDelay = 0.06f;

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
    private PlayerStats stats;
    private PlayerController controller;
    private Rigidbody body;
    private WandEffect wandEffect;
    private readonly List<Workshop> traders = new();
    private Workshop activeTrader;
    private WorkshopMenu menu;
    private float nextTraderSpawnTime;
    private bool menuOpen;
    private int workshopEscapeHandledFrame = -1;
    private float previousTimeScale;
    private bool resumeController;
    private bool deathLocked;
    private CastInput leftCast;
    private CastInput rightCast;
    private bool IsAlive => !deathLocked && stats != null && stats.Hp > 0f;
    private bool CanCast => isActiveAndEnabled && IsAlive && Time.timeScale > 0f && !menuOpen &&
        wandEffect != null && wandEffect.isActiveAndEnabled;

    private struct CastInput
    {
        public bool Held;
        public bool Pressed;
        public double? ReleaseTime;
    }

    private void Awake()
    {
        inputActions = new InputSystem_Actions();
        stats = GetComponent<PlayerStats>();
        controller = GetComponent<PlayerController>();
        body = GetComponent<Rigidbody>();
        if (wandAnimator == null)
            wandAnimator = GetComponentInChildren<WandAnimator>();
        if (wandAnimator != null)
            wandEffect = wandAnimator.GetComponent<WandEffect>();
        if (wandEffect == null)
            wandEffect = GetComponentInChildren<WandEffect>();
    }

    private void Start() => ScheduleTraderSpawn();

    private void OnEnable()
    {
        inputActions.Player.MouseLeft.performed += OnLeftClick;
        inputActions.Player.MouseLeft.canceled += OnLeftRelease;
        inputActions.Player.MouseRight.performed += OnRightClick;
        inputActions.Player.MouseRight.canceled += OnRightRelease;
        inputActions.Player.Interact.started += OnClickKeyE;
        inputActions.Player.Enable();
    }

    private void Update()
    {
        UpdateTraders();
        bool nearby = IsAlive && FindNearbyTrader() != null;
        if (menuOpen && !CanTrade())
            CloseWorkshop();
        else if (menuOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            ConsumeWorkshopEscape();

        if (nearby && menu == null)
            menu = WorkshopMenu.Create(stats, CanTrade, CloseWorkshop);
        if (menu != null)
            menu.SetHintVisible(nearby && !menuOpen);
    }

    private void UpdateTraders()
    {
        Vector3 position = transform.position;
        float maxSpawnDistance = Mathf.Max(traderMinSpawnDistance, traderMaxSpawnDistance);
        float nearbyDistance = Mathf.Max(traderNearbyDistance, Mathf.Max(maxSpawnDistance, traderInteractionDistance));
        float despawnDistance = Mathf.Max(traderDespawnDistance, nearbyDistance);
        bool hasNearbyTrader = false;
        for (int i = traders.Count - 1; i >= 0; i--)
        {
            Workshop trader = traders[i];
            if (trader == null)
            {
                traders.RemoveAt(i);
                continue;
            }

            float distanceSquared = trader.DistanceSquared(position);
            if (distanceSquared > despawnDistance * despawnDistance || !trader.HasGround())
            {
                trader.gameObject.SetActive(false);
                Destroy(trader.gameObject);
                traders.RemoveAt(i);
            }
            else if (distanceSquared <= nearbyDistance * nearbyDistance)
            {
                hasNearbyTrader = true;
            }
        }

        if (!IsAlive || Time.timeScale <= 0f || Time.time < nextTraderSpawnTime) return;
        ScheduleTraderSpawn();

        if (!hasNearbyTrader && CaveSpawn.Floor(position) > 0 &&
            CaveSpawn.TryPoint(position, traderMinSpawnDistance, maxSpawnDistance, out Vector3 point))
            traders.Add(Workshop.Create(point, traderLightIntensity, traderLightRange));
    }

    private void ScheduleTraderSpawn() => nextTraderSpawnTime = Time.time + Mathf.Max(0.1f, traderSpawnInterval);

    private Workshop FindNearbyTrader()
    {
        Workshop nearest = null;
        float closestDistance = traderInteractionDistance * traderInteractionDistance;
        foreach (Workshop trader in traders)
        {
            if (trader == null || !trader.isActiveAndEnabled) continue;
            float distance = trader.DistanceSquared(transform.position);
            if (distance > closestDistance || !trader.HasGround()) continue;
            nearest = trader;
            closestDistance = distance;
        }
        return nearest;
    }

    private bool CanTrade() => IsAlive && activeTrader != null &&
        activeTrader.CanInteract(stats, traderInteractionDistance) && activeTrader.HasGround();

    private void OnDisable()
    {
        inputActions.Player.MouseLeft.performed -= OnLeftClick;
        inputActions.Player.MouseLeft.canceled -= OnLeftRelease;
        inputActions.Player.MouseRight.performed -= OnRightClick;
        inputActions.Player.MouseRight.canceled -= OnRightRelease;
        inputActions.Player.Interact.started -= OnClickKeyE;
        inputActions.Player.Disable();
        CancelCasts();
        CloseWorkshop();
        if (menu != null)
            menu.SetHintVisible(false);
    }

    private void OnDestroy()
    {
        if (menu != null)
            Destroy(menu.gameObject);
        foreach (Workshop trader in traders)
            if (trader != null) Destroy(trader.gameObject);
        inputActions.Dispose();
    }

    private void OnLeftClick(InputAction.CallbackContext context) => PressCast(ref leftCast);
    private void OnRightClick(InputAction.CallbackContext context) => PressCast(ref rightCast);
    private void OnLeftRelease(InputAction.CallbackContext context) => leftCast.Held = false;
    private void OnRightRelease(InputAction.CallbackContext context) => rightCast.Held = false;

    private void PressCast(ref CastInput cast)
    {
        if (!CanCast) return;
        cast.Held = true;
        cast.Pressed = true;
    }

    private void LateUpdate()
    {
        if (!CanCast)
        {
            if (leftCast.Held || rightCast.Held || leftCast.Pressed || rightCast.Pressed ||
                leftCast.ReleaseTime.HasValue || rightCast.ReleaseTime.HasValue)
                CancelCasts();
            return;
        }

        double now = Time.timeAsDouble;
        UpdateCast(ref leftCast, right: false, now: now);
        if (CanCast) UpdateCast(ref rightCast, right: true, now: now);
    }

    private void UpdateCast(ref CastInput cast, bool right, double now)
    {
        bool pressed = cast.Pressed;
        cast.Pressed = false;
        if (!cast.ReleaseTime.HasValue)
        {
            if (!pressed && !cast.Held) return;
            double delay = right ? stoneCastDelay : fireballCastDelay;
            double readyTime = right ? wandEffect.NextRightShotTime : wandEffect.NextLeftShotTime;
            double interval = right ? wandEffect.RightShotInterval : wandEffect.LeftShotInterval;
            if (!double.IsFinite(delay) || !double.IsFinite(interval) || interval <= 0.0) return;
            delay = Math.Max(0.0, delay);
            if (now + delay < readyTime || !(right ? wandEffect.CanPrepareRight() : wandEffect.CanPrepareLeft())) return;

            // Start the next windup during recovery so holding fire preserves the spell's cadence.
            cast.ReleaseTime = !pressed && now < readyTime ? readyTime : now + delay;
            if (wandAnimator != null)
                wandAnimator.PlayCast(right, (float)Math.Max(1.0, 1.0 / interval));
        }

        if (now < cast.ReleaseTime.Value) return;
        cast.ReleaseTime = null;
        if (right)
            wandEffect.TryEffectRight();
        else if (wandEffect.TryEffectLeft() && CanCast && wandAnimator != null)
            wandAnimator.PlayFireballAudio();
    }

    private void CancelCasts()
    {
        leftCast = default;
        rightCast = default;
        if (wandAnimator != null)
            wandAnimator.ResetPose();
    }

    private void OnClickKeyE(InputAction.CallbackContext context)
    {
        if (!IsAlive) return;

        if (menuOpen)
        {
            CloseWorkshop();
            return;
        }

        if (Time.timeScale <= 0f)
            return;

        activeTrader = FindNearbyTrader();
        if (activeTrader == null)
            return;
        if (menu == null)
            menu = WorkshopMenu.Create(stats, CanTrade, CloseWorkshop);
        if (!menu.isActiveAndEnabled)
            return;
        menu.Show();
        menuOpen = true;
        CancelCasts();
        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        resumeController = controller != null && controller.enabled;
        if (resumeController)
        {
            controller.enabled = false;
            if (body != null && !body.isKinematic)
                body.linearVelocity = body.useGravity ? Vector3.up * body.linearVelocity.y : Vector3.zero;
        }
    }

    internal bool ConsumeWorkshopEscape()
    {
        // Player input and the pause menu may both observe this key in either update order.
        if (workshopEscapeHandledFrame == Time.frameCount) return true;
        if (!menuOpen) return false;

        workshopEscapeHandledFrame = Time.frameCount;
        if (!CanTrade() || menu == null || !menu.TryBackFromTree())
            CloseWorkshop();
        return true;
    }

    internal void SetDeathLocked(bool locked)
    {
        if (deathLocked == locked) return;
        deathLocked = locked;
        if (locked)
        {
            CancelCasts();
            CloseWorkshop();
            if (menu != null) menu.SetHintVisible(false);
        }
    }

    internal void CloseWorkshop()
    {
        if (!menuOpen)
            return;

        menuOpen = false;
        activeTrader = null;
        workshopEscapeHandledFrame = Time.frameCount;
        if (Time.timeScale == 0f)
            Time.timeScale = previousTimeScale;
        if (menu != null)
            menu.Hide();
        if (resumeController && controller != null)
            controller.enabled = true;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }
}
