using UnityEngine;

/// <summary>
/// 바람에 굴러다니는 회전초. 바람이 자면 멈춰 있다가 돌풍이 불면 튀어 오르며 길을 따라 구른다.
/// 사람을 만나면 비켜 가고, 길의 끝까지 가면 처음 자리에서 다시 온다.
/// </summary>
public class Tumbleweeds : MonoBehaviour
{
    [SerializeField] Transform[] weeds = new Transform[0];

    [Tooltip("굴러가는 길 (월드의 X, Z). 마지막 점에 닿으면 첫 점에서 다시 나온다")]
    [SerializeField] Vector2[] route = new Vector2[0];

    [Tooltip("길에서 좌우로 벗어나는 폭 (m)")]
    [SerializeField, Min(0f)] float spread = 1.2f;

    [Tooltip("뛰어넘을 울타리가 있는 X (좌우 같은 거리)")]
    [SerializeField] float fenceX = 5.3f;

    const float Radius = 0.28f, Middle = 0.3f, Gravity = 7f, TopSpeed = 3.6f, PersonRadius = 0.85f;

    class Weed
    {
        public Transform view;
        public Vector3 position, velocity;                  // position은 공의 가운데
        public Quaternion turn;
        public int next;
        public float side, seed;
        public bool jumped;
    }

    Weed[] all;
    Transform[] people;

    void Awake()
    {
        all = new Weed[weeds.Length];
        for (int i = 0; i < weeds.Length; i++)
        {
            VillageWind.IgnoreShots(weeds[i].gameObject);
            Weed weed = all[i] = new Weed { view = weeds[i], turn = weeds[i].rotation, seed = i * 13.7f, side = Random.Range(-spread, spread) };
            weed.position = weeds[i].position + Vector3.up * Middle;
            while (weed.next < route.Length - 1 && route[weed.next].y > weed.position.z - 1f) weed.next++;      // 지금 자리보다 앞(남쪽)에 있는 점부터
        }
    }

    void OnEnable() => Revolver.Shot += OnShot;

    void OnDisable() => Revolver.Shot -= OnShot;

    void Start()
    {
        var villagers = Villager.All;
        var movement = FindAnyObjectByType<TomatoMovement>();
        people = new Transform[villagers.Count + (movement != null ? 1 : 0)];
        for (int i = 0; i < villagers.Count; i++) people[i] = villagers[i].transform;
        if (movement != null) people[villagers.Count] = movement.transform;
    }

    // 총알이 스치면 튀어 오른다
    void OnShot(Vector3 from, Vector3 to)
    {
        foreach (Weed weed in all)
        {
            Vector3 way = to - from;
            float along = Mathf.Clamp01(Vector3.Dot(weed.position - from, way) / Mathf.Max(way.sqrMagnitude, 0.01f));
            if ((from + way * along - weed.position).sqrMagnitude > 0.5f * 0.5f) continue;
            weed.velocity += way.normalized * 3.5f + Vector3.up * 3f;
        }
    }

    void Update()
    {
        float step = Mathf.Min(Time.deltaTime, 0.05f);
        if (step <= 0f || route.Length < 2) return;
        foreach (Weed weed in all) Roll(weed, step);
    }

    void Roll(Weed weed, float step)
    {
        Vector2 goal = route[weed.next];
        var way = new Vector3(goal.x + (weed.next < route.Length - 2 ? weed.side : 0f) - weed.position.x, 0f, goal.y - weed.position.z);
        if (way.magnitude < 0.8f && ++weed.next >= route.Length)
        {
            weed.next = 1;
            weed.side = Random.Range(-spread, spread);
            weed.position = new Vector3(route[0].x + weed.side, Middle, route[0].y);
            weed.velocity = Vector3.zero;
            return;
        }

        float floor = Middle;
        if (Physics.Raycast(new Vector3(weed.position.x, 1.2f, weed.position.z), Vector3.down, out RaycastHit ground, 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && ground.point.y < 0.3f)
            floor = ground.point.y + Middle;
        bool grounded = weed.position.y <= floor + 0.01f;

        // 바람이 어느 세기를 넘어야 구르기 시작한다
        float blow = Mathf.InverseLerp(0.22f, 0.85f, VillageWind.Strength * (0.8f + 0.4f * Mathf.PerlinNoise(Time.time * 0.4f, weed.seed)));
        Vector3 pace = way.normalized * (TopSpeed * blow);
        float grip = grounded ? 1.6f : 0.5f;
        weed.velocity.x = Mathf.Lerp(weed.velocity.x, pace.x, 1f - Mathf.Exp(-grip * step));
        weed.velocity.z = Mathf.Lerp(weed.velocity.z, pace.z, 1f - Mathf.Exp(-grip * step));

        foreach (Transform person in people)
        {
            Vector3 apart = weed.position - person.position;
            apart.y = 0f;
            float near = PersonRadius - apart.magnitude;
            if (near > 0f && apart != Vector3.zero) weed.velocity += apart.normalized * (near * 22f * step);
        }

        weed.velocity.y -= Gravity * step;
        weed.position += weed.velocity * step;
        float speed = new Vector2(weed.velocity.x, weed.velocity.z).magnitude;
        if (weed.position.y < floor)
        {
            weed.position.y = floor;
            bool fence = Mathf.Abs(Mathf.Abs(weed.position.x) - fenceX) < 1.3f && speed > 0.5f && way.x * weed.velocity.x > 0f && Mathf.Abs(weed.velocity.x) > Mathf.Abs(weed.velocity.z);
            if (fence && !weed.jumped)
            {
                weed.velocity.y = 4.4f;                      // 울타리를 넘는다
                weed.velocity.x = Mathf.Sign(weed.velocity.x) * Mathf.Max(Mathf.Abs(weed.velocity.x), 1.9f);
                weed.jumped = true;
            }
            else
            {
                weed.velocity.y = speed > 0.7f ? Mathf.Max(-weed.velocity.y * 0.45f, Random.Range(0f, 0.55f) * speed) : 0f;
                if (!fence) weed.jumped = false;
            }
        }

        if (speed > 0.02f)
        {
            Vector3 axis = Vector3.Cross(Vector3.up, weed.velocity).normalized;
            weed.turn = Quaternion.AngleAxis(speed / Radius * Mathf.Rad2Deg * step, axis) * weed.turn;
        }
        weed.view.SetPositionAndRotation(weed.position - weed.turn * Vector3.up * Middle, weed.turn);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        for (int i = 1; i < route.Length; i++)
            Gizmos.DrawLine(new Vector3(route[i - 1].x, 0.3f, route[i - 1].y), new Vector3(route[i].x, 0.3f, route[i].y));
    }
}
