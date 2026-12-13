using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public class MainMenuController : MonoBehaviour, IBackHandler
{
    [SerializeField] private GameObject mainPanel;
    [SerializeField] private GameObject settingsPanel;
    [SerializeField] private Button firstAction;

    private InputAction navigation;
    private SettingsController settings;

    private void Awake()
    {
        GameStateController.InitializeMenu(gameObject, this);
        settings = settingsPanel.GetComponent<SettingsController>();
        settings.BackRequested += CloseSettings;
        SettingsAudio.ApplySaved();
        SettingsDisplay.ApplySaved();
        ShowMain();
    }

    private void Start()
    {
        var input = EventSystem.current?.currentInputModule as InputSystemUIInputModule;
        navigation = input?.move?.action;
        if (navigation != null)
            navigation.performed += FocusMainActions;
    }

    void IBackHandler.HandleBack()
    {
        if (settingsPanel.activeSelf)
            settings.RequestBack();
    }

    private void OnDestroy()
    {
        settings.BackRequested -= CloseSettings;
        if (navigation != null)
            navigation.performed -= FocusMainActions;
    }

    public void StartGame() => SceneLoader.LoadGame();

    public void OpenSettings()
    {
        ClearSelection();
        mainPanel.SetActive(false);
        settingsPanel.SetActive(true);
    }

    public void CloseSettings() => ShowMain();
    public void QuitGame() => SceneLoader.Quit();

    private void ShowMain()
    {
        ClearSelection();
        mainPanel.SetActive(true);
        settingsPanel.SetActive(false);
    }

    private static void ClearSelection()
    {
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }

    private void FocusMainActions(InputAction.CallbackContext context)
    {
        if (firstAction != null && mainPanel.activeInHierarchy && EventSystem.current != null &&
            EventSystem.current.currentSelectedGameObject == null)
        {
            EventSystem.current.SetSelectedGameObject(firstAction.gameObject);
        }
    }
}
