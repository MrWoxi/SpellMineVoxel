using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(Collider))]
public class PlayerController : MonoBehaviour
{
    [Header("Движение (обычное)")]
    [SerializeField] private float walkSpeed = 7f;
    [SerializeField] private float jumpForce = 6f;

    [Header("Поворот")]
    [SerializeField] private float mouseSensitivity = 0.2f;
    [SerializeField] private Transform cameraTransform;

    [Header("Проверка земли")]
    [SerializeField] private LayerMask groundMask = ~0;

    private const float GroundProbeLift = 0.1f;
    private const float GroundProbeInset = 0.02f;
    private const float GroundProbeTolerance = 0.025f;
    private const float MinGroundNormalY = 0.65f;
    private const float GroundedVerticalSpeedTolerance = 0.1f;
    private const float FlightHoldAfterJump = 0.12f;

    private Rigidbody rb;
    private Collider bodyCollider;
    private PlayerStats playerStats;
    private readonly RaycastHit[] groundHits = new RaycastHit[8];
    private Vector2 moveInput;
    private Vector2 lookInput;          // ввод поворота, сохраняется между Update и FixedUpdate
    private bool jumpPressed;
    private bool jumpHeld;
    private bool jumpReleased;
    private bool blockJumpUntilRelease;
    private float flightHoldRemaining;

    private bool invertY;
    private Camera playerCamera;
    private Vector3 cameraRestPosition;
    private float currentPitch = 0f;    // текущий угол наклона камеры (для надёжного ограничения)
    private const float MinPitch = -90f;
    private const float MaxPitch = 90f;

    private InputSystem_Actions inputActions;
    internal bool CanAcceptInput => playerStats == null || playerStats.Hp > 0f;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        bodyCollider = GetComponent<Collider>();
        playerStats = GetComponent<PlayerStats>();
        if (cameraTransform == null)
            cameraTransform = GetComponentInChildren<Camera>(true)?.transform;
        if (cameraTransform != null)
        {
            playerCamera = cameraTransform.GetComponentInChildren<Camera>(true);
            cameraRestPosition = cameraTransform.localPosition;
        }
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
    private void OnDisable()
    {
        inputActions.Disable();
        ClearJumpInput();
    }

    private void Update()
    {
        if (!CanAcceptInput) return;

        // Чтение ввода движения и взгляда
        moveInput = inputActions.Player.Move.ReadValue<Vector2>();
        lookInput = inputActions.Player.Look.ReadValue<Vector2>();
        InputAction jump = inputActions.Player.Jump;
        if (blockJumpUntilRelease)
        {
            blockJumpUntilRelease = jump.IsPressed();
        }
        else
        {
            jumpPressed |= jump.WasPressedThisFrame();
            jumpReleased |= jump.WasReleasedThisFrame();
            jumpHeld = jump.IsPressed();
        }

        // Вертикальный поворот камеры (тангаж) выполняем здесь, используя отдельную переменную
        currentPitch -= lookInput.y * mouseSensitivity * (invertY ? -1f : 1f);
        currentPitch = Mathf.Clamp(currentPitch, MinPitch, MaxPitch);
        if (cameraTransform != null)
            cameraTransform.localRotation = Quaternion.Euler(currentPitch, 0f, 0f);
    }

    private void FixedUpdate()
    {
        if (!CanAcceptInput) return;

        // Горизонтальный поворот тела через Rigidbody (корректно при интерполяции)
        if (Mathf.Abs(lookInput.x) > 0.01f)
        {
            Quaternion deltaRotation = Quaternion.Euler(0f, lookInput.x * mouseSensitivity, 0f);
            rb.MoveRotation(rb.rotation * deltaRotation);
        }

        Vector3 moveDir = (transform.right * moveInput.x + transform.forward * moveInput.y).normalized;
        float speedMultiplier = playerStats != null ? playerStats.MoveSpeedMultiplier : 1f;
        Vector3 targetVelocity = moveDir * ((playerStats?.AstralWalkSpeed ?? walkSpeed) * speedMultiplier);
        targetVelocity.y = rb.linearVelocity.y;

        bool grounded = Mathf.Abs(targetVelocity.y) <= GroundedVerticalSpeedTolerance && HasGroundSupport();
        bool normalJump = grounded && jumpPressed;
        float step = Time.fixedDeltaTime;
        if (jumpReleased || !jumpHeld)
            flightHoldRemaining = 0f;
        float holdTime = Mathf.Min(step, flightHoldRemaining);
        flightHoldRemaining -= holdTime;
        jumpPressed = false;
        jumpReleased = false;

        if (normalJump)
        {
            flightHoldRemaining = jumpHeld ? FlightHoldAfterJump : 0f;
        }
        else if (grounded)
        {
            playerStats?.RecoverFlightStamina(step);
        }
        else if (jumpHeld && playerStats != null)
        {
            float thrustTime = playerStats.ConsumeFlightStamina(step - holdTime);
            if (thrustTime > 0f)
            {
                // Компенсируем гравитацию только на долю шага, оплаченную выносливостью.
                float flightVelocity = playerStats.FlightSpeed - Physics.gravity.y * step;
                Vector3 poweredVelocity = moveDir * playerStats.FlightSpeed + Vector3.up * flightVelocity;
                targetVelocity = Vector3.Lerp(targetVelocity, poweredVelocity, thrustTime / step);
            }
        }

        rb.linearVelocity = targetVelocity;
        if (normalJump)
            rb.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);
    }

    private bool HasGroundSupport()
    {
        Bounds bounds = bodyCollider.bounds;
        float footRadius = Mathf.Min(bounds.extents.x, bounds.extents.z);
        float radius = Mathf.Max(0.001f, footRadius - GroundProbeInset);
        Vector3 origin = bounds.center;
        origin.y = bounds.min.y + footRadius + GroundProbeLift;
        float distance = GroundProbeLift + footRadius - radius + GroundProbeTolerance;
        int hitCount = Physics.SphereCastNonAlloc(origin, radius, Vector3.down, groundHits,
            distance, groundMask, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit hit = groundHits[i];
            Collider surface = hit.collider;
            if (hit.distance <= 0f || hit.normal.y < MinGroundNormalY || surface.attachedRigidbody == rb
                || surface.transform.IsChildOf(transform))
                continue;

            // На ребре нормаль контакта сферы может отличаться от нормали поверхности.
            Ray surfaceRay = new Ray(hit.point + Vector3.up * GroundProbeLift, Vector3.down);
            if (surface.Raycast(surfaceRay, out RaycastHit floor, GroundProbeLift + GroundProbeTolerance)
                && floor.normal.y >= MinGroundNormalY)
                return true;
        }

        return false;
    }

    internal void ResetForRespawn(Vector3 position, Quaternion rotation)
    {
        blockJumpUntilRelease = inputActions.Player.Jump.IsPressed();
        ClearJumpInput();
        moveInput = Vector2.zero;
        lookInput = Vector2.zero;

        rb.position = position;
        rb.rotation = rotation;
        transform.SetPositionAndRotation(position, rotation);
        if (!rb.isKinematic)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        currentPitch = 0f;
        SetCombatCameraOffset(Vector3.zero, Quaternion.identity);
    }

    internal void SetCombatCameraOffset(Vector3 offset, Quaternion rotation)
    {
        if (cameraTransform == null) return;
        Quaternion pitch = Quaternion.Euler(currentPitch, 0f, 0f);
        // A fall lowers the camera relative to the body even when looking straight down.
        cameraTransform.SetLocalPositionAndRotation(cameraRestPosition + offset, pitch * rotation);
    }

    private void ClearJumpInput()
    {
        jumpPressed = false;
        jumpHeld = false;
        jumpReleased = false;
        flightHoldRemaining = 0f;
    }

    public void ApplyLookSettings()
    {
        mouseSensitivity = Mathf.Clamp(SettingsStorage.MouseSensitivity, .05f, 1f);
        invertY = SettingsStorage.InvertY;
        if (playerCamera != null)
            playerCamera.fieldOfView = SettingsStorage.FieldOfView;
    }
}
