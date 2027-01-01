using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// 식칼을 든 사람 적. 플레이어를 보거나 총소리를 들으면 쫓아가고, 가까우면 몸을 감았다가 한 발 내디디며 칼로 비스듬히 벤다.
/// 플레이어가 갈 수 없는 곳으로 벗어나면 제자리로 돌아가며 회복한다.
/// 총에 맞은 부위에 따라 반응한다: 다리는 절뚝이고, 칼 든 팔은 공격이 약하고 뜸해지고, 머리는 크게 다친다.
/// 씬에 VillageWalkArea가 있어야 움직인다. 프리팹을 그 구역 안에 놓으면 된다.
/// </summary>
[RequireComponent(typeof(Animator))]
public class Enemy : MonoBehaviour
{
    [Header("체력과 보상")]
    [SerializeField, Min(1f)] float maxHealth = 100f;
    [Tooltip("물리쳤을 때 오르는 당도")]
    [SerializeField, Min(0f)] float sweetnessReward = 10f;
    [Tooltip("물리쳤을 때 회복되는 신선도")]
    [SerializeField, Min(0f)] float freshnessReward = 15f;

    [Header("알아보기")]
    [Tooltip("이 거리 안에 들어오면 알아본다 (m)")]
    [SerializeField, Min(0f)] float sightDistance = 9f;
    [Tooltip("이 거리 안에서 난 총소리를 듣는다 (m)")]
    [SerializeField, Min(0f)] float hearDistance = 22f;

    [Header("싸우기")]
    [Tooltip("쫓아가는 속도 (m/s). 플레이어는 2.4, 조준하면 1.0이다")]
    [SerializeField, Min(0.1f)] float chaseSpeed = 1.9f;
    [SerializeField, Min(0f)] float damage = 20f;
    [Tooltip("이 거리에서 칼을 휘두르기 시작한다 (m)")]
    [SerializeField, Min(0.5f)] float attackDistance = 1.25f;
    [Tooltip("내려치는 순간 이 거리 안에 있으면 맞는다 (m)")]
    [SerializeField, Min(0.5f)] float attackReach = 1.45f;

    enum State { Waiting, Chasing, Attacking, Flinching, Returning, Dead }

    // 동작 파일(anim_cook.py)의 시간과 맞춘 값
    const float LeftStance = 0.25f;                          // Walk에서 왼발로 서 있는 가운데 때 (0~1)
    const float WalkClipSpeed = 1.404f;                      // Walk를 원래 빠르기로 재생할 때 발이 미끄러지지 않는 속도
    const float StrikeTime = 0.68f, AttackLength = 1.5f, FlinchLength = 0.43f;
    const float LungeStart = 0.5f, LungeEnd = 0.667f, LungeSpeed = 1.53f, LungeStop = 0.95f;   // 앞발을 내디디며 0.255m 나아간다

    const float ChaseTurn = 260f, AimTurn = 110f;            // 몸을 돌리는 속도 (도/초). 칼을 치켜든 뒤에는 느려서 옆으로 피할 수 있다
    const float StrikeAngle = 55f, StartAngle = 25f;
    const float Rest = 0.35f, Turns = 0.55f;                 // 한 번 친 뒤 쉬는 시간, 다른 적과 공격이 겹치지 않는 간격
    const float HeadDamage = 2f, LimbDamage = 0.65f;         // 부위에 따른 피해의 배율
    const float LegFlinch = 0.8f, HeadFlinch = 0.9f, KneelTime = 2.2f;      // 다리, 머리를 맞았을 때와 두 다리를 다 맞아 주저앉는 시간
    const float WeakArm = 0.45f, SlowArm = 1.1f;             // 칼 든 팔을 다치면 줄어드는 피해의 비율과 늘어나는 쉬는 시간 (초)
    const float FlinchAgain = 1.3f;                          // 연달아 맞아도 이 시간 안에는 다시 움찔하지 않는다
    const float CallDistance = 9f, GiveUpTime = 3f, HealPerSecond = 25f;
    const float Acceleration = 5f, Blend = 0.12f;
    const float LieTime = 6f, SinkTime = 2f;

    static readonly int IdleState = Animator.StringToHash("Idle"), WalkState = Animator.StringToHash("Walk"),
        AttackState = Animator.StringToHash("Attack"), HitState = Animator.StringToHash("Hit"), DieState = Animator.StringToHash("Die");
    static readonly List<Enemy> all = new List<Enemy>();
    static float nextTurn;

    Animator animator;
    NavMeshAgent agent;
    NavMeshPath path;
    CapsuleCollider body;
    EnemyHealthBar bar;
    ShotBody flesh;
    HurtPose hurt;
    ShotBody.Wound? wound;                                   // 방금 맞은 자리
    float flinchTime = FlinchLength, poolAt = -1f;
    PlayerHealth player;
    State state;
    int shownState;
    float health, stateTime, speed, moved, readyAt, nextFlinch, unreachable, nextPath, nextLook, groundY;
    bool struck;
    Vector3 post;
    Quaternion postFacing;

    /// <summary>적이 쓰러질 때마다 알린다.</summary>
    public static event Action<Enemy> Died;
    /// <summary>씬에 살아 있는 적.</summary>
    public static IReadOnlyList<Enemy> All => all;
    /// <summary>참이면 아무도 플레이어를 알아보지 못하고, 맞지도 않는다. 쫓던 적은 제자리로 돌아간다. 이야기 장면에서 쓴다.</summary>
    public static bool Unaware { get; set; }

    /// <summary>center에서 radius(m) 안에 있는 적이 바로 덤빈다. 가까운 동료에게도 번진다.</summary>
    public static void Alarm(Vector3 center, float radius)
    {
        foreach (Enemy enemy in all.ToArray())
            if (enemy.agent != null && Flat(enemy.transform.position - center).magnitude < radius) enemy.Notice();
    }

    public float SweetnessReward => sweetnessReward;
    public float FreshnessReward => freshnessReward;
    public float Health => health;
    public bool IsDead => state == State.Dead;
    /// <summary>방금 맞은 부위의 피해 배율.</summary>
    public float Weakness => wound?.part switch
    {
        ShotBody.Part.Head => HeadDamage,
        ShotBody.Part.Arm or ShotBody.Part.Leg => LimbDamage,
        _ => 1f,
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear()
    {
        all.Clear();
        nextTurn = 0f;
        Died = null;
        Unaware = false;
    }

    void Awake()
    {
        animator = GetComponent<Animator>();
        body = GetComponent<CapsuleCollider>();
        path = new NavMeshPath();
        flesh = ShotBody.Add(gameObject, Juice.Kind.Blood);
        flesh.Struck += hit => wound = hit;
        hurt = HurtPose.Add(gameObject, LeftStance, armed: true, heals: false);
        health = maxHealth;
    }

    void OnEnable()
    {
        all.Add(this);
        Revolver.Shot += OnShot;
    }

    void OnDisable()
    {
        all.Remove(this);
        Revolver.Shot -= OnShot;
    }

    void Start()
    {
        player = FindAnyObjectByType<PlayerHealth>();
        bar = EnemyHealthBar.Create(transform, body.height + 0.25f);
        groundY = transform.position.y;
        animator.Play(IdleState, 0, UnityEngine.Random.value);
        shownState = IdleState;

        if (!NavMesh.SamplePosition(transform.position, out NavMeshHit start, 1.5f, NavMesh.AllAreas))
        {
            Debug.LogWarning("Enemy: 걸을 수 있는 구역(VillageWalkArea) 밖에 있어 움직이지 못합니다.", this);
            enabled = false;
            return;
        }
        if (!TryGetComponent(out Rigidbody _)) gameObject.AddComponent<Rigidbody>().isKinematic = true;
        transform.position = post = start.position;
        postFacing = transform.rotation;
        agent = gameObject.AddComponent<NavMeshAgent>();
        agent.radius = 0.25f;
        agent.height = 1.5f;
        agent.acceleration = 100f;                           // 빨라지고 느려지는 것은 speed로 정한다
        agent.autoBraking = false;
        agent.updatePosition = false;
        agent.updateRotation = false;
        agent.avoidancePriority = UnityEngine.Random.Range(30, 70);
    }

    /// <summary>총알 등에 맞는다. 쓰러뜨렸으면 true.</summary>
    public bool TakeHit(float amount)
    {
        if (state == State.Dead || Unaware) return false;
        health = Mathf.Max(0f, health - amount);
        bar.Show(health / maxHealth);
        ShotBody.Part? part = wound?.part;
        bool couldStand = !hurt.BothLegs;
        if (wound.HasValue) hurt.Hurt(wound.Value, health > 0f ? 0.55f : 0f);
        wound = null;
        if (health <= 0f)
        {
            Die();
            return true;
        }
        bool falls = couldStand && hurt.BothLegs;
        if (falls) hurt.Collapse(KneelTime);
        if (falls || Time.time >= nextFlinch)
        {
            nextFlinch = Time.time + FlinchAgain;
            flinchTime = falls ? KneelTime + 0.5f : part == ShotBody.Part.Leg ? LegFlinch : part == ShotBody.Part.Head ? HeadFlinch : FlinchLength;
            Enter(State.Flinching);
            Play(HitState, 0.05f, true);
        }
        else Notice();
        return false;
    }

    void Update()
    {
        if (Time.deltaTime <= 0f) return;
        stateTime += Time.deltaTime;
        float goalSpeed = 0f;
        Vector3 toPlayer = player != null ? Flat(player.transform.position - transform.position) : Vector3.forward * 1000f;
        bool playerAlive = player != null && !player.IsDead && !Unaware;

        switch (state)
        {
            case State.Waiting:
                TurnTo(postFacing * Vector3.forward, AimTurn);
                if (playerAlive) Look(toPlayer);
                break;

            case State.Chasing:
                if (!playerAlive) { Enter(State.Returning); break; }
                goalSpeed = Chase(toPlayer);
                break;

            case State.Attacking:
                Attack(toPlayer, playerAlive);
                break;

            case State.Flinching:
                if (stateTime > flinchTime) Enter(State.Chasing);
                break;

            case State.Returning:
                goalSpeed = Return();
                if (playerAlive) Look(toPlayer);
                break;

            case State.Dead:
                Sink();
                return;
        }

        Move(goalSpeed);
        if (state != State.Attacking && state != State.Flinching)
        {
            bool walking = speed > 0.1f;
            Play(walking ? WalkState : IdleState, Blend, false);
            animator.speed = walking ? Mathf.Max(moved / (WalkClipSpeed * hurt.Stride), 0.4f) : 1f;
        }
        else animator.speed = 1f;
    }

    void Enter(State next)
    {
        state = next;
        stateTime = 0f;
        struck = false;
        nextPath = 0f;
        unreachable = 0f;
    }

    void Play(int animation, float blend, bool restart)
    {
        if (shownState == animation && !restart) return;
        shownState = animation;
        animator.speed = 1f;
        animator.CrossFadeInFixedTime(animation, blend, 0, 0f);
    }

    // ---- 알아보기 ----
    void Look(Vector3 toPlayer)
    {
        if (toPlayer.magnitude > sightDistance || Time.time < nextLook) return;
        nextLook = Time.time + 0.2f;
        if (FindPath()) Notice();
    }

    void Notice()
    {
        if (Unaware || state != State.Waiting && state != State.Returning) return;
        Enter(State.Chasing);
        // 가까이 있는 동료도 함께 덤빈다
        foreach (Enemy other in all)
            if (other != this && other.state == State.Waiting && Flat(other.transform.position - transform.position).magnitude < CallDistance) other.Notice();
    }

    void OnShot(Vector3 from, Vector3 to)
    {
        if (agent != null && !Unaware && state == State.Waiting && Flat(from - transform.position).magnitude < hearDistance && FindPath()) Notice();
    }

    // ---- 쫓아가기 ----
    // 플레이어가 서 있는 곳까지 갈 수 있으면 true
    bool FindPath()
    {
        if (!NavMesh.SamplePosition(player.transform.position, out NavMeshHit spot, 1.2f, NavMesh.AllAreas)) return false;
        NavMesh.CalculatePath(agent.nextPosition, spot.position, NavMesh.AllAreas, path);
        if (path.status != NavMeshPathStatus.PathComplete) return false;
        agent.SetPath(path);
        return true;
    }

    float Chase(Vector3 toPlayer)
    {
        if (Time.time >= nextPath)
        {
            nextPath = Time.time + 0.2f;
            unreachable = FindPath() ? 0f : unreachable + 0.2f;
            if (unreachable > GiveUpTime)
            {
                Enter(State.Returning);
                return 0f;
            }
        }

        float distance = toPlayer.magnitude;
        if (distance < attackDistance)
        {
            TurnTo(toPlayer, ChaseTurn);
            if (Vector3.Angle(transform.forward, toPlayer) < StartAngle && Time.time > readyAt && Time.time > nextTurn)
            {
                nextTurn = Time.time + Turns;
                Enter(State.Attacking);
                Play(AttackState, 0.08f, true);
            }
            return 0f;
        }
        return Walk(chaseSpeed);
    }

    float Walk(float pace)
    {
        if (agent.pathPending || !agent.hasPath) return 0f;
        Vector3 way = Flat(agent.desiredVelocity.sqrMagnitude > 0.0001f ? agent.desiredVelocity : agent.steeringTarget - transform.position);
        TurnTo(way, ChaseTurn);
        return pace * hurt.Pace * Mathf.InverseLerp(100f, 30f, Vector3.Angle(transform.forward, way));      // 뒤돌아선 채로 미끄러지지 않게
    }

    float Return()
    {
        health = Mathf.Min(maxHealth, health + HealPerSecond * Time.deltaTime);
        if (Flat(post - transform.position).magnitude < 0.35f)
        {
            Enter(State.Waiting);
            hurt.Recover();
            return 0f;
        }
        if (Time.time >= nextPath)
        {
            nextPath = Time.time + 1f;
            agent.SetDestination(post);
        }
        return Walk(chaseSpeed * 0.7f);
    }

    // ---- 공격 ----
    void Attack(Vector3 toPlayer, bool playerAlive)
    {
        if (stateTime < StrikeTime && playerAlive) TurnTo(toPlayer, AimTurn);
        if (stateTime > LungeStart && stateTime < LungeEnd && toPlayer.magnitude > LungeStop) agent.Move(transform.forward * (LungeSpeed * Time.deltaTime));
        if (!struck && stateTime >= StrikeTime)
        {
            struck = true;
            if (playerAlive && toPlayer.magnitude < attackReach && Vector3.Angle(transform.forward, toPlayer) < StrikeAngle)
                player.TakeHit(damage * (1f - WeakArm * hurt.RightArm), transform.position);
        }
        if (stateTime >= AttackLength)
        {
            readyAt = Time.time + Rest + SlowArm * hurt.RightArm;
            Enter(State.Chasing);
        }
    }

    // ---- 움직임 ----
    void Move(float goalSpeed)
    {
        speed = Mathf.MoveTowards(speed, goalSpeed, Acceleration * Time.deltaTime);
        agent.speed = Mathf.Max(speed, 0.01f);
        agent.isStopped = speed < 0.02f;
        Vector3 next = agent.nextPosition;
        // 길은 평평하므로 밭고랑의 높이는 실제 땅에서 잰다. 자기 충돌체 안에서 시작한 광선은 자신에게 맞지 않는다
        if (Physics.Raycast(new Vector3(next.x, groundY + 0.5f, next.z), Vector3.down, out RaycastHit ground, 1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            groundY = Mathf.Lerp(groundY, ground.point.y, 1f - Mathf.Exp(-Time.deltaTime * 12f));
        // 모퉁이를 돌거나 동료를 피하면 speed보다 느리게 나아가므로, 발은 실제로 움직인 거리에 맞춘다
        moved = Mathf.Lerp(moved, Flat(next - transform.position).magnitude / Time.deltaTime, 1f - Mathf.Exp(-Time.deltaTime * 15f));
        transform.position = new Vector3(next.x, groundY, next.z);
    }

    void TurnTo(Vector3 way, float fastest)
    {
        if (way.sqrMagnitude < 0.0001f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(way), fastest * Time.deltaTime);
    }

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    // ---- 쓰러짐 ----
    void Die()
    {
        Enter(State.Dead);
        all.Remove(this);
        Revolver.Shot -= OnShot;
        body.enabled = false;
        flesh.Dead = true;
        poolAt = Time.time + 1.1f;                          // 다 넘어진 뒤에 그 아래로 고인다
        if (agent != null) agent.enabled = false;
        Play(DieState, 0.06f, true);
        Died?.Invoke(this);
    }

    // 누워 있다가 땅속으로 가라앉아 사라진다
    void Sink()
    {
        if (poolAt > 0f && Time.time > poolAt)
        {
            poolAt = -1f;
            Juice.Pool(Juice.Kind.Blood, flesh.Middle, 1.35f, 6f);
        }
        if (stateTime > LieTime) transform.position += Vector3.down * (0.5f / SinkTime * Time.deltaTime);
        if (stateTime > LieTime + SinkTime) Destroy(gameObject);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, sightDistance);
        Gizmos.DrawWireSphere(transform.position, attackDistance);
    }
}
