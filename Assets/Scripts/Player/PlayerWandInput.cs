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
        inputActions.Player.Interact.started += OnClickKeyE;

    }

    private void OnDisable()
    {
        inputActions.Disable();
        inputActions.Player.MouseLeft.performed -= OnLeftClick;
        inputActions.Player.MouseRight.performed -= OnRightClick;
        inputActions.Player.Interact.started -= OnClickKeyE;

    }
    private void OnLeftClick(InputAction.CallbackContext context)
    {
        if (isActivePanelTree) return;
        wandAnimator.OnAnimationLeft();
    }

    private void OnRightClick(InputAction.CallbackContext context)
    {
        if (isActivePanelTree) return;
        wandAnimator.OnAnimationRight();
    }

    [SerializeField] GameObject PanelTree;
    bool isActivePanelTree = false;
    private void OnClickKeyE(InputAction.CallbackContext context)
    {
        Debug.Log("Нажата клавиша E");

        isActivePanelTree = !isActivePanelTree;
        PanelTree.SetActive(isActivePanelTree);
    }
}
