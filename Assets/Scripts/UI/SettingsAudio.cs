using System;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
[DisallowMultipleComponent]
public sealed class SettingsAudio : MonoBehaviour
{
    [SerializeField] private bool music;

    internal static event Action<float, float> VolumeChanged;
    private static float musicVolume = 1f;
    private static float effectsVolume = 1f;

    private AudioSource source;
    private float baseVolume;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize() => ApplySaved();

    internal static void ApplySaved() => Apply(SettingsStorage.Volume, SettingsStorage.Music, SettingsStorage.Effects);

    public static void Apply(float master, float music, float effects)
    {
        AudioListener.volume = master;
        musicVolume = music;
        effectsVolume = effects;
        VolumeChanged?.Invoke(music, effects);
    }

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        baseVolume = source.volume;
    }

    private void OnEnable()
    {
        VolumeChanged += UpdateVolume;
        UpdateVolume(musicVolume, effectsVolume);
    }

    private void OnDisable() => VolumeChanged -= UpdateVolume;

    private void UpdateVolume(float musicLevel, float effectsLevel) =>
        source.volume = baseVolume * (music ? musicLevel : effectsLevel);
}
