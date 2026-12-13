using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

public sealed class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    private AudioMixer mixer;
    private AudioMixerGroup effectsGroup;
    private AudioSource music;
    private AudioSource ui;
    private AudioSource[] ambience;
    private AudioClip menuMusic;
    private AudioClip gameMusic;
    private AudioClip hover;
    private AudioClip click;
    private AudioClip[] smallExplosions;
    private AudioClip[] largeExplosions;
    private AudioClip bowDraw;
    private AudioClip bowRelease;
    private AudioClip swordSwing;
    private AudioClip swordStrike;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance == null)
            new GameObject("SpellMine Audio").AddComponent<AudioManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            // Legacy scene AudioManager objects might still provide other local audio.
            enabled = false;
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        mixer = Resources.Load<AudioMixer>("Audio/MainMixer");
        effectsGroup = FindGroup("SFX");
        music = CreateSource("Music", FindGroup("Music"), .35f);
        ui = CreateSource("UI", effectsGroup, .55f);
        AudioMixerGroup ambienceGroup = FindGroup("Ambience");
        ambience = new[]
        {
            CreateSource("Ambience 1", ambienceGroup, .28f),
            CreateSource("Ambience 2", ambienceGroup, .22f),
        };
        ambience[0].clip = Clip("Ambience/environment_1");
        ambience[1].clip = Clip("Ambience/environment_2");
        menuMusic = Clip("Music/menu_background_music");
        gameMusic = Clip("Music/game_background_music");
        hover = Clip("UI/ui_hover");
        click = Clip("UI/ui_click");
        bowDraw = Clip("Enemies/Archer/bow_tension");
        bowRelease = Clip("Enemies/Archer/bow_shot");
        swordSwing = Clip("Enemies/Swordman/sword_swing");
        swordStrike = Clip("Enemies/Swordman/sword_strike");
        smallExplosions = new[] { Clip("Explosions/explosion_weak_1"), Clip("Explosions/explosion_weak_2"), Clip("Explosions/explosion_medium") };
        largeExplosions = new[] { Clip("Explosions/explosion_powerful_1"), Clip("Explosions/explosion_powerful_2") };
        SettingsAudio.VolumeChanged += ApplyVolumes;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void Start()
    {
        if (Instance == this)
            SettingsAudio.ApplySaved();
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        SettingsAudio.VolumeChanged -= ApplyVolumes;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Instance = null;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Additive || scene.name == SceneLoader.LoadingScene) return;
        bool inGame = scene.name == SceneLoader.GameScene;
        AudioClip next = inGame ? gameMusic : scene.name == SceneLoader.MenuScene ? menuMusic : null;
        if (music.clip != next)
        {
            music.Stop();
            music.clip = next;
            music.loop = true;
            if (next != null) music.Play();
        }

        foreach (var source in ambience)
        {
            if (!inGame) source.Stop();
            else if (!source.isPlaying && source.clip != null)
            {
                source.loop = true;
                source.Play();
            }
        }
    }

    private void ApplyVolumes(float musicLevel, float effectsLevel)
    {
        if (mixer != null)
        {
            mixer.SetFloat("MusicVolume", Decibels(musicLevel));
            mixer.SetFloat("SFXVolume", Decibels(effectsLevel));
        }
        else
        {
            music.volume = .35f * musicLevel;
            ui.volume = .55f * effectsLevel;
        }
        ambience[0].volume = .28f * effectsLevel;
        ambience[1].volume = .22f * effectsLevel;
    }

    public void PlaySound(AudioClip clip)
    {
        if (clip != null) ui.PlayOneShot(clip);
    }

    internal void PlayUi(bool isClick, AudioClip fallback) =>
        PlaySound((isClick ? click : hover) ?? fallback);

    internal bool PlayExplosion(Vector3 position, bool large)
    {
        AudioClip[] clips = large ? largeExplosions : smallExplosions;
        AudioClip clip = clips[Random.Range(0, clips.Length)];
        return PlaySpatial(clip, position, large ? .9f : .65f, 60f);
    }

    internal AudioClip EnemyWindup(bool ranged) => ranged ? bowDraw : swordSwing;

    internal void PlayEnemyRelease(bool ranged, Vector3 position) =>
        PlaySpatial(ranged ? bowRelease : swordStrike, position, ranged ? .72f : .65f, 20f);

    private bool PlaySpatial(AudioClip clip, Vector3 position, float volume, float maxDistance)
    {
        if (clip == null) return false;
        var source = new GameObject("SFX_" + clip.name).AddComponent<AudioSource>();
        source.transform.position = position;
        source.clip = clip;
        source.playOnAwake = false;
        source.outputAudioMixerGroup = effectsGroup;
        source.volume = effectsGroup == null ? volume * Mathf.Clamp01(SettingsStorage.Effects) : volume;
        source.pitch = Random.Range(.94f, 1.06f);
        source.spatialBlend = 1f;
        source.minDistance = 3f;
        source.maxDistance = maxDistance;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.Play();
        Destroy(source.gameObject, clip.length / source.pitch + .1f);
        return true;
    }

    private AudioSource CreateSource(string sourceName, AudioMixerGroup group, float volume)
    {
        var source = new GameObject(sourceName).AddComponent<AudioSource>();
        source.transform.SetParent(transform, false);
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.volume = volume;
        source.outputAudioMixerGroup = group;
        return source;
    }

    private AudioMixerGroup FindGroup(string group)
    {
        if (mixer == null) return null;
        var groups = mixer.FindMatchingGroups(group);
        return groups.Length == 0 ? null : groups[0];
    }

    private static AudioClip Clip(string relativePath) => Resources.Load<AudioClip>("Audio/" + relativePath);
    private static float Decibels(float level) => level <= .0001f ? -80f : Mathf.Log10(Mathf.Clamp01(level)) * 20f;
}
