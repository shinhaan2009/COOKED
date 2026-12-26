using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 토마톨리오가 배식구 문에서 형을 목격하는 장면. 이 물체의 상자(Trigger)에 들어가면 시작하고, 끝나면 요리사들이 덤빈다.
/// 끓는 팬에서 형이 산 채로 요리되고(Cook), 토마토 파스타가 되어 나와(Serve), 손님이 게걸스럽게 먹는다(Devour).
/// 대사는 Assets/Story/Lines의 파일 세 개, 구도는 자식 물체 Shots에서 고친다.
/// 대사마다 말하는 인물을 비추므로 대사를 늘리거나 줄여도 된다. 다시 시작하면 이미 본 장면은 건너뛴다.
/// </summary>
[RequireComponent(typeof(BoxCollider), typeof(StoryCamera))]
public class BrotherScene : MonoBehaviour
{
    [Header("대사")]
    [Tooltip("형을 처음 보았을 때")]
    [SerializeField] TextAsset seeing;
    [Tooltip("손님이 뜯어 먹은 뒤")]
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
    [Tooltip("소스로 더러워진 손님")]
    [SerializeField] Material dinerMessy;
    [Tooltip("장면 동안 토마톨리오가 서는 자리. 쓰러지면 여기서 다시 시작한다")]
    [SerializeField] Transform witnessSpot;

    [Header("요리")]
    [Tooltip("화덕, 팬, 로봇 팔")]
    [SerializeField] Animator cooker;
    [SerializeField] SauceBoil boil;
    [SerializeField] GameObject dish, dishEaten;
    [SerializeField] StoryEffects effects;
    [SerializeField] PhotoPost post;

    [Header("구도")]
    [SerializeField] StoryShot doorShot;
    [SerializeField] StoryShot panShot, dunkShot, pourShot, dishShot, feastShot, mouthShot, biteShot, brotherShot, playerShot, dinerShot;

    [Header("소리")]
    [SerializeField] AudioClip dread;
    [SerializeField] AudioClip boiling, dunk, scream, noodles, shutter, slurp, bite, sting;
    [SerializeField, Range(0f, 1f)] float volume = 0.7f;

    const float WalkTime = 0.7f, DoorTime = 1.9f, PanTime = 2.2f, ScreamTime = 1.3f, PointTime = 1.1f, BackTime = 0.9f;
    // 동작 속의 때 (초): 판이 머리에 닿음, 소스 위로 솟음, 면이 떨어짐, 포크가 박힘, 살이 뜯김
    const float PressHit = 0.55f, Surface = 2.2f, DunkEnd = 2.95f, NoodleHit = 0.72f, StabHit = 0.32f, TornOff = 0.8f, TearEnd = 2.1f;
    const float DishTime = 2.6f, FeastTime = 2.4f, MouthTime = 1.6f;
    const float Blend = 0.15f;

    static bool seen;

    StoryCamera view;
    PlayerHealth player;
    TomatoFace playerFace;
    PlayerStats playerStats;
    AudioSource sounds, music, pot;
    float musicGoal, potGoal;
    bool started, plated;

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
        sounds = AddSource(false);
        pot = AddSource(true);
        pot.clip = boiling;
        pot.volume = 0f;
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
        ShowPan();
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
        pot.volume = Mathf.MoveTowards(pot.volume, potGoal * volume, Time.deltaTime * 1.5f);
        if (pot.volume > 0f && !pot.isPlaying && pot.clip != null) pot.Play();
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

        yield return Cook();
        yield return Serve();
        yield return Devour();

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

    // 끓는 소스 속의 형. 로봇 팔이 눌러 담그고, 면을 쏟아붓는다
    IEnumerator Cook()
    {
        view.Cut(panShot);
        potGoal = 1f;
        yield return new WaitForSeconds(PanTime);
        yield return Dialogue.Play(seeing);

        view.Cut(dunkShot);
        brotherFace.Resting = TomatoFace.Expression.Surprised;
        cooker.CrossFadeInFixedTime("Press", 0.1f);
        brother.CrossFadeInFixedTime("Dunk", 0.1f);
        yield return new WaitForSeconds(PressHit);
        brotherFace.Resting = TomatoFace.Expression.Pain;
        Sound(dunk);
        boil.Fury = 3.5f;
        effects.Splash(HeadOf(0.35f), 2.2f, 40);
        effects.Steam(HeadOf(0.2f), 18, 1.1f, 0.6f);
        yield return new WaitForSeconds(Surface - PressHit);
        brotherFace.Resting = TomatoFace.Expression.Surprised;
        Sound(scream);
        boil.Fury = 3f;
        effects.Splash(HeadOf(0.5f), 2.6f, 50);
        yield return new WaitForSeconds(DunkEnd - Surface);

        view.Cut(pourShot);
        cooker.CrossFadeInFixedTime("Pour", 0.1f);
        brother.CrossFadeInFixedTime("Smother", 0.1f);
        yield return new WaitForSeconds(NoodleHit);
        brotherFace.Resting = TomatoFace.Expression.Pain;
        Sound(noodles);
        boil.Fury = 4f;
        effects.Splash(HeadOf(0.6f), 2.4f, 45);
        effects.Steam(HeadOf(0.4f), 40, 1.6f, 0.9f, 3f);
        yield return new WaitForSeconds(0.35f);
    }

    // 김이 걷히면 접시 위의 토마토 파스타. 사진이 찍힌다
    IEnumerator Serve()
    {
        bool served = false;
        StartCoroutine(effects.Cover(new Color(0.93f, 0.88f, 0.82f), 0.4f, 0.25f, 1.1f, () => { ShowDish(dish); potGoal = 0f; view.Cut(dishShot); served = true; }));
        while (!served) yield return null;
        brother.Play("Devoured");
        yield return new WaitForSeconds(1.3f);
        Sound(shutter);
        if (post != null) yield return post.Take();
        StartCoroutine(effects.Cover(new Color(1f, 1f, 1f, 0.85f), 0f, 0.04f, 0.35f));
        yield return new WaitForSeconds(DishTime);
    }

    // 손님이 퍼 먹고, 형을 찍어 뜯어 먹는다
    IEnumerator Devour()
    {
        Dirty();
        diner.CrossFadeInFixedTime("Gorge", 0.1f);
        view.Cut(feastShot);
        Sound(slurp);
        if (post != null) post.Hide();
        for (float t = 0f; t < FeastTime; t += 0.4f)
        {
            effects.Splash(diner.transform.TransformPoint(PlateEdge), 1.3f, 6, 0.7f);
            yield return new WaitForSeconds(0.4f);
        }
        view.Cut(mouthShot);
        Sound(slurp);
        yield return new WaitForSeconds(MouthTime);

        ShowDish(dishEaten);
        view.Cut(biteShot);
        diner.CrossFadeInFixedTime("Tear", 0.05f);
        brother.CrossFadeInFixedTime("Stabbed", 0.05f);
        brotherFace.Resting = TomatoFace.Expression.Pain;
        yield return new WaitForSeconds(StabHit);
        brotherFace.Resting = TomatoFace.Expression.Surprised;
        Sound(bite);
        Sound(scream);
        Vector3 wound = diner.transform.TransformPoint(Wound);
        effects.Splash(wound, 1.8f, 30);
        yield return new WaitForSeconds(TornOff - StabHit);
        effects.Splash(wound, 2.4f, 45);
        yield return new WaitForSeconds(TearEnd - TornOff);
        view.Cut(playerShot);
        yield return new WaitForSeconds(ScreamTime);
        brother.CrossFadeInFixedTime("Reach", 0.3f);
        diner.CrossFadeInFixedTime("Gorge", 0.4f);
        brotherFace.Resting = TomatoFace.Expression.Sad;
        view.Cut(brotherShot);
        Sound(slurp);
        yield return new WaitForSeconds(0.8f);
        yield return Dialogue.Play(afterBite);
    }

    // 손님이 보기에 형의 어깨와 접시 가장자리 (손님의 자리 기준)
    static readonly Vector3 Wound = new Vector3(-0.1f, 1.32f, 1.17f), PlateEdge = new Vector3(-0.1f, 1.15f, 1.2f);

    Vector3 HeadOf(float height) => effects.transform.position + Vector3.up * height;

    void ShowPan()
    {
        plated = false;
        cooker.gameObject.SetActive(true);
        boil.gameObject.SetActive(true);
        dish.SetActive(false);
        dishEaten.SetActive(false);
        Draped(false);
    }

    void ShowDish(GameObject which)
    {
        plated = true;
        cooker.gameObject.SetActive(false);
        boil.gameObject.SetActive(false);
        dish.SetActive(which == dish);
        dishEaten.SetActive(which == dishEaten);
        Draped(true);
    }

    // 형의 몸에 감긴 면은 접시에 담긴 뒤에만 보인다
    void Draped(bool on)
    {
        foreach (var part in brother.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (part.name == "Brother_Pasta") part.enabled = on;
    }

    void Dirty()
    {
        foreach (var part in diner.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (part.name == "Diner_Mesh") part.sharedMaterial = dinerMessy;
    }

    // 장면이 끝난 뒤의 모습. 다시 시작했을 때도 쓴다
    void Aftermath()
    {
        ShowDish(dishEaten);
        Dirty();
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
            view.Cut(plated ? brotherShot : dunkShot);
            brotherFace.Resting = line.Mood ?? TomatoFace.Expression.Pain;
        }
        else if (Is(line, dinerName)) view.Cut(dinerShot);
    }

    static bool Is(DialogueLine line, string who) => line.Speaker != "" && line.Speaker.IndexOf(who, System.StringComparison.OrdinalIgnoreCase) >= 0;

    void Sound(AudioClip clip)
    {
        if (clip != null) sounds.PlayOneShot(clip);
    }
}
