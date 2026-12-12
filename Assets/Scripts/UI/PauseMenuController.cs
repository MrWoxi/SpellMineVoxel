using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class PauseMenuController : MonoBehaviour
{
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private GameObject settingsPanel;
    [SerializeField] private CanvasGroup pauseActions;
    [SerializeField] private GameObject exitDialog;
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button mainMenuButton;
    [SerializeField] private Button quitGameButton;
    [SerializeField] private Button cancelExitButton;
    [SerializeField] private TMP_Text exitTitle;
    [SerializeField] private TMP_Text confirmExitLabel;
    [SerializeField] private PlayerController playerController;
    [SerializeField] private PlayerWandInput playerWandInput;

    private SettingsController settings;
    private bool quitToDesktop;
    private float previousTimeScale = 1f;

    public bool IsPaused { get; private set; }

    private void Awake()
    {
        // The chunk spawner can deactivate the player before the pause menu initializes.
        if (playerController == null && playerWandInput != null)
            playerController = playerWandInput.GetComponent<PlayerController>();
        if (playerController == null)
            playerController = FindAnyObjectByType<PlayerController>(FindObjectsInactive.Include);

        if (playerWandInput == null && playerController != null)
            playerWandInput = playerController.GetComponent<PlayerWandInput>();
        if (playerWandInput == null)
            playerWandInput = FindAnyObjectByType<PlayerWandInput>(FindObjectsInactive.Include);

        settings = settingsPanel.GetComponent<SettingsController>();
        settings.BackRequested += CloseSettings;
        Time.timeScale = 1f;
        SetExitDialog(false);
        pausePanel.SetActive(false);
        settingsPanel.SetActive(false);
    }

    private void Update()
    {
        if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame)
            return;

        if (!IsPaused && playerWandInput != null && playerWandInput.ConsumeWorkshopEscape())
            return;

        if (settingsPanel.activeSelf)
            settings.RequestBack();
        else if (exitDialog.activeSelf)
            CancelExit();
        else if (IsPaused)
            Resume();
        else
            Pause();
    }

    public void Pause()
    {
        if (IsPaused || (playerController != null &&
            (!playerController.gameObject.activeInHierarchy || !playerController.CanAcceptInput)))
            return;

        if (playerWandInput != null)
            playerWandInput.CloseWorkshop();

        previousTimeScale = Time.timeScale;
        IsPaused = true;
        Time.timeScale = 0f;
        SetGameplayInput(false);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        pausePanel.SetActive(true);
        settingsPanel.SetActive(false);
        SelectWithoutHighlight(resumeButton);
    }

    public void Resume()
    {
        IsPaused = false;
        Time.timeScale = previousTimeScale;
        SetExitDialog(false);
        pausePanel.SetActive(false);
        settingsPanel.SetActive(false);
        EventSystem.current?.SetSelectedGameObject(null);
        SetGameplayInput(true);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    public void OpenSettings()
    {
        pausePanel.SetActive(false);
        settingsPanel.SetActive(true);
    }

    public void CloseSettings()
    {
        settingsPanel.SetActive(false);
        pausePanel.SetActive(true);
        SelectWithoutHighlight(resumeButton);
    }

    public void AskReturnToMenu() => OpenExit(false);

    public void AskQuitGame() => OpenExit(true);

    private void OpenExit(bool quitGame)
    {
        quitToDesktop = quitGame;
        exitTitle.text = quitGame ? "Выйти из игры?" : "Вернуться в главное меню?";
        confirmExitLabel.text = quitGame ? "Выйти" : "В главное меню";
        SetExitDialog(true);
        SelectWithoutHighlight(cancelExitButton);
    }

    public void CancelExit()
    {
        SetExitDialog(false);
        SelectWithoutHighlight(quitToDesktop ? quitGameButton : mainMenuButton);
    }

    private void SetExitDialog(bool visible)
    {
        pauseActions.interactable = !visible;
        pauseActions.blocksRaycasts = !visible;
        exitDialog.SetActive(visible);
    }

    private static void SelectWithoutHighlight(Button button)
    {
        var events = EventSystem.current;
        if (events != null)
            events.SetSelectedGameObject(button.gameObject, new PointerEventData(events));
    }

    public void ConfirmExit()
    {
        if (quitToDesktop)
            SceneLoader.Quit();
        else
            ReturnToMenu();
    }

    public void ReturnToMenu() => SceneLoader.LoadMenu();

    private void OnDestroy()
    {
        settings.BackRequested -= CloseSettings;
        if (IsPaused && Time.timeScale == 0f)
            Time.timeScale = previousTimeScale;
    }

    private void SetGameplayInput(bool enabled)
    {
        if (playerController != null)
            playerController.enabled = enabled;
        if (playerWandInput != null)
            playerWandInput.enabled = enabled;
    }
}
