using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class SettingsController : MonoBehaviour
{
    [SerializeField] private Slider volumeSlider;
    [SerializeField] private TMP_Text volumeValue;
    [SerializeField] private Slider musicSlider;
    [SerializeField] private TMP_Text musicValue;
    [SerializeField] private Slider effectsSlider;
    [SerializeField] private TMP_Text effectsValue;
    [SerializeField] private Slider sensitivitySlider;
    [SerializeField] private TMP_Text sensitivityValue;
    [SerializeField] private Slider fieldOfViewSlider;
    [SerializeField] private TMP_Text fieldOfViewValue;
    [SerializeField] private Toggle invertYToggle;
    [SerializeField] private Toggle fullscreenToggle;
    [SerializeField] private TMP_Dropdown quality;
    [SerializeField] private TMP_Dropdown resolution;
    [SerializeField] private Toggle clouds;
    [SerializeField] private Toggle mist;
    [SerializeField] private Toggle contrast;
    [SerializeField] private Image panel;
    [SerializeField] private Sprite[] tabArtwork;
    [SerializeField] private Button[] tabs;
    [SerializeField] private TMP_Text[] tabLabels;
    [SerializeField] private GameObject[] pages;
    [SerializeField] private Graphic[] contrastSurfaces;
    [SerializeField] private GameObject quitDialog;
    [SerializeField] private Button quitButton;
    [SerializeField] private Button cancelQuitButton;
    [SerializeField] private CanvasGroup settingsContent;

    public event Action BackRequested;

    private readonly List<Vector2Int> resolutions = new();
    private float saveAt;
    private bool pendingSave;
    private PlayerController player;
    private MenuBackdrop backdrop;

    private void OnEnable()
    {
        player = FindAnyObjectByType<PlayerController>();
        backdrop = FindAnyObjectByType<MenuBackdrop>();
        FillDisplayOptions();
        LoadSavedValues();
        SwitchTab(0);
        EventSystem.current?.SetSelectedGameObject(tabs[0].gameObject);
    }

    private void Update()
    {
        if (pendingSave && Time.unscaledTime >= saveAt)
            FlushSave();
    }

    private void OnDisable()
    {
        FlushSave();
        SetQuitDialog(false);
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused)
            FlushSave();
    }

    public void SwitchTab(int index)
    {
        panel.sprite = tabArtwork[index];
        for (int i = 0; i < tabs.Length; i++)
        {
            bool active = i == index;
            pages[i].SetActive(active);
            tabLabels[i].rectTransform.anchoredPosition = new Vector2(0f, active ? 3f : -3f);
            tabLabels[i].color = active ? new Color32(255, 226, 156, 255) : new Color32(218, 227, 242, 255);
        }
    }

    public void ChangeAudio(float _)
    {
        SettingsStorage.StoreAudio(volumeSlider.value, musicSlider.value, effectsSlider.value);
        SettingsAudio.ApplySaved();
        RefreshValueLabels();
        ScheduleSave();
    }

    public void ChangeLook(bool _) => ApplyLook();
    public void ChangeLook(float _) => ApplyLook();

    private void ApplyLook()
    {
        SettingsStorage.StoreLook(sensitivitySlider.value, invertYToggle.isOn, Mathf.RoundToInt(fieldOfViewSlider.value));
        if (player != null)
            player.ApplyLookSettings();
        RefreshValueLabels();
        ScheduleSave();
    }

    public void ChangeDisplay(bool _) => ApplyDisplay();
    public void ChangeDisplay(int _) => ApplyDisplay();

    private void ApplyDisplay()
    {
        SettingsStorage.StoreDisplay(fullscreenToggle.isOn, quality.value, resolutions[resolution.value]);
        SettingsDisplay.ApplySaved();
        ScheduleSave();
    }

    public void ChangeInterface(bool _)
    {
        SettingsStorage.StoreInterface(clouds.isOn, mist.isOn, contrast.isOn);
        UpdateInterface();
        ScheduleSave();
    }

    public void RestoreDefaults()
    {
        volumeSlider.SetValueWithoutNotify(SettingsStorage.DefaultVolume);
        musicSlider.SetValueWithoutNotify(1f);
        effectsSlider.SetValueWithoutNotify(1f);
        sensitivitySlider.SetValueWithoutNotify(SettingsStorage.DefaultSensitivity);
        fieldOfViewSlider.SetValueWithoutNotify(SettingsStorage.DefaultFieldOfView);
        invertYToggle.SetIsOnWithoutNotify(false);
        fullscreenToggle.SetIsOnWithoutNotify(true);
        quality.SetValueWithoutNotify(QualitySettings.names.Length - 1);
        resolution.SetValueWithoutNotify(EnsureResolution(Screen.currentResolution.width, Screen.currentResolution.height));
        clouds.SetIsOnWithoutNotify(true);
        mist.SetIsOnWithoutNotify(true);
        contrast.SetIsOnWithoutNotify(false);
        ChangeAudio(0f);
        ApplyLook();
        ApplyDisplay();
        ChangeInterface(false);
        FlushSave();
    }

    public void RequestBack()
    {
        if (quitDialog.activeSelf)
            CancelQuit();
        else if (resolution.IsExpanded || quality.IsExpanded)
        {
            resolution.Hide();
            quality.Hide();
        }
        else
            BackRequested?.Invoke();
    }

    public void AskQuit()
    {
        SetQuitDialog(true);
        SelectWithoutHighlight(cancelQuitButton);
    }

    public void CancelQuit()
    {
        SetQuitDialog(false);
        SelectWithoutHighlight(quitButton);
    }

    private static void SelectWithoutHighlight(Button button)
    {
        var events = EventSystem.current;
        if (events != null)
        {
            // Keep a keyboard target without triggering the navigation highlight on open.
            events.SetSelectedGameObject(button.gameObject, new PointerEventData(events));
        }
    }

    private void SetQuitDialog(bool visible)
    {
        settingsContent.interactable = !visible;
        settingsContent.blocksRaycasts = !visible;
        quitDialog.SetActive(visible);
    }

    public void ConfirmQuit()
    {
        FlushSave();
        SceneLoader.Quit();
    }

    private void ScheduleSave()
    {
        pendingSave = true;
        saveAt = Time.unscaledTime + .45f;
    }

    private void FlushSave()
    {
        if (!pendingSave)
            return;
        SettingsStorage.Save();
        pendingSave = false;
    }

    private void LoadSavedValues()
    {
        volumeSlider.SetValueWithoutNotify(SettingsStorage.Volume);
        musicSlider.SetValueWithoutNotify(SettingsStorage.Music);
        effectsSlider.SetValueWithoutNotify(SettingsStorage.Effects);
        sensitivitySlider.SetValueWithoutNotify(SettingsStorage.MouseSensitivity);
        fieldOfViewSlider.SetValueWithoutNotify(SettingsStorage.FieldOfView);
        invertYToggle.SetIsOnWithoutNotify(SettingsStorage.InvertY);
        fullscreenToggle.SetIsOnWithoutNotify(SettingsStorage.Fullscreen);
        quality.SetValueWithoutNotify(Mathf.Clamp(SettingsStorage.QualityLevel, 0, quality.options.Count - 1));
        resolution.SetValueWithoutNotify(EnsureResolution(SettingsStorage.ResolutionWidth, SettingsStorage.ResolutionHeight));
        clouds.SetIsOnWithoutNotify(SettingsStorage.AnimateClouds);
        mist.SetIsOnWithoutNotify(SettingsStorage.AnimateMist);
        contrast.SetIsOnWithoutNotify(SettingsStorage.HighContrast);
        RefreshValueLabels();
        UpdateInterface();
    }

    private void FillDisplayOptions()
    {
        var modes = new List<string>();
        foreach (string name in QualitySettings.names)
            modes.Add(name == "Mobile" ? "Производительность" : name == "PC" ? "Качество" : name);
        quality.ClearOptions();
        quality.AddOptions(modes);
        resolutions.Clear();
        resolution.ClearOptions();
        foreach (Resolution displayMode in Screen.resolutions)
            EnsureResolution(displayMode.width, displayMode.height);
    }

    private int EnsureResolution(int width, int height)
    {
        var size = new Vector2Int(width, height);
        int index = resolutions.IndexOf(size);
        if (index >= 0)
            return index;

        resolutions.Add(size);
        resolution.options.Add(new TMP_Dropdown.OptionData($"{width} × {height}"));
        return resolutions.Count - 1;
    }

    private void UpdateInterface()
    {
        if (backdrop != null)
            backdrop.SetWeatherMotion(clouds.isOn, mist.isOn);
        foreach (Graphic surface in contrastSurfaces)
            surface.enabled = contrast.isOn;
    }

    private void RefreshValueLabels()
    {
        volumeValue.text = $"{Mathf.RoundToInt(volumeSlider.value * 100f)}%";
        musicValue.text = $"{Mathf.RoundToInt(musicSlider.value * 100f)}%";
        effectsValue.text = $"{Mathf.RoundToInt(effectsSlider.value * 100f)}%";
        sensitivityValue.text = sensitivitySlider.value.ToString("0.00");
        fieldOfViewValue.text = $"{fieldOfViewSlider.value:0}°";
    }
}
