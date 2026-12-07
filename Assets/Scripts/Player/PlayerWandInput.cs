using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerWandInput : MonoBehaviour
{
    [SerializeField] WandAnimator wandAnimator;

    InputSystem_Actions inputActions;

    private void Awake()
    {
        inputActions = new InputSystem_Actions();
        wandAnimator = GetComponentInChildren<WandAnimator>();
    }
    private void OnEnable()
    {
        inputActions.Enable();
        inputActions.Player.MouseLeft.performed += OnLeftClick;
        inputActions.Player.MouseRight.performed += OnRightClick;
    }

    private void OnDisable()
    {
        inputActions.Disable();
        inputActions.Player.MouseLeft.performed -= OnLeftClick;
        inputActions.Player.MouseRight.performed -= OnRightClick;
    }
    private void OnLeftClick(InputAction.CallbackContext context)
    {
        wandAnimator.OnAnimationLeft();
    }

    private void OnRightClick(InputAction.CallbackContext context)
    {
        wandAnimator.OnAnimationRight();
    }
}
