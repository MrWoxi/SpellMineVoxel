using System;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
[DisallowMultipleComponent]
public sealed class SettingsAudio : MonoBehaviour
{
    [SerializeField] private bool music;

    private static event Action<float, float> VolumeChanged;
    private static float musicVolume = 1f;
    private static float effectsVolume = 1f;

    private AudioSource source;
    private float baseVolume;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize() => SettingsStorage.ApplyAudio();

    public static void Apply(float master, float music, float effects)
    {
        AudioListener.volume = master;
        musicVolume = music;
        effectsVolume = effects;
        
        var audioManager = AudioManager.Instance;
        if (audioManager != null && audioManager.mixer != null)
        {
            float musicDb = music <= 0.0001f ? -80f : Mathf.Log10(music) * 20f;
            float effectsDb = effects <= 0.0001f ? -80f : Mathf.Log10(effects) * 20f;
            
            audioManager.mixer.SetFloat("MusicVolume", musicDb);
            audioManager.mixer.SetFloat("SFXVolume", effectsDb);
        }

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
