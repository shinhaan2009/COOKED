using System;
using UnityEngine;

/// <summary>의뢰의 소리. 씬의 "Village jobs"에 하나 두고, 어디서나 JobSounds.Play(종류, 자리)로 낸다. 모두 실제 녹음이다 (Audio/CREDITS.txt).</summary>
public class JobSounds : MonoBehaviour
{
    public enum Kind { Tick, Go, Win, Lose, Coin, Glass, Throw, Crunch, Squash, Pickup }

    [Serializable]
    public class Set
    {
        public Kind kind;
        public AudioClip[] clips;
        [Range(0f, 1f)] public float volume = 0.7f;
    }

    [SerializeField] Set[] sets = new Set[0];

    static JobSounds instance;

    AudioSource[] voices;
    int next;

    void Awake()
    {
        instance = this;
        voices = new AudioSource[8];
        for (int i = 0; i < voices.Length; i++)
        {
            voices[i] = new GameObject("Voice").AddComponent<AudioSource>();
            voices[i].transform.SetParent(transform, false);
            voices[i].playOnAwake = false;
            voices[i].rolloffMode = AudioRolloffMode.Linear;
            voices[i].minDistance = 5f;
            voices[i].maxDistance = 45f;
        }
        Growth.Earned += OnEarned;
    }

    void OnDestroy() => Growth.Earned -= OnEarned;

    void OnEarned(int xp, int money)
    {
        if (money > 0) Play(Kind.Coin);
    }

    /// <summary>자리를 주면 그곳에서, 안 주면 귀 옆에서 들린다.</summary>
    public static void Play(Kind kind, Vector3? where = null)
    {
        if (instance == null) return;
        Set set = Array.Find(instance.sets, s => s.kind == kind);
        if (set == null || set.clips.Length == 0) return;
        AudioSource voice = instance.voices[instance.next = (instance.next + 1) % instance.voices.Length];
        voice.transform.position = where ?? Vector3.zero;
        voice.spatialBlend = where.HasValue ? 0.7f : 0f;
        voice.pitch = where.HasValue ? UnityEngine.Random.Range(0.93f, 1.07f) : 1f;
        voice.clip = set.clips[UnityEngine.Random.Range(0, set.clips.Length)];
        voice.volume = set.volume;
        voice.Play();
    }
}
