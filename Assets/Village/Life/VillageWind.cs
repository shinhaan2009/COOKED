using UnityEngine;

/// <summary>
/// 마을에 부는 바람. 세기가 천천히 오르내리다가 가끔 돌풍이 되고, 흙먼지와 굴뚝 연기를 날린다.
/// 풍차, 빨래, 회전초는 여기의 Strength와 Direction을 읽어 함께 움직인다.
/// </summary>
[DefaultExecutionOrder(-50)]
public class VillageWind : MonoBehaviour
{
    [Tooltip("바람이 불어 가는 쪽 (도). 0은 북쪽, 180은 남쪽")]
    [SerializeField] float heading = 205f;

    [Tooltip("평소와 가장 센 돌풍의 세기")]
    [SerializeField] Vector2 strength = new Vector2(0.15f, 1f);

    [Tooltip("돌풍이 오가는 간격 (초)")]
    [SerializeField, Min(2f)] float gustPeriod = 14f;

    [SerializeField] Material puffMaterial;
    [SerializeField] Color dustColor = new Color(0.86f, 0.69f, 0.47f, 1f);

    [Tooltip("연기가 나는 굴뚝의 끝 (월드 좌표)")]
    [SerializeField] Vector3[] chimneys = new Vector3[0];

    [Tooltip("흙먼지가 일지 않는 집 안의 북쪽 끝 (z)")]
    [SerializeField] float indoorsUntil = -12f;

    const float ViewSide = 9f, ViewBack = 4f, ViewAhead = 18f;      // 플레이어 둘레에서 먼지를 피우는 범위 (m)

    /// <summary>지금 바람의 세기 (0~1).</summary>
    public static float Strength { get; private set; }
    /// <summary>바람이 불어 가는 쪽. 길이 1.</summary>
    public static Vector3 Direction { get; private set; } = Vector3.back;

    ParticleSystem haze, grains, smoke;
    Transform player;
    float hazeDue, grainsDue, smokeDue, seed;

    void Awake()
    {
        seed = Random.Range(0f, 100f);
        haze = SmokePuffs.Create("Dust haze", transform, puffMaterial, rise: 0.002f, drag: 0.15f, growth: 1.8f, swirl: 0.25f);
        grains = SmokePuffs.Create("Dust grains", transform, puffMaterial, rise: -0.03f, drag: 0.1f, growth: 1f, swirl: 0.6f);
        smoke = SmokePuffs.Create("Chimney smoke", transform, puffMaterial, rise: 0.012f, drag: 0.5f, growth: 3.2f, swirl: 0.2f);
    }

    void Start()
    {
        var movement = FindAnyObjectByType<TomatoMovement>();
        if (movement != null) player = movement.transform;
    }

    void Update()
    {
        // 느린 파도 위에 짧은 흔들림을 얹는다. 제곱해서 돌풍은 드물게 온다
        float wave = Mathf.Clamp01(Mathf.PerlinNoise(Time.time / gustPeriod, seed) * 1.5f - 0.2f);
        float flutter = Mathf.PerlinNoise(Time.time * 0.9f, seed + 7f) - 0.5f;
        Strength = Mathf.Clamp01(Mathf.Lerp(strength.x, strength.y, wave * wave) * (1f + flutter * 0.5f));
        Direction = Quaternion.Euler(0f, heading + (Mathf.PerlinNoise(Time.time * 0.07f, seed + 3f) - 0.5f) * 50f, 0f) * Vector3.forward;

        if (player != null) BlowDust(player.position);
        BlowSmoke();
    }

    void BlowDust(Vector3 around)
    {
        float gust = Strength * Strength;
        for (hazeDue += Time.deltaTime * Mathf.Lerp(1.2f, 11f, gust); hazeDue >= 1f; hazeDue--)
        {
            if (!TryGround(around, out Vector3 from)) continue;
            Color color = dustColor;
            color.a = Random.Range(0.6f, 1f) * Mathf.Lerp(0.1f, 0.34f, gust);
            SmokePuffs.Emit(haze, from + Vector3.up * Random.Range(0.1f, 0.35f), Direction * Random.Range(0.8f, 1.2f) * Mathf.Lerp(0.5f, 3.2f, Strength),
                Random.Range(0.9f, 2.1f), Random.Range(2.5f, 4.5f), color);
        }
        for (grainsDue += Time.deltaTime * Mathf.Lerp(0f, 55f, gust); grainsDue >= 1f; grainsDue--)
        {
            if (!TryGround(around, out Vector3 from)) continue;
            Color color = dustColor * Random.Range(0.55f, 1f);
            color.a = 0.75f;
            SmokePuffs.Emit(grains, from + Vector3.up * Random.Range(0.05f, 0.9f), Direction * Random.Range(2.5f, 5.5f) * Strength + Vector3.up * Random.Range(0f, 0.5f),
                Random.Range(0.025f, 0.06f), Random.Range(1f, 2.2f), color);
        }
    }

    bool TryGround(Vector3 around, out Vector3 point)
    {
        point = new Vector3(around.x * 0.5f + Random.Range(-ViewSide, ViewSide), 0f, around.z + Random.Range(-ViewBack, ViewAhead));
        return point.z > indoorsUntil;
    }

    void BlowSmoke()
    {
        for (smokeDue += Time.deltaTime * 3.2f * chimneys.Length; smokeDue >= 1f; smokeDue--)
        {
            Vector3 from = chimneys[Random.Range(0, chimneys.Length)];
            float shade = Random.Range(0.5f, 0.68f);
            SmokePuffs.Emit(smoke, from, Vector3.up * Random.Range(0.6f, 0.9f) + Direction * Mathf.Lerp(0.15f, 1.5f, Strength),
                0.75f, Random.Range(3.5f, 5.5f), new Color(shade, shade * 0.97f, shade * 0.93f, 0.6f));
        }
    }

    /// <summary>움직이는 장식에 총알 자국이 떠 있지 않게, ShotSurfaces가 총알용 충돌체를 만들지 않도록 표시한다.</summary>
    public static void IgnoreShots(GameObject part)
    {
        foreach (MeshRenderer view in part.GetComponentsInChildren<MeshRenderer>(true))
            if (!view.TryGetComponent(out Collider _)) view.gameObject.AddComponent<BoxCollider>().enabled = false;
    }
}
