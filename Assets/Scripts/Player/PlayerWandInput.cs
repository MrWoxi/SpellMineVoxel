using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(PlayerStats))]
public class PlayerWandInput : MonoBehaviour
{
    [SerializeField] private WandAnimator wandAnimator;

    private InputSystem_Actions inputActions;
    private PlayerStats stats;
    private PlayerController controller;
    private Rigidbody body;
    private WandEffect wandEffect;
    private Workshop workshop;
    private WorkshopMenu menu;
    private bool menuOpen;
    private int workshopEscapeHandledFrame = -1;
    private float previousTimeScale;
    private bool resumeController;
    private bool resumeWandEffect;
    private bool deathLocked;
    private bool resumeWandAfterDeath;
    private CursorLockMode previousCursorLock;
    private bool previousCursorVisible;
    private bool IsAlive => !deathLocked && stats != null && stats.Hp > 0f;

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
    }

    private void Start() => workshop = Workshop.Create(transform.position);

    private void OnEnable()
    {
        inputActions.Player.MouseLeft.performed += OnLeftClick;
        inputActions.Player.MouseRight.performed += OnRightClick;
        inputActions.Player.Interact.started += OnClickKeyE;
        inputActions.Player.Enable();
    }

    private void Update()
    {
        bool nearby = IsAlive && workshop != null && workshop.CanInteract(stats);
        if (menuOpen && !nearby)
            CloseWorkshop();
        else if (menuOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            ConsumeWorkshopEscape();

        if (nearby && menu == null)
            menu = WorkshopMenu.Create(stats, workshop, CloseWorkshop);
        if (menu != null)
            menu.SetHintVisible(nearby && !menuOpen);
    }

    private void OnDisable()
    {
        inputActions.Player.MouseLeft.performed -= OnLeftClick;
        inputActions.Player.MouseRight.performed -= OnRightClick;
        inputActions.Player.Interact.started -= OnClickKeyE;
        inputActions.Player.Disable();
        CloseWorkshop();
        if (menu != null)
            menu.SetHintVisible(false);
    }

    private void OnDestroy()
    {
        if (menu != null)
            Destroy(menu.gameObject);
        if (workshop != null)
            Destroy(workshop.gameObject);
        inputActions.Dispose();
    }

    private void OnLeftClick(InputAction.CallbackContext context)
    {
        if (IsAlive && Time.timeScale > 0f && !menuOpen && wandAnimator != null)
            wandAnimator.OnAnimationLeft();
    }

    private void OnRightClick(InputAction.CallbackContext context)
    {
        if (IsAlive && Time.timeScale > 0f && !menuOpen && wandAnimator != null)
            wandAnimator.OnAnimationRight();
    }

    private void OnClickKeyE(InputAction.CallbackContext context)
    {
        if (!IsAlive) return;

        if (menuOpen)
        {
            CloseWorkshop();
            return;
        }

        if (Time.timeScale <= 0f || workshop == null || !workshop.CanInteract(stats))
            return;

        if (menu == null)
            menu = WorkshopMenu.Create(stats, workshop, CloseWorkshop);
        if (!menu.isActiveAndEnabled)
            return;
        menu.Show();
        menuOpen = true;
        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        resumeController = controller != null && controller.enabled;
        if (resumeController)
        {
            controller.enabled = false;
            if (body != null && !body.isKinematic)
                body.linearVelocity = body.useGravity ? Vector3.up * body.linearVelocity.y : Vector3.zero;
        }

        // A wand animation can already be in progress when the workshop opens.
        resumeWandEffect = wandEffect != null && wandEffect.enabled;
        if (resumeWandEffect)
            wandEffect.enabled = false;
    }

    internal bool ConsumeWorkshopEscape()
    {
        // Player input and the pause menu may both observe this key in either update order.
        if (workshopEscapeHandledFrame == Time.frameCount) return true;
        if (!menuOpen) return false;

        workshopEscapeHandledFrame = Time.frameCount;
        if (!IsAlive || workshop == null || !workshop.CanInteract(stats) ||
            menu == null || !menu.TryBackFromTree())
            CloseWorkshop();
        return true;
    }

    internal void SetDeathLocked(bool locked)
    {
        if (deathLocked == locked) return;
        deathLocked = locked;
        if (locked)
        {
            CloseWorkshop();
            if (menu != null) menu.SetHintVisible(false);
            resumeWandAfterDeath = wandEffect != null && wandEffect.enabled;
            if (resumeWandAfterDeath) wandEffect.enabled = false;
            if (wandAnimator != null && wandAnimator.TryGetComponent(out Animator animator) && animator.isActiveAndEnabled)
                animator.Rebind();
        }
        else if (resumeWandAfterDeath && wandEffect != null)
        {
            wandEffect.enabled = true;
            resumeWandAfterDeath = false;
        }
    }

    internal void CloseWorkshop()
    {
        if (!menuOpen)
            return;

        menuOpen = false;
        workshopEscapeHandledFrame = Time.frameCount;
        if (Time.timeScale == 0f)
            Time.timeScale = previousTimeScale;
        if (menu != null)
            menu.Hide();
        if (resumeController && controller != null)
            controller.enabled = true;
        if (resumeWandEffect && wandEffect != null)
            wandEffect.enabled = true;
        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;
    }
}
