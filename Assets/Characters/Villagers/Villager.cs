using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 마을 토마토 주민. 눈을 깜박이고, 플레이어가 가까이 오면 그쪽으로 몸을 돌려 태도에 맞는 표정을 짓는다.
/// 대화 시스템에서는 Talk(초)와 Show(표정, 초)를 부르고, 이야기가 바뀌면 Attitude를 바꾼다.
/// </summary>
[RequireComponent(typeof(Animator))]
public class Villager : MonoBehaviour
{
    public enum Expression { Neutral, Smile, Angry, Surprised, Sad }
    public enum Mood { Friendly, Indifferent, Hostile }

    [Tooltip("플레이어를 대하는 태도. 가까이 왔을 때의 표정을 정한다")]
    [SerializeField] Mood mood = Mood.Friendly;

    [Tooltip("이 거리 안에 플레이어가 들어오면 알아본다 (m)")]
    [SerializeField, Min(0f)] float noticeDistance = 3f;

    [Tooltip("발은 그대로 두고 몸만 돌릴 수 있는 각도 (도)")]
    [SerializeField, Range(0f, 60f)] float maxTurn = 35f;

    [Tooltip("총에 맞았을 때 나오는 과즙의 색")]
    [SerializeField] Juice.Kind juice = Juice.Kind.Red;

    static readonly int Talking = Animator.StringToHash("Talking");
    static readonly string[] ShapeNames = { "Smile", "Angry", "Surprised", "Sad" };       // Expression의 순서 (Neutral 제외)
    const float ChangeTime = 0.18f, TurnTime = 0.35f, ForgetMargin = 0.5f;
    const float BlinkClose = 0.07f, BlinkHold = 0.04f, BlinkOpen = 0.11f;

    static readonly List<Villager> all = new List<Villager>();

    Animator animator;
    SkinnedMeshRenderer skin;
    Transform body, player;
    readonly int[] shapes = new int[ShapeNames.Length];
    readonly float[] weights = new float[ShapeNames.Length];
    int blinkShape, talkShape;
    Expression shown;
    float shownUntil = -1f, talkUntil = -1f, nextBlink, mouth, yaw, yawVelocity;
    bool noticing;

    /// <summary>씬에 있는 모든 주민.</summary>
    public static IReadOnlyList<Villager> All => all;
    public Mood Attitude { get => mood; set => mood = value; }
    public bool IsTalking => Time.time < talkUntil;
    /// <summary>플레이어가 가까이 있어 알아본 상태인가.</summary>
    public bool Noticing => noticing;
    public Transform Player => player;
    /// <summary>총에 맞는 몸.</summary>
    public ShotBody Flesh { get; private set; }
    /// <summary>플레이어와 대화 중인가. 대사 사이의 쉬는 동안에도 참이다.</summary>
    public bool Engaged { get; set; }

    /// <summary>정해진 시간 동안 손짓하며 말한다.</summary>
    public void Talk(float seconds) => talkUntil = Time.time + seconds;

    /// <summary>표정을 잠시 짓고 원래대로 돌아온다.</summary>
    public void Show(Expression what, float seconds)
    {
        shown = what;
        shownUntil = Time.time + seconds;
    }

    void OnEnable() => all.Add(this);

    void OnDisable() => all.Remove(this);

    void Awake()
    {
        animator = GetComponent<Animator>();
        skin = GetComponentInChildren<SkinnedMeshRenderer>();
        foreach (Transform bone in GetComponentsInChildren<Transform>())
            if (bone.name == "Body") body = bone;
        if (skin == null || body == null)
        {
            Debug.LogWarning("Villager: 표정 메시나 Body 뼈를 찾지 못했습니다.", this);
            enabled = false;
            return;
        }
        Flesh = ShotBody.Add(gameObject, juice);
        for (int i = 0; i < shapes.Length; i++) shapes[i] = Find(ShapeNames[i]);
        blinkShape = Find("Blink");
        talkShape = Find("Talk");
        nextBlink = Time.time + Random.Range(1f, 5f);
    }

    void Start()
    {
        var movement = FindAnyObjectByType<TomatoMovement>();
        if (movement != null) player = movement.transform;
        animator.Play("Idle", 0, Random.value);              // 주민들이 똑같이 움직이지 않게 시작 시각을 흩는다
    }

    int Find(string shape)
    {
        Mesh mesh = skin.sharedMesh;
        for (int i = 0; i < mesh.blendShapeCount; i++)
        {
            string name = mesh.GetBlendShapeName(i);
            if (name == shape || name.EndsWith("." + shape)) return i;
        }
        Debug.LogWarning($"Villager: 블렌드셰이프 {shape}이(가) 없습니다.", this);
        return -1;
    }

    // 애니메이션이 자세를 정한 뒤에 몸의 방향과 표정을 더한다
    void LateUpdate()
    {
        animator.SetBool(Talking, IsTalking);
        Turn();
        Face();
    }

    void Turn()
    {
        float goal = 0f;
        noticing = false;
        if (player != null)
        {
            Vector3 way = player.position - transform.position;
            way.y = 0f;
            float limit = noticeDistance + (Mathf.Abs(yaw) > 1f ? ForgetMargin : 0f);      // 경계에서 고개가 왔다 갔다 하지 않게
            noticing = way.sqrMagnitude < limit * limit && way.sqrMagnitude > 0.01f;
            float angle = noticing ? Vector3.SignedAngle(transform.forward, way, Vector3.up) : 0f;
            if (Mathf.Abs(angle) < 120f) goal = Mathf.Clamp(angle, -maxTurn, maxTurn);     // 등 뒤는 돌아보지 않는다
        }
        yaw = Mathf.SmoothDamp(yaw, goal, ref yawVelocity, TurnTime);
        body.rotation = Quaternion.AngleAxis(yaw, Vector3.up) * body.rotation;
    }

    void Face()
    {
        Expression now = Time.time < shownUntil ? shown
            : !noticing || mood == Mood.Indifferent ? Expression.Neutral
            : mood == Mood.Friendly ? Expression.Smile : Expression.Angry;

        // 말할 때는 입 모양끼리 섞이지 않게 표정을 약하게 하고 입을 여닫는다
        float strength = IsTalking ? 0.35f : 1f, total = 0f;
        for (int i = 0; i < weights.Length; i++)
        {
            weights[i] = Mathf.MoveTowards(weights[i], i == (int)now - 1 ? strength : 0f, Time.deltaTime / ChangeTime);
            Set(shapes[i], weights[i]);
            total += weights[i];
        }
        float open = IsTalking ? Mathf.PerlinNoise(Time.time * 7f, transform.position.x) * 1.5f - 0.25f : 0f;
        mouth = Mathf.MoveTowards(mouth, Mathf.Clamp01(open), Time.deltaTime * 9f);
        Set(talkShape, mouth * (1f - 0.5f * Mathf.Clamp01(total)));
        Set(blinkShape, Blink() * (1f - 0.2f * Mathf.Clamp01(total)) * (now == Expression.Surprised ? 0f : 1f));
    }

    // 감은 정도 (0~1)
    float Blink()
    {
        float time = Time.time - nextBlink;
        if (time < 0f) return 0f;
        if (time < BlinkClose) return time / BlinkClose;
        time -= BlinkClose + BlinkHold;
        if (time < 0f) return 1f;
        if (time < BlinkOpen) return 1f - time / BlinkOpen;
        nextBlink = Time.time + Random.Range(2.5f, 6f);
        return 0f;
    }

    void Set(int id, float weight)
    {
        if (id >= 0) skin.SetBlendShapeWeight(id, weight * 100f);
    }
}
