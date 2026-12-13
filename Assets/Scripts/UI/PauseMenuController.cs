using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class PauseMenuController : MonoBehaviour, IBackHandler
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

    public bool IsPaused => GameStateController.Current == GameState.Pause;

    private void Awake()
    {
        settings = settingsPanel.GetComponent<SettingsController>();
        settings.BackRequested += CloseSettings;
        // Chunk loading may already have deactivated the player.
        var movement = playerController;
        var wand = playerWandInput;
        if (movement == null && wand != null) movement = wand.GetComponent<PlayerController>();
        if (movement == null) movement = FindAnyObjectByType<PlayerController>(FindObjectsInactive.Include);
        if (wand == null && movement != null) wand = movement.GetComponent<PlayerWandInput>();
        if (wand == null) wand = FindAnyObjectByType<PlayerWandInput>(FindObjectsInactive.Include);
        GameStateController.InitializeGameplay(gameObject, this, movement, wand);
        SetExitDialog(false);
        pausePanel.SetActive(false);
        settingsPanel.SetActive(false);
    }

    void IBackHandler.HandleBack()
    {
        if (!IsPaused)
            Pause();
        else if (settingsPanel.activeSelf)
            settings.RequestBack();
        else if (exitDialog.activeSelf)
            CancelExit();
        else
            Resume();
    }

    public void Pause()
    {
        if (!GameStateController.TryPause()) return;
        pausePanel.SetActive(true);
        settingsPanel.SetActive(false);
        SelectWithoutHighlight(resumeButton);
    }

    public void Resume()
    {
        if (!IsPaused) return;
        GameStateController.Resume();
        SetExitDialog(false);
        pausePanel.SetActive(false);
        settingsPanel.SetActive(false);
        EventSystem.current?.SetSelectedGameObject(null);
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
        GameStateController.Resume();
    }
}
