using UnityEngine;

internal static class SettingsDisplay
{
    internal static void ApplySaved()
    {
        int quality = Mathf.Clamp(SettingsStorage.QualityLevel, 0, QualitySettings.names.Length - 1);
        if (QualitySettings.GetQualityLevel() != quality)
            QualitySettings.SetQualityLevel(quality, true);

        if (!Application.isEditor)
            Screen.SetResolution(SettingsStorage.ResolutionWidth, SettingsStorage.ResolutionHeight, SettingsStorage.Fullscreen);
    }
}
