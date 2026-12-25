using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// C 키로 시가를 피운다. 처음 누르면 시가를 꺼내 물고, 왼쪽 다리의 주머니에서 성냥을 꺼내 불을 붙인다. 물고 있는 동안에는 이따금 스스로 한 모금씩 피운다.
/// 다시 누르면 깊게 한 모금 빨아들이고 내뿜은 뒤 튕겨 버린다.
/// 왼팔과 눈썹만 쓰므로 걷기, 조준, 사격과 함께 할 수 있다.
/// </summary>
[RequireComponent(typeof(TomatoMovement))]
public class PlayerCigar : MonoBehaviour
{
    [SerializeField] Cigar cigarPrefab;
    [SerializeField] Matchstick matchPrefab;

    [Header("성냥 주머니 (Leg2_L 뼈 기준)")]
    [SerializeField] GameObject pouchPrefab;
    [SerializeField] Vector3 pouchPosition;
    [SerializeField] Quaternion pouchRotation = Quaternion.identity;

    [Header("연기")]
    [Tooltip("연기를 내뿜는 곳 (Body 뼈 기준)")]
    [SerializeField] Vector3 lips;
    [SerializeField] Material smokeMaterial;

    [Header("소리")]
    [SerializeField] AudioClip inhaleSound;
    [SerializeField] AudioClip shortInhaleSound;
    [SerializeField] AudioClip exhaleSound;
    [SerializeField] AudioClip strikeSound;
    [SerializeField] AudioClip flickSound;
    [SerializeField, Range(0f, 1f)] float volume = 0.8f;

    [Header("물고 있을 때")]
    [Tooltip("한 모금 피우고 다음 모금까지의 시간 (초). 이 사이에서 무작위로 정한다")]
    [SerializeField] Vector2 puffInterval = new Vector2(5f, 9f);

    [Tooltip("가만히 서서 C를 누르면 시가가 보이도록 카메라 쪽으로 돌아선다")]
    [SerializeField] bool turnToCamera = true;

    // Tomato.controller의 레이어와 동작. 시각(초)은 src/anim_cigar.py의 T와 같아야 한다
    const string SmokeLayer = "Cigar";
    static readonly int LightUpState = Animator.StringToHash("LightUp");
    static readonly int TossState = Animator.StringToHash("Toss");
    static readonly int SpeedId = Animator.StringToHash("Speed");
    const float LightCigar = 0.30f, LightBite = 1.13f, LightMatch = 2.00f, LightStrike = 2.60f, LightLit = 3.17f, LightDoused = 4.27f, LightDrop = 4.57f, LightEnd = 5.25f;
    const float TossGrab = 0.54f, TossDraw = 0.52f, TossLeave = 1.42f, TossExhale = 1.72f, TossFlick = 3.36f, TossEnd = 4.00f;

    const float FadeIn = 0.12f, FadeOut = 0.25f;
    const float PopTime = 0.12f;                             // 꺼낸 물건이 손안에서 나타나는 시간
    const float ShownSide = -8f;                             // 왼쪽으로 비껴 문 시가가 카메라를 똑바로 향하지 않고 옆으로 보이게 트는 각도
    const float TurnTime = 0.28f;
    const float LeanBack = 5f;                               // 내뿜을 때 몸을 젖히는 각도
    static readonly Color BreathColor = new Color(0.93f, 0.94f, 0.97f, 0.42f);

    Animator animator;
    PlayerWeapon weapon;
    Transform hand, body;
    Camera view;
    AudioSource voice;
    ParticleSystem breath;
    Cigar cigar;
    Matchstick match;
    int layer;
    bool busy;
    float clock;            // 지금 동작을 시작한 뒤 지난 시간
    float length;           // 지금 동작의 길이
    float puffTimer;
    float lean, leanTarget;
    float turnVelocity;
    float breathDebt;
    Coroutine puffing;

    /// <summary>지금 입이 하는 일. 표정이 읽어 간다. Exhale은 시가를 문 채, Blow는 입에서 뗀 뒤 내뿜는 것</summary>
    public enum SmokePhase { None, Hold, Inhale, Exhale, Blow }
    public SmokePhase Phase { get; private set; }
    public bool Smoking => cigar != null && cigar.Lit;

    void Awake()
    {
        animator = GetComponentInChildren<Animator>();
        weapon = GetComponent<PlayerWeapon>();
        layer = animator.GetLayerIndex(SmokeLayer);
        view = Camera.main;
        foreach (Transform bone in GetComponentsInChildren<Transform>())
        {
            if (bone.name == "Hand_L") hand = bone;
            else if (bone.name == "Body") body = bone;
            else if (bone.name == "Leg2_L" && pouchPrefab != null)
            {
                GameObject pouch = Instantiate(pouchPrefab, bone);
                pouch.transform.SetLocalPositionAndRotation(pouchPosition, pouchRotation);
                // 꺼 둔 충돌체가 있으면 ShotSurfaces가 총알 맞는 표면으로 삼지 않는다. 몸에 붙은 물건이라 총알을 막으면 안 된다
                foreach (MeshRenderer part in pouch.GetComponentsInChildren<MeshRenderer>())
                    part.gameObject.AddComponent<BoxCollider>().enabled = false;
            }
        }

        var mouth = new GameObject("Mouth");
        mouth.transform.SetParent(body, false);
        mouth.transform.localPosition = lips;
        voice = mouth.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.dopplerLevel = 0f;
        breath = SmokePuffs.Create("Breath", mouth.transform, smokeMaterial, rise: 0.012f, drag: 1.5f, growth: 5.5f, swirl: 0.16f);
    }

    void OnDisable()
    {
        StopAllCoroutines();
        if (cigar != null) Destroy(cigar.gameObject);
        if (match != null) Destroy(match.gameObject);
        cigar = null;
        match = null;
        puffing = null;
        busy = false;
        Phase = SmokePhase.None;
        leanTarget = lean = 0f;
        if (animator != null) animator.SetLayerWeight(layer, 0f);
    }

    void Update()
    {
        if (busy)
        {
            clock += Time.deltaTime;
            float weight = Mathf.Min(clock / FadeIn, (length - clock) / FadeOut);
            animator.SetLayerWeight(layer, Mathf.SmoothStep(0f, 1f, weight));
            return;
        }

        if (Keyboard.current != null && !PlayerControl.Locked && Keyboard.current.cKey.wasPressedThisFrame)
        {
            if (puffing != null) StopPuff();
            StartCoroutine(cigar == null ? LightUp() : TossAway());
            return;
        }

        if (Smoking && puffing == null && (puffTimer -= Time.deltaTime) <= 0f) puffing = StartCoroutine(Puff());
    }

    // 애니메이션이 자세를 정한 뒤에 몸의 젖힘을 더한다
    void LateUpdate()
    {
        if (Time.deltaTime <= 0f) return;                    // 시간이 멈추면 애니메이션이 자세를 다시 쓰지 않아 젖힘이 쌓인다
        bool aiming = weapon != null && weapon.Aiming;
        lean = Mathf.MoveTowards(lean, aiming ? 0f : leanTarget, 14f * Time.deltaTime);
        if (lean > 0.01f) body.rotation = Quaternion.AngleAxis(-lean, transform.right) * body.rotation;

        if (turnToCamera && busy && !aiming && view != null && animator.GetFloat(SpeedId) < 0.05f) TurnToCamera();
        else turnVelocity = 0f;
    }

    void TurnToCamera()
    {
        Vector3 toView = view.transform.position - transform.position;
        float target = Mathf.Atan2(toView.x, toView.z) * Mathf.Rad2Deg + ShownSide;
        float yaw = Mathf.SmoothDampAngle(transform.eulerAngles.y, target, ref turnVelocity, TurnTime);
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    IEnumerator LightUp()
    {
        Begin(LightUpState, LightEnd);
        yield return At(LightCigar);
        cigar = Instantiate(cigarPrefab);
        cigar.HoldIn(hand);
        StartCoroutine(Pop(cigar.transform));

        yield return At(LightBite);
        cigar.PutIn(body);
        Phase = SmokePhase.Hold;

        yield return At(LightMatch);
        match = Instantiate(matchPrefab);
        match.HoldIn(hand);
        StartCoroutine(Pop(match.transform));

        yield return At(LightStrike - 0.07f);
        Play(strikeSound, 0.75f);                            // 소리는 긁는 데서 시작해 0.1초 뒤에 붙는다
        yield return At(LightStrike + 0.03f);
        match.Strike((transform.forward + Vector3.up).normalized);

        // 불을 대고 두 번 짧게 빨아들인다
        yield return At(LightLit);
        cigar.Ignite();
        yield return Inhale(shortInhaleSound, 0.8f, 0.75f);
        yield return At(LightLit + 0.54f);
        yield return Inhale(shortInhaleSound, 0.95f, 0.85f);

        yield return At(LightDoused);
        match.Douse();
        StartCoroutine(Exhale(exhaleSound, 0.75f, 0.8f, SmokePhase.Exhale));
        yield return At(LightDrop);
        match.Drop(Flung(forward: 0.5f, side: -0.9f, up: 0.9f), transform);
        match = null;
        cigar.Cocked = true;

        yield return At(LightEnd);
        Finish();
    }

    IEnumerator TossAway()
    {
        Begin(TossState, TossEnd);
        cigar.Cocked = false;                                // 손이 잡으러 오기 전에 제자리로
        yield return At(TossDraw);
        StartCoroutine(Inhale(inhaleSound, 1f, 1f));
        yield return At(TossGrab);
        cigar.HoldIn(hand);

        yield return At(TossLeave);
        Phase = SmokePhase.Blow;                             // 입에서 시가를 떼는 순간부터 입을 오므린다
        yield return At(TossExhale);
        StartCoroutine(Exhale(exhaleSound, 1f, 1f, SmokePhase.Blow));

        yield return At(TossFlick);
        Play(flickSound, 0.6f);
        cigar.Toss(Flung(forward: 2.3f, side: -0.9f, up: 2.4f), transform);
        cigar = null;

        yield return At(TossEnd);
        Finish();
    }

    // 물고 있는 채로 피우는 한 모금
    IEnumerator Puff()
    {
        yield return Inhale(cigar.PuffInhale, 0.6f, 0.8f);
        yield return new WaitForSeconds(0.35f);
        yield return Exhale(cigar.PuffExhale, 0.55f, 0.6f, SmokePhase.Exhale);
        puffing = null;
        puffTimer = Random.Range(puffInterval.x, puffInterval.y);
    }

    void StopPuff()
    {
        StopAllCoroutines();
        puffing = null;
        voice.Stop();
        Phase = SmokePhase.Hold;
        leanTarget = 0f;
        if (cigar != null) cigar.Draw = 0f;
    }

    /// <summary>들숨. 소리의 세기를 따라 시가 끝이 달아오른다.</summary>
    IEnumerator Inhale(AudioClip sound, float loudness, float strength)
    {
        Play(sound, loudness);
        Phase = SmokePhase.Inhale;
        for (float time = 0f; time < sound.length; time += Time.deltaTime)
        {
            float x = time / sound.length;
            if (cigar != null) cigar.Draw = strength * Mathf.SmoothStep(0f, 1f, x / 0.38f) * (1f - Mathf.SmoothStep(0f, 1f, (x - 0.78f) / 0.22f));
            yield return null;
        }
        if (cigar != null) cigar.Draw = 0f;
        if (Phase == SmokePhase.Inhale) Phase = SmokePhase.Hold;
    }

    /// <summary>날숨. 소리의 세기를 따라 입에서 연기가 뿜어져 나온다.</summary>
    IEnumerator Exhale(AudioClip sound, float loudness, float amount, SmokePhase phase)
    {
        Phase = phase;
        Play(sound, loudness);
        leanTarget = LeanBack * amount;
        float scale = transform.lossyScale.x;
        for (float time = 0f; time < sound.length; time += Time.deltaTime)
        {
            float x = time / sound.length;
            float force = Mathf.SmoothStep(0f, 1f, x / 0.12f) * (1f - Mathf.SmoothStep(0f, 1f, (x - 0.30f) / 0.70f));
            if (x > 0.6f) leanTarget = 0f;
            Vector3 way = (transform.forward + transform.up * 0.16f).normalized;
            for (breathDebt += 85f * amount * force * Time.deltaTime; breathDebt >= 1f; breathDebt--)
                SmokePuffs.Emit(breath, voice.transform.position + Random.insideUnitSphere * (0.018f * scale),
                    (way * (Mathf.Lerp(0.5f, 1.9f, force) * Random.Range(0.75f, 1.1f)) + Random.insideUnitSphere * 0.13f) * scale,
                    size: 0.075f * scale, life: Mathf.Lerp(1.3f, 2.4f, amount), BreathColor);
            yield return null;
        }
        leanTarget = 0f;
        Phase = phase == SmokePhase.Blow ? SmokePhase.None : SmokePhase.Hold;
    }

    void Begin(int state, float duration)
    {
        busy = true;
        clock = 0f;
        length = duration;
        animator.Play(state, layer, 0f);
    }

    void Finish()
    {
        busy = false;
        animator.SetLayerWeight(layer, 0f);
        puffTimer = Random.Range(puffInterval.x, puffInterval.y) * 0.6f;
    }

    WaitUntil At(float time) => new WaitUntil(() => clock >= time);

    IEnumerator Pop(Transform thing)
    {
        for (float time = 0f; time < PopTime && thing != null; time += Time.deltaTime)
        {
            thing.localScale = Vector3.one * Mathf.Max(0.01f, Mathf.SmoothStep(0f, 1f, time / PopTime));
            yield return null;
        }
        if (thing != null) thing.localScale = Vector3.one;
    }

    Vector3 Flung(float forward, float side, float up) =>
        (transform.forward * forward + transform.right * side + Vector3.up * up) * transform.lossyScale.x;

    void Play(AudioClip clip, float loudness)
    {
        if (!voice.isPlaying) voice.pitch = Random.Range(0.97f, 1.03f);
        voice.PlayOneShot(clip, volume * loudness);
    }
}
