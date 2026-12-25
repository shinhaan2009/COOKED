using UnityEngine;

/// <summary>
/// 시가 한 개비. 원점은 입에 무는 끝이고 +Z가 불 붙는 쪽이다.
/// Draw(0~1)를 올리면 끝의 불씨가 붉게 달아오르고, 내리면 천천히 식는다.
/// </summary>
public class Cigar : MonoBehaviour
{
    [Header("손에 쥐는 위치 (Hand_L 뼈 기준)")]
    [SerializeField] Vector3 handPosition;
    [SerializeField] Quaternion handRotation = Quaternion.identity;

    [Header("입에 무는 위치 (Body 뼈 기준)")]
    [SerializeField] Vector3 mouthPosition;
    [SerializeField] Quaternion mouthRotation = Quaternion.identity;

    [Header("그림")]
    [Tooltip("불을 붙인 뒤의 겉모습 (재와 그을음)")]
    [SerializeField] Texture2D burntMap;
    [SerializeField] Material smokeMaterial;
    [SerializeField] Material glowMaterial;

    [Header("불씨")]
    [Tooltip("가만히 있을 때의 밝기")]
    [SerializeField, Min(0f)] float restGlow = 0.7f;
    [Tooltip("깊게 빨아들일 때의 밝기")]
    [SerializeField, Min(0f)] float drawGlow = 6f;
    [Tooltip("깊게 빨아들일 때 번지는 빛의 지름 (m)")]
    [SerializeField, Min(0f)] float haloSize = 0.34f;

    [Header("물고 있을 때의 숨소리")]
    [SerializeField] AudioClip puffInhale;
    [SerializeField] AudioClip puffExhale;

    const float WispInterval = 0.055f;
    const float CoolTime = 0.55f;                            // 들숨이 끝난 뒤 식는 시간
    const float Radius = 0.017f;
    const float CockUp = 14f, CockOut = 12f;                 // 손을 뗀 뒤 비스듬히 치켜 무는 각도
    const float CockTime = 0.4f;
    static readonly Color Ember = new Color(1f, 0.08f, 0.015f), HotEmber = new Color(1f, 0.12f, 0.02f);
    static readonly Color WispColor = new Color(0.84f, 0.87f, 0.93f, 0.34f);
    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    Transform tip, halo;
    Material skin, haloSkin;
    Light tipLight;
    ParticleSystem wisps;
    Camera view;
    float heat;             // 0이면 꺼짐, 1이면 가장 붉다
    float nextWisp;
    float dying = -1f;      // 버려진 뒤 지난 시간
    float cocked;           // 0이면 손이 닿는 자리, 1이면 치켜 문 자리
    bool inMouth;

    /// <summary>빨아들이는 세기 (0~1)</summary>
    public float Draw { get; set; }
    public bool Lit { get; private set; }
    /// <summary>입에 문 시가를 비스듬히 치켜든다. 손으로 잡기 전에는 꺼서 제자리로 돌려놓는다.</summary>
    public bool Cocked { get; set; }

    public AudioClip PuffInhale => puffInhale;
    public AudioClip PuffExhale => puffExhale;

    void Awake()
    {
        view = Camera.main;
        foreach (Transform part in GetComponentsInChildren<Transform>())
            if (part.name == "CigarTip") tip = part;
        skin = GetComponentInChildren<MeshRenderer>().material;
        skin.SetColor(EmissionId, Color.black);

        wisps = SmokePuffs.Create("Wisps", transform, smokeMaterial, rise: 0.035f, drag: 0.6f, growth: 6f, swirl: 0.10f);

        var shine = new GameObject("EmberLight", typeof(Light));
        shine.transform.SetParent(tip, false);
        shine.transform.localPosition = new Vector3(0f, 0.01f, 0.03f);
        tipLight = shine.GetComponent<Light>();
        tipLight.type = LightType.Point;
        tipLight.color = new Color(1f, 0.12f, 0.03f);
        tipLight.range = 0.9f;
        tipLight.intensity = 0f;

        halo = GameObject.CreatePrimitive(PrimitiveType.Quad).transform;
        halo.name = "Halo";
        Destroy(halo.GetComponent<Collider>());
        halo.SetParent(tip, false);
        var haloView = halo.GetComponent<MeshRenderer>();
        haloView.sharedMaterial = glowMaterial;
        haloSkin = haloView.material;
        haloView.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        haloView.receiveShadows = false;
        halo.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        Destroy(skin);
        Destroy(haloSkin);
    }

    public void HoldIn(Transform hand)
    {
        inMouth = false;
        Attach(hand, handPosition, handRotation);
    }

    public void PutIn(Transform body)
    {
        inMouth = true;
        cocked = 0f;
        Attach(body, mouthPosition, mouthRotation);
    }

    void Attach(Transform bone, Vector3 position, Quaternion rotation)
    {
        transform.SetParent(bone, false);
        transform.SetLocalPositionAndRotation(position, rotation);
    }

    /// <summary>불을 붙인다. 끝이 재로 바뀌고 연기가 피어오르기 시작한다.</summary>
    public void Ignite()
    {
        if (Lit) return;
        Lit = true;
        heat = 0.35f;
        skin.SetTexture(BaseMapId, burntMap);
    }

    /// <summary>튕겨 버린다. 땅에서 잠시 연기를 내다가 꺼진다.</summary>
    public void Toss(Vector3 velocity, Transform owner)
    {
        Draw = 0f;
        dying = 0f;
        Discarded.Throw(gameObject, velocity, spin: 900f, thickness: Radius * transform.lossyScale.x, restTime: 9f, owner);
    }

    void LateUpdate()
    {
        if (inMouth)
        {
            cocked = Mathf.MoveTowards(cocked, Cocked ? 1f : 0f, Time.deltaTime / CockTime);
            float turn = Mathf.SmoothStep(0f, 1f, cocked);
            transform.localRotation = Quaternion.AngleAxis(-CockOut * turn, Vector3.up) * mouthRotation * Quaternion.Euler(-CockUp * turn, 0f, 0f);
        }
        if (!Lit) return;

        // 빨아들이면 곧바로 달아오르고, 멈추면 천천히 식는다
        heat = Draw > heat ? Mathf.MoveTowards(heat, Draw, Time.deltaTime / 0.12f) : Mathf.Lerp(Draw, heat, Mathf.Exp(-Time.deltaTime / CoolTime * 2.2f));
        if (dying >= 0f) dying += Time.deltaTime;
        float alive = dying < 0f ? 1f : Mathf.Clamp01(1f - dying / 7f);

        float flicker = 0.82f + 0.36f * Mathf.PerlinNoise(Time.time * 7f, 0.3f);
        float glow = Mathf.Lerp(restGlow, drawGlow, heat * heat) * flicker * alive;
        skin.SetColor(EmissionId, Color.Lerp(Ember, HotEmber, heat) * glow);
        tipLight.intensity = 0.6f * heat * heat * flicker * alive;

        bool shining = heat > 0.05f && alive > 0f && view != null;
        if (halo.gameObject.activeSelf != shining) halo.gameObject.SetActive(shining);
        if (shining)
        {
            // 카메라를 바라보되, 시가에 파묻히지 않게 살짝 앞으로 당긴다
            Vector3 toView = (view.transform.position - tip.position).normalized;
            float scale = transform.lossyScale.x;
            halo.SetPositionAndRotation(tip.position + toView * (0.03f * scale), Quaternion.LookRotation(-toView, view.transform.up));
            halo.localScale = Vector3.one * (haloSize * Mathf.Lerp(0.35f, 1f, heat) * (0.94f + 0.06f * flicker));
            float shine = 1.5f * heat * flicker * alive;
            haloSkin.SetColor(BaseColorId, new Color(shine, shine * 0.38f, shine * 0.22f, 1f));
        }

        Smolder(alive);
    }

    // 불 붙은 끝에서 가느다란 연기가 계속 피어오른다. 빨아들이는 동안에는 줄어든다
    void Smolder(float alive)
    {
        nextWisp -= Time.deltaTime * alive * (1f - 0.7f * Draw);
        if (nextWisp > 0f) return;
        nextWisp = WispInterval;
        float scale = transform.lossyScale.x;
        SmokePuffs.Emit(wisps, tip.position + Random.insideUnitSphere * (0.006f * scale), (Vector3.up * 0.20f + Random.insideUnitSphere * 0.02f) * scale,
            size: 0.026f * scale, life: 1.9f, WispColor);
    }
}
