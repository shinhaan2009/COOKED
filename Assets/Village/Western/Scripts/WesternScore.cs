using System.Collections;
using UnityEngine;

/// <summary>
/// 마을의 음악. 대부분은 조용하고, 가끔 악기 하나가 짧은 가락을 연주한 뒤 다시 조용해진다.
/// 도착 장면과 대치에서는 그 장면의 곡을 처음부터 들려준다. 총성이 울리면 음악은 끊긴다.
/// </summary>
public class WesternScore : MonoBehaviour
{
    [Tooltip("혼자 있을 때 가끔 들리는 가락")]
    [SerializeField] AudioClip[] wandering = new AudioClip[0];

    [Tooltip("총성이 잦아든 뒤의 짧은 가락")]
    [SerializeField] AudioClip aftermath;

    [Tooltip("가락과 가락 사이의 조용한 시간 (초)")]
    [SerializeField] Vector2 silence = new Vector2(45f, 90f);

    [SerializeField, Range(0f, 1f)] float wanderVolume = 0.38f, sceneVolume = 0.75f;

    const float ShotFade = 0.05f, AftermathWait = 3.2f, Calm = 25f;

    AudioSource voice;
    Coroutine fading;
    float nextWander, nextAftermath;
    int last = -1;
    bool scene;

    /// <summary>장면의 곡이 시작된 뒤 지난 시간 (초). 컷을 음악에 맞추는 데 쓴다.</summary>
    public float Clock => voice.isPlaying ? voice.time : 0f;

    void Awake()
    {
        voice = gameObject.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.spatialBlend = 0f;
        voice.priority = 0;
        nextWander = Time.time + 20f;
    }

    void OnEnable() => Revolver.Shot += OnShot;

    void OnDisable() => Revolver.Shot -= OnShot;

    /// <summary>장면의 곡을 처음부터 들려준다. Stop을 부르거나 곡이 끝날 때까지 다른 가락은 나오지 않는다.</summary>
    public void Play(AudioClip clip) => Begin(clip, sceneVolume, true);

    void Begin(AudioClip clip, float volume, bool forScene)
    {
        if (clip == null) return;
        if (fading != null) StopCoroutine(fading);
        fading = null;
        scene = forScene;
        voice.clip = clip;
        voice.volume = volume;
        voice.time = 0f;
        voice.Play();
        nextWander = Time.time + clip.length + Random.Range(silence.x, silence.y);
    }

    public void Stop(float seconds)
    {
        if (!voice.isPlaying) return;
        if (fading != null) StopCoroutine(fading);
        fading = StartCoroutine(Fade(seconds));
    }

    IEnumerator Fade(float seconds)
    {
        for (float from = voice.volume; voice.volume > 0f;)
        {
            voice.volume = Mathf.MoveTowards(voice.volume, 0f, from * Time.deltaTime / Mathf.Max(seconds, 0.01f));
            yield return null;
        }
        voice.Stop();
        scene = false;
        fading = null;
    }

    void OnShot(Vector3 from, Vector3 to)
    {
        Stop(ShotFade);
        nextWander = Mathf.Max(nextWander, Time.time + Calm);
        nextAftermath = Time.time + AftermathWait;
    }

    void Update()
    {
        if (!voice.isPlaying) scene = false;
        WesternFilm film = WesternFilm.Now;
        if (scene || film == null || !film.Outdoors || Dialogue.Playing) return;
        if (nextAftermath > 0f && Time.time > nextAftermath)
        {
            nextAftermath = 0f;                              // 몇 발을 이어 쏘아도 마지막 한 발 뒤에 한 번만
            Begin(aftermath, wanderVolume, false);
            return;
        }
        if (voice.isPlaying || Time.time < nextWander || wandering.Length == 0) return;
        int next = Random.Range(0, wandering.Length);
        if (next == last) next = (next + 1) % wandering.Length;
        last = next;
        Begin(wandering[next], wanderVolume, false);
    }
}
