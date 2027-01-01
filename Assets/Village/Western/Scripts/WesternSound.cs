using UnityEngine;

/// <summary>
/// 마을의 소리. 바람은 VillageWind의 세기를 따라 커지고, 풍차가 삐걱거리고, 주인공이 걸으면 부츠와 박차가 울린다.
/// 총을 쏘면 모든 소리가 물러나고 메아리만 남았다가 천천히 돌아온다.
/// </summary>
public class WesternSound : MonoBehaviour
{
    [Header("바람")]
    [SerializeField] AudioClip windLow, windHowl;
    [SerializeField, Range(0f, 1f)] float windVolume = 0.32f;

    [Header("걸음")]
    [SerializeField] AudioClip[] boots = new AudioClip[0], boards = new AudioClip[0], spurs = new AudioClip[0];
    [SerializeField, Range(0f, 1f)] float stepVolume = 0.55f, spurVolume = 0.3f;

    [Header("멀리서 들리는 것")]
    [SerializeField] AudioClip[] creaks = new AudioClip[0];
    [SerializeField] AudioClip crow, bell;
    [Tooltip("풍차가 있는 곳")]
    [SerializeField] Vector3 windPump = new Vector3(11.5f, 6f, 52.6f);
    [SerializeField] Vector3 bellTower = new Vector3(-7.7f, 5f, 4f);

    [Header("총성")]
    [SerializeField] AudioClip echo;
    [SerializeField, Range(0f, 1f)] float echoVolume = 0.6f;

    const float Hush = 0.12f, HushTime = 2.6f, ReturnTime = 6f;
    const float Quiet = 0.35f;                               // 집과 가게 안에서 들리는 바깥 소리의 비율

    AudioSource low, howl, step, far;
    Transform player;
    float hushedAt = -100f, nextCreak, nextCrow, nextBell, indoors = 1f, hold = 1f, holdGoal = 1f;
    int lastStep;

    /// <summary>0이면 바깥 소리를 모두 죽인다. 대치의 침묵에 쓴다.</summary>
    public void Hold(float amount) => holdGoal = amount;

    void Awake()
    {
        low = Voice(windLow, true);
        howl = Voice(windHowl, true);
        step = Voice(null, false);
        far = Voice(null, false);
        far.gameObject.name = "Far sound";
        far.spatialBlend = 0.85f;
        far.rolloffMode = AudioRolloffMode.Linear;
        far.minDistance = 6f;
        far.maxDistance = 90f;
        nextCreak = Time.time + 4f;
        nextCrow = Time.time + Random.Range(12f, 25f);
        nextBell = Time.time + Random.Range(60f, 120f);
    }

    AudioSource Voice(AudioClip clip, bool loop)
    {
        var source = new GameObject("Sound").AddComponent<AudioSource>();
        source.transform.SetParent(transform, false);
        source.clip = clip;
        source.loop = loop;
        source.playOnAwake = false;
        source.dopplerLevel = 0f;
        source.volume = loop ? 0f : 1f;
        if (!loop || clip == null) return source;
        source.time = Random.Range(0f, clip.length * 0.9f);
        source.Play();
        return source;
    }

    void Start()
    {
        var movement = FindAnyObjectByType<TomatoMovement>();
        if (movement != null) player = movement.transform;
    }

    void OnEnable()
    {
        StepMarks.Stepped += OnStep;
        Revolver.Shot += OnShot;
    }

    void OnDisable()
    {
        StepMarks.Stepped -= OnStep;
        Revolver.Shot -= OnShot;
    }

    void Update()
    {
        if (Time.deltaTime <= 0f) return;
        bool outside = WesternFilm.Now == null || WesternFilm.Now.Outdoors;
        indoors = Mathf.MoveTowards(indoors, outside ? 1f : Quiet, Time.deltaTime);
        hold = Mathf.MoveTowards(hold, holdGoal, Time.deltaTime * 1.4f);
        float after = Mathf.Lerp(Hush, 1f, Mathf.SmoothStep(0f, 1f, (Time.time - hushedAt - HushTime) / ReturnTime));
        float open = indoors * hold * after, wind = VillageWind.Strength;
        low.volume = windVolume * open * Mathf.Lerp(0.45f, 1f, wind);
        howl.volume = windVolume * open * Mathf.SmoothStep(0f, 1.1f, wind * 1.3f - 0.1f);
        howl.pitch = Mathf.Lerp(0.88f, 1.08f, wind);

        if (open < 0.6f || far.isPlaying) return;
        // 바람이 셀수록 풍차가 자주 삐걱거린다
        if (Time.time > nextCreak && creaks.Length > 0)
        {
            nextCreak = Time.time + Random.Range(3.5f, 9f) * Mathf.Lerp(1.5f, 0.6f, wind);
            Far(creaks[Random.Range(0, creaks.Length)], windPump, 0.5f, Random.Range(0.85f, 1.05f));
        }
        else if (Time.time > nextCrow)
        {
            nextCrow = Time.time + Random.Range(18f, 50f);
            Vector2 way = Random.insideUnitCircle.normalized * 18f;
            Far(crow, (player != null ? player.position : Vector3.zero) + new Vector3(way.x, 7f, way.y), 0.4f, Random.Range(0.85f, 1f));
        }
        else if (Time.time > nextBell)
        {
            nextBell = Time.time + Random.Range(110f, 220f);
            Far(bell, bellTower, 0.35f, 1f);
        }
    }

    void Far(AudioClip clip, Vector3 place, float volume, float pitch)
    {
        if (clip == null) return;
        far.transform.position = place;
        far.clip = clip;
        far.volume = volume;
        far.pitch = pitch;
        far.Play();
    }

    void OnStep(Transform who, bool soft, float speed)
    {
        if (who != player) return;
        AudioClip[] sounds = soft ? boots : boards;
        if (sounds.Length == 0) return;
        lastStep = (lastStep + Random.Range(1, sounds.Length)) % sounds.Length;      // 같은 소리를 잇달아 내지 않는다
        float force = Mathf.Lerp(0.55f, 1f, speed / 2f);
        step.pitch = Random.Range(0.93f, 1.06f);
        step.PlayOneShot(sounds[lastStep], stepVolume * force);
        if (spurs.Length > 0) step.PlayOneShot(spurs[Random.Range(0, spurs.Length)], spurVolume * force * Random.Range(0.6f, 1f));
    }

    void OnShot(Vector3 from, Vector3 to)
    {
        hushedAt = Time.time;
        far.Stop();
        step.pitch = Random.Range(0.96f, 1.02f);
        if (echo != null) step.PlayOneShot(echo, echoVolume * indoors);
    }
}
