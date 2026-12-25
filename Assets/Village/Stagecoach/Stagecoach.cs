using UnityEngine;

/// <summary>
/// 가죽끈에 매달린 역마차. 바람이 불면 차체가 앞뒤와 좌우로 천천히 흔들리고, 총에 맞으면 출렁인 뒤 가라앉는다.
/// 차대와 바퀴는 움직이지 않는다. 마차의 앞은 이 물체의 +X, 옆은 Z.
/// </summary>
public class Stagecoach : MonoBehaviour
{
    [Tooltip("가죽끈 높이에 놓인 차체의 회전축")]
    [SerializeField] Transform body;

    [Tooltip("1초에 흔들리는 횟수 (x: 앞뒤, y: 좌우)")]
    [SerializeField] Vector2 frequency = new Vector2(0.75f, 1.05f);

    [Tooltip("흔들림이 가라앉는 빠르기. 0이면 멈추지 않는다")]
    [SerializeField, Range(0f, 1f)] float damping = 0.13f;

    [Tooltip("가장 센 돌풍에 기우는 각도 (도)")]
    [SerializeField] float windTilt = 0.9f;

    [Tooltip("총알이 차체를 1m 위에서 때렸을 때의 충격 (도/초)")]
    [SerializeField] float shotKick = 9f;

    [SerializeField] float maxTilt = 3f;

    static readonly Bounds HitArea = new Bounds(new Vector3(0f, 1.7f, 0f), new Vector3(4.4f, 2.6f, 2.2f));    // 마차가 차지하는 자리 (로컬)

    Vector2 tilt, speed;      // x: 앞뒤, y: 좌우. 차체의 윗부분이 +X, +Z로 기울면 양수

    void OnEnable() => Revolver.Shot += OnShot;
    void OnDisable() => Revolver.Shot -= OnShot;

    void Update()
    {
        // 바람은 옆면을 더 세게 민다. 잔바람이 섞여 가만히 멈춰 있지는 않는다
        Vector3 wind = transform.InverseTransformDirection(VillageWind.Direction) * (VillageWind.Strength * windTilt);
        float flutter = 0.6f + 0.8f * Mathf.PerlinNoise(Time.time * 0.8f, 3f);
        var rest = new Vector2(wind.x * 0.5f, wind.z) * flutter;

        // 프레임이 늦어져도 튀지 않게 잘게 나누어 계산한다
        float left = Mathf.Min(Time.deltaTime, 0.1f);
        while (left > 0f)
        {
            float step = Mathf.Min(left, 0.01f);
            left -= step;
            for (int axis = 0; axis < 2; axis++)
            {
                float rate = frequency[axis] * 2f * Mathf.PI;
                speed[axis] += ((rest[axis] - tilt[axis]) * rate * rate - 2f * damping * rate * speed[axis]) * step;
                tilt[axis] = Mathf.Clamp(tilt[axis] + speed[axis] * step, -maxTilt, maxTilt);
            }
        }
        body.localRotation = Quaternion.Euler(tilt.y, 0f, -tilt.x);
    }

    void OnShot(Vector3 from, Vector3 to)
    {
        Vector3 point = transform.InverseTransformPoint(to);
        if (!HitArea.Contains(point)) return;
        Vector3 push = transform.InverseTransformDirection((to - from).normalized);
        float lever = Mathf.Max(point.y - body.localPosition.y + 0.4f, 0.1f);      // 높은 곳을 맞을수록 크게 흔들린다
        speed += new Vector2(push.x, push.z) * (lever * shotKick);
    }
}
