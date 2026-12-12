using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(Collider))]
public class PlayerController : MonoBehaviour
{
    [Header("Движение (обычное)")]
    [SerializeField] private float walkSpeed = 5f;
    [SerializeField] private float jumpForce = 6f;

    [Header("Поворот")]
    [SerializeField] private float mouseSensitivity = 0.2f;
    [SerializeField] private Transform cameraTransform;

    [Header("Проверка земли")]
    [SerializeField] private LayerMask groundMask = ~0;
    [SerializeField] private float groundCheckRadius = 0.3f;
    [SerializeField] private float groundCheckDistance = 0.4f;

    [Header("Режим полёта")]
    [SerializeField] private float flySpeed = 8f;
    [SerializeField] private float doubleTapThreshold = 0.25f;

    private Rigidbody rb;
    private PlayerStats playerStats;
    private Vector2 moveInput;
    private Vector2 lookInput;          // ввод поворота, сохраняется между Update и FixedUpdate
    private bool jumpPressed;
    private bool sprintPressed;

    private bool isFlying = false;

    private float lastJumpTime = -10f;

    private bool invertY;
    private Camera playerCamera;
    private float currentPitch = 0f;    // текущий угол наклона камеры (для надёжного ограничения)
    private const float MinPitch = -90f;
    private const float MaxPitch = 90f;

    private InputSystem_Actions inputActions;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        playerStats = GetComponent<PlayerStats>();
        if (cameraTransform == null)
            cameraTransform = GetComponentInChildren<Camera>(true).transform;
        playerCamera = cameraTransform.GetComponentInChildren<Camera>(true);
        ApplyLookSettings();

        inputActions = new InputSystem_Actions();

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        rb.useGravity = true;
    }

    private void OnEnable() => inputActions.Enable();
    private void OnDisable() => inputActions.Disable();

    private void Update()
    {
        // Чтение ввода движения и взгляда
        moveInput = inputActions.Player.Move.ReadValue<Vector2>();
        lookInput = inputActions.Player.Look.ReadValue<Vector2>();
        sprintPressed = inputActions.Player.Sprint.IsPressed();

        // Обработка прыжка / двойного клика
        if (inputActions.Player.Jump.WasPressedThisFrame())
        {
            float timeSinceLastJump = Time.time - lastJumpTime;
            lastJumpTime = Time.time;

            if (timeSinceLastJump <= doubleTapThreshold)
            {
                ToggleFlightMode();
            }
            else
            {
                if (!isFlying)
                    jumpPressed = true;
            }
        }

        // Вертикальный поворот камеры (тангаж) выполняем здесь, используя отдельную переменную
        currentPitch -= lookInput.y * mouseSensitivity * (invertY ? -1f : 1f);
        currentPitch = Mathf.Clamp(currentPitch, MinPitch, MaxPitch);
        cameraTransform.localRotation = Quaternion.Euler(currentPitch, 0f, 0f);
    }

    private void FixedUpdate()
    {
        // Горизонтальный поворот тела через Rigidbody (корректно при интерполяции)
        if (Mathf.Abs(lookInput.x) > 0.01f)
        {
            Quaternion deltaRotation = Quaternion.Euler(0f, lookInput.x * mouseSensitivity, 0f);
            rb.MoveRotation(rb.rotation * deltaRotation);
        }

        if (isFlying)
        {
            Vector3 moveDir = (transform.right * moveInput.x + transform.forward * moveInput.y).normalized;
            Vector3 targetVelocity = moveDir * walkSpeed;

            float vertical = 0f;
            if (inputActions.Player.Jump.IsPressed()) vertical = 1f;
            if (sprintPressed) vertical = -1f;

            targetVelocity.y = vertical * flySpeed;

            rb.linearVelocity = targetVelocity;
            rb.useGravity = false;
        }
        else
        {
            Vector3 moveDir = (transform.right * moveInput.x + transform.forward * moveInput.y).normalized;
            float speedMultiplier = playerStats != null ? playerStats.MoveSpeedMultiplier : 1f;
            Vector3 targetVelocity = moveDir * (walkSpeed * speedMultiplier);
            targetVelocity.y = rb.linearVelocity.y;

            rb.linearVelocity = targetVelocity;
            rb.useGravity = true;

            if (jumpPressed && IsGrounded())
            {
                rb.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);
            }
            // Нажатие действительно только до ближайшего физического шага.
            jumpPressed = false;
        }
    }

    private bool IsGrounded()
    {
        Collider[] groundHits = Physics.OverlapSphere(
            transform.position + Vector3.down * groundCheckDistance,
            groundCheckRadius,
            groundMask,
            QueryTriggerInteraction.Ignore
        );
        foreach (Collider hit in groundHits)
        {
            if (hit.attachedRigidbody != rb && !hit.transform.IsChildOf(transform))
                return true;
        }
        return false;
    }

    private void ToggleFlightMode()
    {
        isFlying = !isFlying;
        if (isFlying)
        {
            Vector3 vel = rb.linearVelocity;
            vel.y = 0f;
            rb.linearVelocity = vel;
            rb.useGravity = false;
        }
        else
        {
            rb.useGravity = true;
        }
        jumpPressed = false;
    }

    internal void ResetForRespawn(Vector3 position, Quaternion rotation)
    {
        isFlying = false;
        jumpPressed = false;
        sprintPressed = false;
        lastJumpTime = float.NegativeInfinity;
        moveInput = Vector2.zero;
        lookInput = Vector2.zero;

        rb.position = position;
        rb.rotation = rotation;
        transform.SetPositionAndRotation(position, rotation);
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.useGravity = true;

        currentPitch = 0f;
        cameraTransform.localRotation = Quaternion.identity;
    }

    public void ApplyLookSettings()
    {
        mouseSensitivity = Mathf.Clamp(SettingsStorage.MouseSensitivity, .05f, 1f);
        invertY = SettingsStorage.InvertY;
        if (playerCamera != null)
            playerCamera.fieldOfView = SettingsStorage.FieldOfView;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position + Vector3.down * groundCheckDistance, groundCheckRadius);
    }
}
