using UnityEngine;

/// <summary>
/// 빨랫줄에 걸린 천. 모델은 자식으로 둔다. 원점(집게)은 그대로 두고, 아래로 갈수록 바람에 크게 휘게 한다.
/// 모델의 Read/Write가 켜져 있어야 한다.
/// </summary>
public class Laundry : MonoBehaviour
{
    [Tooltip("바람이 가장 셀 때 천이 들리는 각도 (도)")]
    [SerializeField, Range(0f, 80f)] float lift = 48f;

    [Tooltip("물결치는 정도 (m)")]
    [SerializeField, Min(0f)] float ripple = 0.05f;

    Mesh shape;
    Vector3[] rest, now;
    float length, phase, angle, angleVelocity;
    Renderer view;

    void Awake()
    {
        VillageWind.IgnoreShots(gameObject);
        view = GetComponentInChildren<Renderer>();
        shape = GetComponentInChildren<MeshFilter>().mesh;             // 이 물체만의 사본
        shape.MarkDynamic();
        rest = shape.vertices;
        now = new Vector3[rest.Length];
        length = Mathf.Max(0.1f, -shape.bounds.min.y);
        phase = Random.Range(0f, 10f);
        Bounds room = shape.bounds;                          // 휘어도 화면에서 갑자기 사라지지 않게
        room.Expand(length);
        shape.bounds = room;
    }

    void OnDestroy() => Destroy(shape);

    void Update()
    {
        // 돌풍에 밀렸다가 추처럼 되돌아온다
        float push = Vector3.Dot(VillageWind.Direction, transform.forward);
        float goal = lift * Mathf.Sign(push) * Mathf.Sqrt(Mathf.Abs(push)) * VillageWind.Strength + Mathf.Sin(Time.time * 1.7f + phase) * 3f;
        float step = Mathf.Min(Time.deltaTime, 0.05f);
        angleVelocity += ((goal - angle) * 22f - angleVelocity * 2.6f) * step;
        angle += angleVelocity * step;
        if (!view.isVisible) return;

        float wave = ripple * (0.25f + VillageWind.Strength);
        for (int i = 0; i < rest.Length; i++)
        {
            Vector3 point = rest[i];
            float down = Mathf.Clamp01(-point.y / length);
            float bend = angle * Mathf.Deg2Rad * Mathf.Sqrt(down);           // 줄 가까이는 덜 휜다
            float flap = Mathf.Sin(Time.time * 6f + phase + point.x * 4f - down * 5f) * wave * down;
            float hang = -Mathf.Min(point.y, 0f);
            now[i] = new Vector3(point.x + Mathf.Sin(Time.time * 2.3f + phase - down * 2f) * wave * 0.3f * down,
                Mathf.Max(point.y, 0f) - hang * Mathf.Cos(bend), point.z + hang * Mathf.Sin(bend) + flap);
        }
        shape.vertices = now;
        shape.RecalculateNormals();
    }
}
