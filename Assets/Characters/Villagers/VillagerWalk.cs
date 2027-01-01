using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// 주민이 정해진 장소들을 오가게 한다. 도착하면 장소가 향하는 쪽을 보고 잠시 쉬었다가, 비어 있는 다른 장소로 간다.
/// 가는 길에 플레이어를 만나면 멈춰서 돌아보고, 말하는 동안에는 걷지 않는다. 다른 주민과 마주치면 가끔 서서 이야기한다.
/// 가까이서 총소리가 나면 놀라 뛰어오르고, 더 가까우면 멀리 달아난다.
/// 총에 맞으면 맞은 부위에 따라 절뚝이거나 상처를 누르고, 심하면 주저앉았다가 달아난다. 죽지는 않고 시간이 지나면 낫는다.
/// 씬에 VillageWalkArea가 없으면 제자리에 서 있는다.
/// </summary>
[RequireComponent(typeof(Villager))]
public class VillagerWalk : MonoBehaviour
{
    [Tooltip("오갈 장소. 장소의 앞(Z)이 도착해서 바라볼 쪽이다")]
    [SerializeField] Transform[] places = new Transform[0];

    [Tooltip("걷는 속도 (m/s)")]
    [SerializeField, Min(0.1f)] float walkSpeed = 0.6f;

    [Tooltip("한 장소에서 쉬는 시간의 최소와 최대 (초)")]
    [SerializeField] Vector2 restTime = new Vector2(5f, 14f);

    [Tooltip("총소리가 나도 달아나지 않고 쏜 쪽을 노려본다")]
    [SerializeField] bool brave;

    // Walk 동작을 원래 빠르기로 재생할 때 발이 미끄러지지 않는 이동 속도 (주인공과 같은 걸음)
    const float WalkClipSpeed = 0.833f;
    const float LeftStance = 0.18f;                        // Walk에서 왼발로 서 있는 가운데 때 (0~1)
    const float TurnSpeed = 130f, Facing = 6f;             // 몸을 돌리는 속도 (도/초), 다 돌았다고 볼 각도
    const float SlowAngle = 25f, StopAngle = 80f;          // 갈 길이 이만큼 옆이면 느려지고, 멈춰서 돈다
    const float Arrived = 0.2f, Acceleration = 2f;
    const float GreetView = 25f, GreetAgain = 20f;         // 이 각도 안까지 돌아본다, 다시 멈춰서 볼 때까지의 시간
    const float Near = 1.15f, WaitForPlayer = 2.5f, StuckTime = 4f;

    const float RunSpeed = 1.75f, HearShot = 20f, FleeShot = 11f, FleeHit = 4f;      // 듣는 거리, 쏜 곳과 맞은 곳이 이보다 가까우면 달아난다
    const float HopTime = 0.3f, HopHeight = 0.14f, CalmTime = 12f;
    const float ChatDistance = 1.9f, ChatChance = 0.55f, ChatAgain = 35f, ChatRetry = 6f;

    const float DownTime = 9f, TooMuch = 1.3f;             // 주저앉아 있는 시간, 다친 정도의 합이 이보다 크면 주저앉는다

    enum State { Resting, Walking, Greeting, Startled, Chatting, Down }

    static readonly int SpeedId = Animator.StringToHash("Speed");
    static readonly List<VillagerWalk> walkers = new List<VillagerWalk>();
    static readonly Dictionary<Transform, VillagerWalk> taken = new Dictionary<Transform, VillagerWalk>();     // 장소마다 한 명씩

    Villager villager;
    Animator animator;
    NavMeshAgent agent;
    HurtPose hurt;
    Transform place;
    State state;
    float speed, stateEnd, nextGreet, waited, stuck;
    float groundY, hopStart = -10f, scaredUntil = -1f;
    Vector3 shotFrom;
    bool running, flees;
    Transform staring;
    VillagerWalk partner;
    bool leads, myTurn;
    float nextChat, nextLine;
    int linesLeft;
    float struckAt = -10f;

    /// <summary>총소리에 놀라거나 달아나는 중인가.</summary>
    public bool Upset => running || state == State.Startled || state == State.Down;

    /// <summary>하던 일을 멈추고 who를 쳐다본다. null이면 다시 제 할 일을 한다. 총소리에 놀라면 저절로 풀린다.</summary>
    public void StareAt(Transform who)
    {
        if (who != null) EndChat();
        else if (staring != null) stateEnd = Mathf.Max(stateEnd, Time.time + 1f);
        staring = who;
    }

    /// <summary>모두 하던 일을 멈추고 spots에 서서 who를 구경한다. 화면이 어두울 때 부른다.</summary>
    public static void Gather(IReadOnlyList<Vector3> spots, Transform who)
    {
        int next = 0;
        foreach (VillagerWalk walker in walkers)
            if (next < spots.Count && walker.WatchFrom(spots[next], who)) next++;
    }

    /// <summary>구경을 끝내고 제 할 일로 돌아간다.</summary>
    public static void Disperse()
    {
        foreach (VillagerWalk walker in walkers) walker.StareAt(null);
    }

    bool WatchFrom(Vector3 spot, Transform who)
    {
        if (state == State.Down || !NavMesh.SamplePosition(spot, out NavMeshHit hit, 1f, NavMesh.AllAreas)) return false;
        EndChat();
        agent.Warp(hit.position);
        agent.ResetPath();
        groundY = hit.position.y;
        transform.position = hit.position;
        Vector3 way = who.position - hit.position;
        transform.rotation = Quaternion.LookRotation(new Vector3(way.x, 0f, way.z));
        speed = 0f;
        running = false;
        Rest(1f);
        staring = who;
        return true;
    }

    /// <summary>플레이어와 이야기하는 동안 하던 일을 멈추고 마주 보게 한다.</summary>
    public void Engage(bool engaged)
    {
        villager.Engaged = engaged;
        if (engaged) EndChat();
        else
        {
            nextGreet = Time.time + GreetAgain;
            stateEnd = Mathf.Max(stateEnd, Time.time + 2f);      // 말이 끝나자마자 돌아서지 않는다
        }
    }

    void Awake() => villager = GetComponent<Villager>();

    void Start()
    {
        animator = GetComponent<Animator>();
        hurt = HurtPose.Add(gameObject, LeftStance, armed: false, heals: true);
        if (villager.Flesh != null) villager.Flesh.Struck += OnStruck;
        if (places.Length < 2 || !NavMesh.SamplePosition(transform.position, out NavMeshHit start, 1.5f, NavMesh.AllAreas))
        {
            enabled = false;
            return;
        }

        // 움직이는 충돌체는 Rigidbody가 있어야 물리가 제대로 따라온다
        if (!TryGetComponent(out Rigidbody _)) gameObject.AddComponent<Rigidbody>().isKinematic = true;

        transform.position = start.position;
        groundY = start.position.y;
        agent = gameObject.AddComponent<NavMeshAgent>();
        agent.radius = 0.5f;
        agent.height = 1.4f;
        agent.acceleration = 100f;                          // 빨라지고 느려지는 것은 speed로 정한다
        agent.autoBraking = false;
        agent.updatePosition = false;                       // 길 위의 위치만 받아 오고, 높이와 방향은 여기서 정한다
        agent.updateRotation = false;
        agent.avoidancePriority = Random.Range(30, 70);     // 마주치면 한쪽이 더 많이 비킨다

        foreach (Transform spot in places)
            if (spot != null && (spot.position - transform.position).sqrMagnitude < 1f && Take(spot)) break;
        state = State.Resting;
        stateEnd = Time.time + Random.Range(0.5f, 6f);      // 모두 한꺼번에 출발하지 않게
        nextChat = Time.time + Random.Range(4f, 15f);
        walkers.Add(this);
    }

    void OnEnable() => Revolver.Shot += OnShot;

    void OnDisable()
    {
        Revolver.Shot -= OnShot;
        EndChat();
        walkers.Remove(this);
        if (place != null && taken.TryGetValue(place, out VillagerWalk owner) && owner == this) taken.Remove(place);
        place = null;
    }

    void Update()
    {
        if (Time.deltaTime <= 0f) return;
        float turned = 0f, goalSpeed = 0f;

        // 처음 알아본 순간에만 멈춘다. 무관심한 주민은 그냥 지나간다
        if (state == State.Walking && !running && villager.Noticing && villager.Attitude != Villager.Mood.Indifferent && Time.time > nextGreet)
        {
            state = State.Greeting;
            stateEnd = Time.time + Random.Range(2.5f, 4f);
        }

        if (state == State.Down)
        {
            if (!hurt.IsDown)
            {
                if (brave) Rest(4f);
                else Flee();
            }
        }
        else if (state == State.Startled)
        {
            turned = TurnTo(shotFrom - transform.position, Facing);
            if (Time.time > stateEnd)
            {
                if (flees) Flee();
                else Rest(Random.Range(2f, 5f));
            }
        }
        else if (staring != null && !running && !villager.Engaged) turned = TurnTo(staring.position - transform.position, Facing);
        else if (state == State.Chatting)
        {
            turned = partner != null ? TurnTo(partner.transform.position - transform.position, Facing) : 0f;
            if (leads) Converse();
        }
        else if (villager.IsTalking || villager.Engaged || state == State.Greeting)
        {
            if (villager.Noticing) turned = TurnTo(villager.Player.position - transform.position, villager.Engaged ? Facing : GreetView);
            if (state == State.Greeting && Time.time > stateEnd && !villager.IsTalking && !villager.Engaged)
            {
                nextGreet = Time.time + GreetAgain;
                state = State.Walking;
            }
        }
        else if (state == State.Resting)
        {
            if (Time.time < scaredUntil) turned = TurnTo(shotFrom - transform.position, Facing);      // 달아난 곳에서 쏜 쪽을 살핀다
            else if (place != null && (place.position - transform.position).sqrMagnitude < 1f) turned = TurnTo(place.forward, Facing);
            if (Time.time > stateEnd) Leave();
        }
        else if (!agent.pathPending)
        {
            if (agent.remainingDistance < Arrived || !agent.hasPath)
            {
                Rest(Random.Range(restTime.x, restTime.y));
                if (running)
                {
                    running = false;
                    scaredUntil = Time.time + CalmTime * 0.5f;
                    villager.Show(Villager.Expression.Sad, CalmTime * 0.5f);
                }
            }
            else
            {
                Vector3 way = agent.desiredVelocity.sqrMagnitude > 0.0001f ? agent.desiredVelocity : agent.steeringTarget - transform.position;
                turned = TurnTo(way, 0f);
                float off = Vector3.Angle(transform.forward, new Vector3(way.x, 0f, way.z));
                goalSpeed = !running && PlayerInFront(way) ? 0f : (running ? RunSpeed : walkSpeed) * hurt.Pace * Mathf.InverseLerp(StopAngle, SlowAngle, off);
                CheckProgress(goalSpeed);
                if (!running) LookForChat();
            }
        }

        Move(goalSpeed);
        // 제자리에서 돌 때도 발을 옮겨 딛는다
        float pace = Mathf.Max(speed, Mathf.Min(Mathf.Abs(turned) / Time.deltaTime * 0.005f, 0.45f));
        animator.SetFloat(SpeedId, pace > 0.12f ? pace : 0f);
        animator.speed = Mathf.MoveTowards(animator.speed, pace > 0.12f ? Mathf.Max(pace / (WalkClipSpeed * hurt.Stride), 0.4f) : 1f, Time.deltaTime * 4f);
    }

    void Move(float goalSpeed)
    {
        speed = Mathf.MoveTowards(speed, goalSpeed, Acceleration * (running || state == State.Startled ? 3f : 1f) * Time.deltaTime);
        agent.speed = Mathf.Max(speed, 0.01f);
        agent.isStopped = speed < 0.02f;

        Vector3 next = agent.nextPosition;
        // 길은 평평하므로 바퀴 자국과 마루의 높이는 실제 땅에서 잰다. 자기 충돌체 안에서 시작한 광선은 자신에게 맞지 않는다
        if (Physics.Raycast(new Vector3(next.x, groundY + 0.5f, next.z), Vector3.down, out RaycastHit ground, 1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            groundY = Mathf.Lerp(groundY, ground.point.y, 1f - Mathf.Exp(-Time.deltaTime * 12f));
        next.y = groundY + Mathf.Sin(Mathf.Clamp01((Time.time - hopStart) / HopTime) * Mathf.PI) * HopHeight;
        transform.position = next;
    }

    // way 쪽으로 몸을 돌리고, 이번에 돈 각도를 돌려준다. 이미 within 안에 있으면 돌지 않는다
    float TurnTo(Vector3 way, float within)
    {
        way.y = 0f;
        if (way.sqrMagnitude < 0.0001f) return 0f;
        float angle = Vector3.SignedAngle(transform.forward, way, Vector3.up);
        if (Mathf.Abs(angle) <= within) return 0f;
        float fastest = running || state == State.Startled ? TurnSpeed * 3f : TurnSpeed;
        float step = Mathf.Clamp(angle * 5f, -fastest, fastest) * Time.deltaTime;
        transform.Rotate(0f, step, 0f);
        return step;
    }

    // 플레이어가 길을 막으면 잠깐 기다렸다가 돌아간다
    bool PlayerInFront(Vector3 way)
    {
        Vector3 between = villager.Player != null ? villager.Player.position - transform.position : Vector3.zero;
        between.y = 0f;
        bool blocked = villager.Player != null && between.magnitude < Near && Vector3.Angle(way, between) < 50f;
        if (!blocked)
        {
            waited = Mathf.Max(0f, waited - Time.deltaTime);
            return false;
        }
        waited += Time.deltaTime;
        if (waited > WaitForPlayer)
        {
            waited = 0f;
            Leave();
        }
        return true;
    }

    // 서로 막혀 나아가지 못하면 다른 곳으로 간다
    void CheckProgress(float goalSpeed)
    {
        stuck = goalSpeed > 0.1f && agent.velocity.magnitude < 0.08f ? stuck + Time.deltaTime : 0f;
        if (stuck < StuckTime) return;
        stuck = 0f;
        Leave();
    }

    void Leave()
    {
        int first = Random.Range(0, places.Length);
        for (int i = 0; i < places.Length; i++)
        {
            Transform next = places[(first + i) % places.Length];
            if (next == null || next == place || !NavMesh.SamplePosition(next.position, out NavMeshHit spot, 1f, NavMesh.AllAreas) || !Take(next)) continue;
            agent.SetDestination(spot.position);
            state = State.Walking;
            return;
        }
        state = State.Resting;                              // 모두 차 있으면 조금 뒤에 다시 찾는다
        stateEnd = Time.time + 2f;
    }

    void Rest(float seconds)
    {
        state = State.Resting;
        stateEnd = Time.time + seconds;
    }

    // ---- 총소리 ----
    void OnShot(Vector3 from, Vector3 to)
    {
        if (agent == null) return;
        float distance = Vector3.Distance(from, transform.position), miss = MissDistance(from, to);
        if (distance > HearShot && miss > FleeHit) return;
        if (VillageJob.Running && Time.time - struckAt >= 0.1f) return;      // 의뢰의 총소리에는 익숙하다. 맞으면 물론 놀란다

        EndChat();
        staring = null;
        shotFrom = from;
        if (state == State.Down) return;                    // 주저앉아 있으면 달아나지 못한다
        bool struck = Time.time - struckAt < 0.1f;
        nextGreet = Time.time + CalmTime;                   // 한동안은 반갑게 멈춰 서지 않는다
        if (!struck && hurt.Total < 0.2f) hopStart = Time.time + Random.Range(0f, 0.08f);
        if (running) return;                                // 이미 달아나는 중이면 한 번 더 움찔할 뿐이다
        flees = !brave && (distance < FleeShot || miss < FleeHit);
        if (!struck) villager.Show(brave ? Villager.Expression.Angry : Villager.Expression.Surprised, brave ? 5f : flees ? 6f : 2.5f);
        state = State.Startled;
        stateEnd = Time.time + (brave ? 3f : Random.Range(0.35f, 0.7f));
        scaredUntil = Time.time + (brave ? 5f : 3f);
    }

    // ---- 총에 맞음 ----
    void OnStruck(ShotBody.Wound wound)
    {
        struckAt = Time.time;
        EndChat();
        shotFrom = transform.position - wound.direction * 5f;
        villager.Talk(0f);
        villager.Show(Villager.Expression.Sad, 14f);
        hurt.Hurt(wound, 1f);
        if (!enabled || (!hurt.BothLegs && hurt.Total < TooMuch)) return;
        hurt.Collapse(DownTime);
        running = false;
        state = State.Down;
        Juice.Pool(villager.Flesh.Kind, transform.position, 0.95f, 8f);
    }

    // 총알이 지나간 선에서 떨어진 거리
    float MissDistance(Vector3 from, Vector3 to)
    {
        Vector3 way = to - from, me = transform.position + Vector3.up * 0.7f;
        float along = Mathf.Clamp01(Vector3.Dot(me - from, way) / Mathf.Max(way.sqrMagnitude, 0.01f));
        return Vector3.Distance(from + way * along, me);
    }

    // 갈 수 있는 장소 가운데 쏜 곳에서 가장 멀고, 쏜 사람을 지나치지 않아도 되는 곳으로 뛴다
    void Flee()
    {
        Transform best = null;
        float bestScore = float.MinValue;
        Vector3 away = transform.position - shotFrom;
        away.y = 0f;
        var spots = new HashSet<Transform>(places);
        foreach (VillagerWalk other in walkers) spots.UnionWith(other.places);      // 급할 때는 평소에 가지 않는 곳으로도 뛴다
        foreach (Transform spot in spots)
        {
            if (spot == null || spot == place || (taken.TryGetValue(spot, out VillagerWalk owner) && owner != null && owner != this)) continue;
            Vector3 way = spot.position - transform.position;
            way.y = 0f;
            float score = Vector3.Distance(spot.position, shotFrom) + Vector3.Dot(way.normalized, away.normalized) * 8f;
            if (score <= bestScore) continue;
            best = spot;
            bestScore = score;
        }
        if (best == null || !NavMesh.SamplePosition(best.position, out NavMeshHit hit, 1f, NavMesh.AllAreas) || !Take(best))
        {
            Rest(4f);
            return;
        }
        agent.SetDestination(hit.position);
        running = true;
        state = State.Walking;
    }

    // ---- 주민끼리의 이야기 ----
    bool CanChat => (state == State.Walking || state == State.Resting) && !running && !villager.Noticing && Time.time > scaredUntil && Time.time > nextChat;

    void LookForChat()
    {
        if (!CanChat) return;
        foreach (VillagerWalk other in walkers)
        {
            if (other == this || !other.CanChat || (other.transform.position - transform.position).sqrMagnitude > ChatDistance * ChatDistance) continue;
            if (Random.value > ChatChance)
            {
                nextChat = Time.time + ChatRetry;            // 이번에는 그냥 지나친다
                return;
            }
            StartChat(other, true);
            other.StartChat(this, false);
            return;
        }
    }

    void StartChat(VillagerWalk other, bool first)
    {
        partner = other;
        leads = first;
        state = State.Chatting;
        myTurn = Random.value < 0.5f;
        linesLeft = Random.Range(3, 7);
        nextLine = Time.time + 1f;                          // 서로 돌아선 뒤에 말을 꺼낸다
    }

    // 먼저 말을 건 쪽이 차례를 정한다. 한 사람이 말하면 다른 사람은 웃거나 놀라며 듣는다
    void Converse()
    {
        if (partner == null || partner.state != State.Chatting || partner.partner != this)
        {
            EndChat();
            return;
        }
        if (Time.time < nextLine) return;
        if (linesLeft-- <= 0)
        {
            EndChat();
            return;
        }
        VillagerWalk speaker = myTurn ? this : partner, listener = myTurn ? partner : this;
        float line = Random.Range(1.6f, 3.2f);
        speaker.villager.Talk(line);
        float mood = Random.value;
        if (mood < 0.75f) listener.villager.Show(mood < 0.5f ? Villager.Expression.Smile : mood < 0.65f ? Villager.Expression.Surprised : Villager.Expression.Angry, line * 0.8f);
        myTurn = !myTurn;
        nextLine = Time.time + line + Random.Range(0.25f, 0.8f);
    }

    void EndChat()
    {
        if (state != State.Chatting) return;
        VillagerWalk other = partner;
        partner = null;
        nextChat = Time.time + ChatAgain + Random.Range(0f, 15f);
        villager.Talk(0f);
        bool arrived = agent == null || !agent.isActiveAndEnabled || !agent.isOnNavMesh || !agent.hasPath || agent.remainingDistance < Arrived;
        if (arrived) Rest(Random.Range(2f, 5f));
        else state = State.Walking;
        if (other != null && other.partner == this) other.EndChat();
    }

    bool Take(Transform spot)
    {
        if (taken.TryGetValue(spot, out VillagerWalk owner) && owner != null && owner != this) return false;
        if (place != null) taken.Remove(place);
        taken[spot] = this;
        place = spot;
        return true;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        foreach (Transform spot in places)
        {
            if (spot == null) continue;
            Gizmos.DrawWireSphere(spot.position, 0.25f);
            Gizmos.DrawRay(spot.position, spot.forward * 0.7f);
        }
    }
}
