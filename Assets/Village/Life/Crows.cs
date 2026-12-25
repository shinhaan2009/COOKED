using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 마을의 까마귀 떼. 지붕과 땅에 앉아 두리번거리고 쪼다가, 누가 다가오면 날아 다른 자리로 간다.
/// 총소리가 나면 모두 날아올라 한동안 맴돈 뒤에 내려앉는다.
/// </summary>
public class Crows : MonoBehaviour
{
    [SerializeField] GameObject standingModel, flyingModel, wingModel;
    [SerializeField, Min(1)] int count = 6;

    [Tooltip("앉을 자리 (월드의 X, Z). 높이는 그 자리에서 가장 높은 면으로 잰다. 앞의 것부터 채운다")]
    [SerializeField] Vector2[] perches = new Vector2[0];

    [Tooltip("이보다 가까이 오면 날아간다 (m)")]
    [SerializeField] float shyOfPlayer = 2.8f, shyOfVillagers = 1.3f;

    const float FlySpeed = 5f, HearShot = 35f;
    static readonly Vector3 Shoulder = new Vector3(0.036f, 0.033f, 0.02f);

    class Crow
    {
        public Transform root, left, right;
        public GameObject standing, flying;
        public int perch;
        public bool inAir;
        public float yaw, yawGoal, nextLook, peckStart = -10f, nextPeck, hopStart = -10f, stay, delay, flap, beat, bank;
        public Vector3 velocity;
        public readonly Queue<Vector3> way = new Queue<Vector3>();
    }

    struct Seat { public Vector3 point; public bool ground; }

    readonly List<Crow> crows = new List<Crow>();
    readonly List<Seat> seats = new List<Seat>();
    Transform player;
    IReadOnlyList<Villager> villagers;

    void OnEnable() => Revolver.Shot += OnShot;

    void OnDisable() => Revolver.Shot -= OnShot;

    void Start()
    {
        var movement = FindAnyObjectByType<TomatoMovement>();
        if (movement != null) player = movement.transform;
        villagers = Villager.All;

        // 지붕에는 눈에 보이는 모양 그대로의 충돌체가 있어야 앉을 높이를 잴 수 있다
        ShotSurfaces.Prepare(gameObject.scene);
        Physics.SyncTransforms();
        foreach (Vector2 perch in perches)
            if (ShotSurfaces.TryHit(new Ray(new Vector3(perch.x, 14f, perch.y), Vector3.down), 15f, Physics.AllLayers, transform, 0f, out RaycastHit hit))
                seats.Add(new Seat { point = hit.point, ground = hit.point.y < 0.3f });

        for (int i = 0; i < Mathf.Min(count, seats.Count - 1); i++) crows.Add(Make(i));
    }

    Crow Make(int seat)
    {
        var crow = new Crow { root = new GameObject("Crow").transform, perch = seat };
        crow.root.SetParent(transform, false);
        crow.standing = Instantiate(standingModel, crow.root);
        crow.flying = Instantiate(flyingModel, crow.root);
        crow.right = Instantiate(wingModel, crow.flying.transform).transform;
        crow.left = Instantiate(wingModel, crow.flying.transform).transform;
        // 날개 모델은 왼쪽(-X)으로 뻗어 있어 오른쪽은 뒤집어 쓴다
        crow.left.localPosition = new Vector3(-Shoulder.x, Shoulder.y, Shoulder.z);
        crow.right.localPosition = Shoulder;
        crow.right.localScale = new Vector3(-1f, 1f, 1f);
        VillageWind.IgnoreShots(crow.root.gameObject);
        crow.root.localScale = Vector3.one * Random.Range(0.95f, 1.15f);
        crow.yaw = crow.yawGoal = Random.Range(0f, 360f);
        Land(crow);
        return crow;
    }

    void OnShot(Vector3 from, Vector3 to)
    {
        foreach (Crow crow in crows)
        {
            if (Vector3.Distance(from, crow.root.position) > HearShot && Vector3.Distance(to, crow.root.position) > HearShot) continue;
            if (crow.inAir)
            {
                if (crow.way.Count < 3) Circle(crow, from);
                continue;
            }
            crow.delay = Random.Range(0.05f, 0.4f);
        }
        shotFrom = from;
    }

    Vector3 shotFrom;

    void Update()
    {
        if (Time.deltaTime <= 0f) return;
        foreach (Crow crow in crows)
        {
            if (crow.inAir) Fly(crow);
            else Sit(crow);
        }
    }

    void Sit(Crow crow)
    {
        if (crow.delay > 0f)
        {
            crow.delay -= Time.deltaTime;
            if (crow.delay <= 0f)
            {
                TakeOff(crow, shotFrom);
                Circle(crow, shotFrom);
                return;
            }
        }
        if (Danger(crow.root.position, out Vector3 threat))
        {
            TakeOff(crow, threat);
            GoTo(crow, FreeSeat(crow, threat));
            return;
        }
        crow.stay -= Time.deltaTime;
        if (crow.stay < 0f)
        {
            TakeOff(crow, crow.root.position - crow.root.forward);
            GoTo(crow, FreeSeat(crow, crow.root.position));
            return;
        }

        if (Time.time > crow.nextLook)
        {
            crow.nextLook = Time.time + Random.Range(0.8f, 4f);
            crow.yawGoal += Random.Range(-70f, 70f);
            if (Random.value < 0.4f) crow.hopStart = Time.time;
        }
        if (Time.time > crow.nextPeck)
        {
            crow.nextPeck = Time.time + (Random.value < 0.6f ? 0.5f : Random.Range(3f, 9f));
            crow.peckStart = Time.time;
        }
        crow.yaw = Mathf.MoveTowardsAngle(crow.yaw, crow.yawGoal, 420f * Time.deltaTime);

        // 새처럼 뚝뚝 끊어 움직인다: 숙였다 드는 데 0.35초
        float peck = Mathf.Sin(Mathf.Clamp01((Time.time - crow.peckStart) / 0.35f) * Mathf.PI) * (seats[crow.perch].ground ? 46f : 18f);
        float hop = Mathf.Sin(Mathf.Clamp01((Time.time - crow.hopStart) / 0.18f) * Mathf.PI) * 0.05f;
        crow.root.SetPositionAndRotation(seats[crow.perch].point + Vector3.up * hop, Quaternion.Euler(peck, crow.yaw, 0f));
    }

    bool Danger(Vector3 place, out Vector3 threat)
    {
        threat = place;
        if (player != null && (player.position - place).sqrMagnitude < shyOfPlayer * shyOfPlayer)
        {
            threat = player.position;
            return true;
        }
        foreach (Villager villager in villagers)
        {
            if ((villager.transform.position - place).sqrMagnitude > shyOfVillagers * shyOfVillagers) continue;
            threat = villager.transform.position;
            return true;
        }
        return false;
    }

    // 위협에서 멀고 비어 있는 자리 가운데 하나
    int FreeSeat(Crow crow, Vector3 threat)
    {
        int first = Random.Range(0, seats.Count);
        for (int i = 0; i < seats.Count; i++)
        {
            int seat = (first + i) % seats.Count;
            if (seat == crow.perch || (seats[seat].point - threat).sqrMagnitude < 25f || Danger(seats[seat].point, out _)) continue;
            if (crows.TrueForAll(other => other == crow || other.perch != seat)) return seat;
        }
        return crow.perch;
    }

    void TakeOff(Crow crow, Vector3 threat)
    {
        crow.inAir = true;
        crow.delay = 0f;
        crow.standing.SetActive(false);
        crow.flying.SetActive(true);
        Vector3 away = crow.root.position - threat;
        away.y = 0f;
        if (away.sqrMagnitude < 0.01f) away = crow.root.forward;
        crow.velocity = away.normalized * 1.2f + Vector3.up * 2.2f;
        crow.way.Clear();
        crow.way.Enqueue(crow.root.position + away.normalized * 2.5f + Vector3.up * 2.6f);
    }

    void GoTo(Crow crow, int seat)
    {
        crow.perch = seat;
        Vector3 point = seats[seat].point;
        crow.way.Enqueue(point + Vector3.up * 2.2f + (crow.root.position - point).normalized);
        crow.way.Enqueue(point);
    }

    // 놀라면 마을 위를 한두 바퀴 돌고 내려앉는다
    void Circle(Crow crow, Vector3 from)
    {
        float angle = Random.Range(0f, 360f), wide = Random.Range(5f, 9f), high = Random.Range(6.5f, 9f), side = Random.value < 0.5f ? -1f : 1f;
        crow.way.Clear();
        crow.way.Enqueue(crow.root.position + Vector3.up * 3f + crow.velocity.normalized * 2f);
        for (int i = 0; i < Random.Range(6, 13); i++)
            crow.way.Enqueue(new Vector3(from.x * 0.5f, high, from.z + 6f) + Quaternion.Euler(0f, angle + side * i * 55f, 0f) * Vector3.forward * wide);
        GoTo(crow, FreeSeat(crow, from));
    }

    void Fly(Crow crow)
    {
        Vector3 here = crow.root.position, to = crow.way.Peek() - here;
        bool landing = crow.way.Count == 1;
        float distance = to.magnitude;
        if (!landing && distance < 1.3f)
        {
            crow.way.Dequeue();
            return;
        }
        if (landing && distance < 0.12f)
        {
            Land(crow);
            return;
        }

        float speed = landing ? Mathf.Min(FlySpeed, 0.7f + distance * 1.7f) : FlySpeed;
        crow.velocity = Vector3.Lerp(crow.velocity, to / distance * speed, 1f - Mathf.Exp(-Time.deltaTime * (landing ? 7f : 2.6f)));
        crow.root.position = here + crow.velocity * Time.deltaTime;

        var flat = new Vector3(crow.velocity.x, 0f, crow.velocity.z);
        if (flat.sqrMagnitude > 0.02f)
        {
            float turned = Mathf.DeltaAngle(crow.yaw, Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg);
            float step = Mathf.Clamp(turned, -300f * Time.deltaTime, 300f * Time.deltaTime);
            crow.yaw += step;
            crow.bank = Mathf.Lerp(crow.bank, Mathf.Clamp(-step / Time.deltaTime * 0.35f, -45f, 45f), Time.deltaTime * 5f);
        }
        float pitch = landing ? -28f * Mathf.InverseLerp(2f, 0.4f, distance) : Mathf.Clamp(-crow.velocity.y * 9f, -40f, 30f);
        crow.root.rotation = Quaternion.Euler(pitch, crow.yaw, crow.bank);

        // 오를 때와 내려앉을 때 빠르게 치고, 수평으로 날 때는 가끔 날개를 펴고 미끄러진다
        float effort = landing || crow.velocity.y > 0.6f ? 1f : Mathf.PerlinNoise(Time.time * 0.5f, crow.root.localScale.x * 50f) > 0.52f ? 0.15f : 0.75f;
        crow.beat = Mathf.MoveTowards(crow.beat, effort, Time.deltaTime * 3f);
        crow.flap += Time.deltaTime * Mathf.Lerp(8f, 27f, crow.beat);
        float wing = 8f + Mathf.Sin(crow.flap) * 48f * crow.beat;
        crow.left.localRotation = Quaternion.Euler(0f, 0f, -wing);
        crow.right.localRotation = Quaternion.Euler(0f, 0f, wing);
    }

    void Land(Crow crow)
    {
        crow.inAir = false;
        crow.way.Clear();
        crow.standing.SetActive(true);
        crow.flying.SetActive(false);
        crow.stay = Random.Range(18f, 60f);
        crow.nextLook = Time.time + Random.Range(0.3f, 2f);
        crow.nextPeck = Time.time + Random.Range(0.8f, 4f);
        crow.yawGoal = crow.yaw;
        crow.root.SetPositionAndRotation(seats[crow.perch].point, Quaternion.Euler(0f, crow.yaw, 0f));
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.black;
        foreach (Vector2 perch in perches) Gizmos.DrawWireSphere(new Vector3(perch.x, 0.2f, perch.y), 0.2f);
    }
}
