using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

public class SfxManager : MonoBehaviour
{
    public static SfxManager Instance;

    [Header("Explosions")]
    public List<AudioClip> smallExplosions;
    public List<AudioClip> bigExplosions;

    [Header("Archer")]
    public AudioClip bowDraw;
    public AudioClip bowRelease;

    [Header("Swordman")]
    public List<AudioClip> swordSwings;
    public AudioClip swordClash;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private static AudioMixerGroup GetSfxGroup()
    {
        if (AudioManager.Instance != null && AudioManager.Instance.mixer != null)
        {
            var groups = AudioManager.Instance.mixer.FindMatchingGroups("SFX");
            if (groups.Length > 0) return groups[0];
        }
        return null;
    }

    public static void PlayAt(AudioClip clip, Vector3 pos, float volume = 1f)
    {
        if (clip == null) return;
        var go = new GameObject("SFX_" + clip.name);
        go.transform.position = pos;
        var src = go.AddComponent<AudioSource>();
        src.clip = clip;
        src.volume = volume;
        src.pitch = Random.Range(0.93f, 1.07f);
        src.spatialBlend = 1f;
        src.minDistance = 5f;
        src.maxDistance = 60f;
        src.rolloffMode = AudioRolloffMode.Linear;
        
        src.outputAudioMixerGroup = GetSfxGroup();

        src.Play();
        Destroy(go, clip.length + 0.5f);
    }

    public void PlayExplosion(Vector3 pos, bool big)
    {
        List<AudioClip> allExplosions = new List<AudioClip>();
        if (smallExplosions != null) allExplosions.AddRange(smallExplosions);
        if (bigExplosions != null) allExplosions.AddRange(bigExplosions);

        if (allExplosions.Count == 0) return;

        AudioClip clip = allExplosions[Random.Range(0, allExplosions.Count)];

        var go = new GameObject("SFX_Explosion");
        go.transform.position = pos;
        var src = go.AddComponent<AudioSource>();
        src.clip = clip;
        src.spatialBlend = 1f; 
        src.minDistance = 5f;
        src.maxDistance = 60f;
        
        src.outputAudioMixerGroup = GetSfxGroup();

        if (Random.value > 0.5f) 
        {
            src.volume = 1.0f;
            src.pitch = Random.Range(0.8f, 0.9f); 
        }
        else
        {
            src.volume = 0.6f;
            src.pitch = Random.Range(1.1f, 1.2f); 
        }

        src.Play();
        Destroy(go, clip.length + 0.5f);
    }

    public void PlayBowDraw(Vector3 pos)    => PlayAt(bowDraw, pos, 0.8f);
    public void PlayBowRelease(Vector3 pos) => PlayAt(bowRelease, pos, 1f);

    public void PlaySwordSwing(Vector3 pos)
    {
        if (swordSwings == null || swordSwings.Count == 0) return;
        PlayAt(swordSwings[Random.Range(0, swordSwings.Count)], pos, 0.8f);
    }

    public void PlaySwordClash(Vector3 pos) => PlayAt(swordClash, pos, 1f);
}