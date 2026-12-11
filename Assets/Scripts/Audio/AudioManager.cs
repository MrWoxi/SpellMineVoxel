using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance;

    public AudioMixer mixer;
    public AudioSource musicSource;
    public List<AudioClip> menuTracks;
    public List<AudioClip> gameTracks;
    public List<AudioClip> ambienceClips;

    private int musicIndex;
    private bool isGameMusic;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    void Start()
    {
        foreach (var clip in ambienceClips)
        {
            if (clip == null) continue;
            var go = new GameObject("Ambience_" + clip.name);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.volume = 0.5f;
            if (mixer != null) src.outputAudioMixerGroup = FindGroup("Ambience");
            src.Play();
        }
    }

    public void PlayMenuMusic() { isGameMusic = false; musicIndex = -1; PlayNext(); }
    public void PlayGameMusic() { isGameMusic = true;  musicIndex = -1; PlayNext(); }

    public void PlaySound(AudioClip clip)
    {
        if (clip == null) return;
        AudioSource.PlayClipAtPoint(clip, Camera.main.transform.position, 0.5f);
    }

    void PlayNext()
    {
        var tracks = isGameMusic ? gameTracks : menuTracks;
        if (tracks == null || tracks.Count == 0) return;
        musicIndex = (musicIndex + 1) % tracks.Count;
        musicSource.clip = tracks[musicIndex];
        musicSource.loop = false;
        musicSource.volume = 0.35f;
        musicSource.Play();
    }

    void Update()
    {
        if (musicSource != null && !musicSource.isPlaying)
            PlayNext();
    }

    AudioMixerGroup FindGroup(string groupName)
    {
        var groups = mixer.FindMatchingGroups(groupName);
        return groups.Length > 0 ? groups[0] : null;
    }
}