using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 토마톨리오가 배식구 문에서 형을 목격하는 장면. 이 물체의 상자(Trigger)에 들어가면 시작하고, 끝나면 요리사들이 덤빈다.
/// 대사는 Assets/Story/Lines의 파일 세 개, 구도는 자식 물체 Shots에서 고친다.
/// 대사마다 말하는 인물을 비추므로 대사를 늘리거나 줄여도 된다. 다시 시작하면 이미 본 장면은 건너뛴다.
/// </summary>
[RequireComponent(typeof(BoxCollider), typeof(StoryCamera))]
public class BrotherScene : MonoBehaviour
{
    [Header("대사")]
    [Tooltip("형을 처음 보았을 때")]
    [SerializeField] TextAsset seeing;
    [Tooltip("손님이 한 조각을 먹은 뒤")]
    [SerializeField] TextAsset afterBite;
    [Tooltip("손님에게 들켰을 때")]
    [SerializeField] TextAsset caught;
    [Tooltip("대사 파일에 적는 형과 손님의 이름")]
    [SerializeField] string brotherName = "Tomatolus", dinerName = "Diner";

    [Header("목표")]
    [SerializeField] string objectiveBefore = "Find your brother";
    [SerializeField] string objectiveAfter = "Get out of the restaurant";
    [SerializeField] Transform exit;

    [Header("인물")]
    [SerializeField] Animator brother;
    [SerializeField] TomatoFace brotherFace;
    [SerializeField] Animator diner;
    [Tooltip("장면 동안 토마톨리오가 서는 자리. 쓰러지면 여기서 다시 시작한다")]
    [SerializeField] Transform witnessSpot;

    [Header("구도")]
    [SerializeField] StoryShot doorShot;
    [SerializeField] StoryShot tableShot, biteShot, brotherShot, playerShot, dinerShot;

    [Header("소리")]
    [SerializeField] AudioClip dread;
    [SerializeField] AudioClip carving, bite, sting;
    [SerializeField, Range(0f, 1f)] float volume = 0.7f;

    const float WalkTime = 0.7f, DoorTime = 1.9f, TableTime = 2.0f, TearTime = 0.27f, BiteTime = 1.9f, ScreamTime = 1.3f, PointTime = 1.1f, BackTime = 0.9f;
    const float Blend = 0.15f;

    static bool seen;

    StoryCamera view;
    PlayerHealth player;
    TomatoFace playerFace;
    PlayerStats playerStats;
    AudioSource effects, music;
    float musicGoal;
    bool started;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear()
    {
        seen = false;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    // 쓰러져 같은 씬을 다시 열 때만 본 것으로 치고, 다른 씬에 갔다 오면 처음부터 보여 준다
    static string seenIn;
    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.path != seenIn) seen = false;
    }

    /// <summary>데모가 끝났다. 음악을 줄이고, 다음에 레스토랑에 들어오면 장면을 처음부터 보여 준다.</summary>
    public void Finish()
    {
        seen = false;
        musicGoal = 0f;
    }

    void Awake()
    {
        view = GetComponent<StoryCamera>();
        effects = AddSource(false);
        music = AddSource(true);
        music.clip = dread;
        music.volume = 0f;
    }

    AudioSource AddSource(bool loop)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = loop;
        source.spatialBlend = 0f;
        source.volume = volume;
        return source;
    }

    void Start()
    {
        player = FindAnyObjectByType<PlayerHealth>();
        playerFace = player.GetComponentInChildren<TomatoFace>();
        playerStats = player.GetComponent<PlayerStats>();
        Enemy.Unaware = !seen;
        if (seen)
        {
            Aftermath();
            return;
        }
        brotherFace.Resting = TomatoFace.Expression.Pain;
        Objectives.Set(objectiveBefore);
    }

    void OnDestroy()
    {
        Dialogue.LineStarted -= OnLine;
        if (!started) return;
        StoryScene.Playing = false;
        PlayerControl.Unlock(this);
    }

    void Update()
    {
        music.volume = Mathf.MoveTowards(music.volume, musicGoal * volume, Time.deltaTime * 0.5f);
        if (music.volume > 0f && !music.isPlaying && music.clip != null) music.Play();
    }

    void OnTriggerEnter(Collider other)
    {
        if (seen || started || other.GetComponentInParent<PlayerHealth>() != player || player.IsDead) return;
        started = true;
        StartCoroutine(Play());
    }

    IEnumerator Play()
    {
        StoryScene.Playing = true;
        PlayerControl.Lock(this);
        Objectives.Clear();
        Dialogue.LineStarted += OnLine;
        musicGoal = 1f;

        // 문 앞에서 멈춰 선다
        view.Begin();
        view.Cut(doorShot);
        playerFace.Resting = TomatoFace.Expression.Surprised;
        yield return WalkToSpot();
        yield return new WaitForSeconds(DoorTime);

        // 접시 위의 형과 써는 손님
        view.Cut(tableShot);
        Sound(carving);
        yield return new WaitForSeconds(TableTime);
        yield return Dialogue.Play(seeing);

        // 한 조각을 떼어 먹는다
        view.Cut(biteShot);
        diner.CrossFadeInFixedTime("Bite", Blend);
        yield return new WaitForSeconds(TearTime);
        Sound(bite);
        brother.CrossFadeInFixedTime("Scream", 0.08f);
        yield return new WaitForSeconds(BiteTime);
        view.Cut(playerShot);
        yield return new WaitForSeconds(ScreamTime);
        brother.CrossFadeInFixedTime("Reach", 0.3f);
        diner.CrossFadeInFixedTime("Carve", 0.4f);
        brotherFace.Resting = TomatoFace.Expression.Sad;
        view.Cut(brotherShot);
        yield return new WaitForSeconds(0.8f);
        yield return Dialogue.Play(afterBite);

        // 들킨다
        view.Cut(dinerShot);
        diner.CrossFadeInFixedTime("Point", Blend);
        brother.CrossFadeInFixedTime("Limp", 0.5f);
        brotherFace.Resting = TomatoFace.Expression.Pain;
        Sound(sting);
        yield return new WaitForSeconds(PointTime);
        yield return Dialogue.Play(caught);

        // 싸움으로 넘어간다
        seen = true;
        seenIn = gameObject.scene.path;
        player.SetRestart(witnessSpot.position + Vector3.up * 0.05f, witnessSpot.eulerAngles.y);
        Dialogue.LineStarted -= OnLine;
        view.Cut(doorShot);
        yield return new WaitForSeconds(0.35f);
        view.End(BackTime);
        player.GetComponent<TomatoMovement>().StopFacing();
        Enemy.Unaware = false;
        Enemy.Alarm(brother.transform.position, 8f);
        Aftermath();
        PlayerControl.Unlock(this);
        StoryScene.Playing = false;
    }

    // 장면이 끝난 뒤의 모습. 다시 시작했을 때도 쓴다
    void Aftermath()
    {
        brother.CrossFadeInFixedTime("Limp", 0.3f);
        diner.CrossFadeInFixedTime("Cower", 0.3f);
        brotherFace.Resting = TomatoFace.Expression.Pain;
        playerFace.Resting = TomatoFace.Expression.Angry;
        musicGoal = 0.45f;
        Objectives.Set(objectiveAfter, exit);
    }

    IEnumerator WalkToSpot()
    {
        var body = player.GetComponent<CharacterController>();
        player.GetComponent<TomatoMovement>().Face(witnessSpot.eulerAngles.y);
        for (float left = WalkTime; left > 0f; left -= Time.deltaTime)
        {
            Vector3 way = witnessSpot.position - player.transform.position;
            way.y = 0f;
            if (Time.deltaTime > 0f) body.Move(way * Mathf.Min(1f, Time.deltaTime / Mathf.Max(left, Time.deltaTime)));
            yield return null;
        }
    }

    // 말하는 인물을 비추고 표정을 맞춘다
    void OnLine(DialogueLine line)
    {
        if (line.SaidBy(playerStats))
        {
            view.Cut(playerShot);
            playerFace.Resting = line.Mood ?? TomatoFace.Expression.Surprised;
        }
        else if (Is(line, brotherName))
        {
            view.Cut(brotherShot);
            brotherFace.Resting = line.Mood ?? TomatoFace.Expression.Pain;
        }
        else if (Is(line, dinerName)) view.Cut(dinerShot);
    }

    static bool Is(DialogueLine line, string who) => line.Speaker != "" && line.Speaker.IndexOf(who, System.StringComparison.OrdinalIgnoreCase) >= 0;

    void Sound(AudioClip clip)
    {
        if (clip != null) effects.PlayOneShot(clip);
    }
}
