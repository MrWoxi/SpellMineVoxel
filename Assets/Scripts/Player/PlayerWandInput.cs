using System;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(PlayerStats))]
public class PlayerWandInput : MonoBehaviour
{
    [SerializeField] private WandAnimator wandAnimator;

    [Header("Spell Cast")]
    [SerializeField, Min(0f)] private float fireballCastDelay = 0.08f;

    private InputSystem_Actions inputActions;
    private PlayerStats stats;
    private WandEffect wandEffect;
    private bool fireHeld;
    private bool firePressed;
    private double? releaseTime;
    private bool IsAlive => stats != null && stats.Hp > 0f;
    private bool CanCast => isActiveAndEnabled && IsAlive && Time.timeScale > 0f &&
        GameStateController.Current == GameState.Gameplay && wandEffect != null && wandEffect.isActiveAndEnabled;

    private void Awake()
    {
        inputActions = new InputSystem_Actions();
        stats = GetComponent<PlayerStats>();
        if (wandAnimator == null)
            wandAnimator = GetComponentInChildren<WandAnimator>();
        if (wandAnimator != null)
            wandEffect = wandAnimator.GetComponent<WandEffect>();
        if (wandEffect == null)
            wandEffect = GetComponentInChildren<WandEffect>();
    }

    private void OnEnable()
    {
        inputActions.Player.MouseLeft.performed += OnLeftClick;
        inputActions.Player.MouseLeft.canceled += OnLeftRelease;
        inputActions.Player.MouseLeft.Enable();
    }

    private void OnDisable()
    {
        inputActions.Player.MouseLeft.performed -= OnLeftClick;
        inputActions.Player.MouseLeft.canceled -= OnLeftRelease;
        inputActions.Player.MouseLeft.Disable();
        CancelCasts();
    }

    private void OnDestroy() => inputActions?.Dispose();

    private void OnLeftClick(InputAction.CallbackContext context)
    {
        if (!CanCast) return;
        fireHeld = true;
        firePressed = true;
    }

    private void OnLeftRelease(InputAction.CallbackContext context) => fireHeld = false;

    private void LateUpdate()
    {
        if (!CanCast)
        {
            if (fireHeld || firePressed || releaseTime.HasValue)
                CancelCasts();
            return;
        }

        double now = Time.timeAsDouble;
        bool pressed = firePressed;
        firePressed = false;
        if (!releaseTime.HasValue)
        {
            if (!pressed && !fireHeld) return;
            double delay = fireballCastDelay;
            double readyTime = wandEffect.NextLeftShotTime;
            double interval = wandEffect.LeftShotInterval;
            if (!double.IsFinite(delay) || !double.IsFinite(interval) || interval <= 0.0) return;
            delay = Math.Max(0.0, delay);
            if (now + delay < readyTime || !wandEffect.CanPrepareLeft()) return;

            // Start the next windup during recovery so holding fire preserves the spell's cadence.
            releaseTime = !pressed && now < readyTime ? readyTime : now + delay;
            if (wandAnimator != null)
                wandAnimator.PlayCast((float)Math.Max(1.0, 1.0 / interval));
        }

        if (now < releaseTime.Value) return;
        releaseTime = null;
        if (wandEffect.TryEffectLeft() && CanCast && wandAnimator != null)
            wandAnimator.PlayFireballAudio();
    }

    private void CancelCasts()
    {
        fireHeld = false;
        firePressed = false;
        releaseTime = null;
        if (wandAnimator != null)
            wandAnimator.ResetPose();
    }
}
