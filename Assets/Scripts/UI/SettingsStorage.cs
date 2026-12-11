using UnityEngine;

public static class SettingsStorage
{
    private const string VolumeKey = "settings.masterVolume";
    private const string MusicKey = "settings.musicVolume";
    private const string EffectsKey = "settings.effectsVolume";
    private const string SensitivityKey = "settings.mouseSensitivity";
    private const string InvertYKey = "settings.invertY";
    private const string FieldOfViewKey = "settings.fieldOfView";
    private const string FullscreenKey = "settings.fullscreen";
    private const string QualityKey = "settings.quality";
    private const string ResolutionWidthKey = "settings.resolutionWidth";
    private const string ResolutionHeightKey = "settings.resolutionHeight";

    public const float DefaultVolume = 0.8f;
    public const float DefaultSensitivity = 0.2f;
    public const int DefaultFieldOfView = 60;
    public const int MinFieldOfView = 50;
    public const int MaxFieldOfView = 100;

    public static float Volume => PlayerPrefs.GetFloat(VolumeKey, DefaultVolume);
    public static float Music => PlayerPrefs.GetFloat(MusicKey, 1f);
    public static float Effects => PlayerPrefs.GetFloat(EffectsKey, 1f);
    public static float MouseSensitivity => PlayerPrefs.GetFloat(SensitivityKey, DefaultSensitivity);
    public static bool InvertY => PlayerPrefs.GetInt(InvertYKey, 0) != 0;
    public static int FieldOfView => Mathf.Clamp(PlayerPrefs.GetInt(FieldOfViewKey, DefaultFieldOfView), MinFieldOfView, MaxFieldOfView);
    public static bool Fullscreen => PlayerPrefs.GetInt(FullscreenKey, Screen.fullScreen ? 1 : 0) != 0;
    public static int QualityLevel => PlayerPrefs.GetInt(QualityKey, QualitySettings.GetQualityLevel());
    public static int ResolutionWidth => PlayerPrefs.GetInt(ResolutionWidthKey, Screen.currentResolution.width);
    public static int ResolutionHeight => PlayerPrefs.GetInt(ResolutionHeightKey, Screen.currentResolution.height);

    public static bool AnimateClouds => PlayerPrefs.GetInt("settings.animateClouds", 1) != 0;
    public static bool AnimateMist => PlayerPrefs.GetInt("settings.animateMist", 1) != 0;
    public static bool HighContrast => PlayerPrefs.GetInt("settings.highContrast", 0) != 0;

    public static void StoreAudio(float volume, float music, float effects)
    {
        PlayerPrefs.SetFloat(VolumeKey, Mathf.Clamp01(volume));
        PlayerPrefs.SetFloat(MusicKey, Mathf.Clamp01(music));
        PlayerPrefs.SetFloat(EffectsKey, Mathf.Clamp01(effects));
        ApplyAudio();
    }

    public static void StoreLook(float sensitivity, bool invertY, int fieldOfView)
    {
        PlayerPrefs.SetFloat(SensitivityKey, Mathf.Clamp(sensitivity, .05f, 1f));
        PlayerPrefs.SetInt(InvertYKey, invertY ? 1 : 0);
        PlayerPrefs.SetInt(FieldOfViewKey, Mathf.Clamp(fieldOfView, MinFieldOfView, MaxFieldOfView));
    }

    public static void StoreDisplay(bool fullscreen, int qualityLevel, Vector2Int resolution)
    {
        PlayerPrefs.SetInt(FullscreenKey, fullscreen ? 1 : 0);
        PlayerPrefs.SetInt(QualityKey, Mathf.Clamp(qualityLevel, 0, QualitySettings.names.Length - 1));
        PlayerPrefs.SetInt(ResolutionWidthKey, resolution.x);
        PlayerPrefs.SetInt(ResolutionHeightKey, resolution.y);
        ApplyDisplay();
    }

    public static void StoreInterface(bool animateClouds, bool animateMist, bool highContrast)
    {
        PlayerPrefs.SetInt("settings.animateClouds", animateClouds ? 1 : 0);
        PlayerPrefs.SetInt("settings.animateMist", animateMist ? 1 : 0);
        PlayerPrefs.SetInt("settings.highContrast", highContrast ? 1 : 0);
    }

    public static void ApplyAudio() => SettingsAudio.Apply(Volume, Music, Effects);

    public static void ApplySaved()
    {
        ApplyAudio();
        ApplyDisplay();
    }

    private static void ApplyDisplay()
    {
        int quality = Mathf.Clamp(QualityLevel, 0, QualitySettings.names.Length - 1);
        if (QualitySettings.GetQualityLevel() != quality)
            QualitySettings.SetQualityLevel(quality, true);

        if (!Application.isEditor)
            Screen.SetResolution(ResolutionWidth, ResolutionHeight, Fullscreen);
    }
}
