using UnityEngine;

/// <summary>
/// 마차를 끄는 로봇 말. 선 채로 고개를 돌리고, 귀를 쫑긋거리고, 꼬리를 흔들고, 발을 구르고, 증기를 뿜는다.
/// 플레이어가 다가오면 쳐다보고, 총소리가 나면 놀라 고개를 쳐든다. 말의 앞은 이 물체의 +X, 왼쪽은 +Z.
/// </summary>
public class RobotHorse : MonoBehaviour
{
    [Header("관절")]
    [SerializeField] Transform neck;
    [SerializeField] Transform head, jaw, earLeft, earRight, tail;
    [Tooltip("앞다리의 어깨와 무릎 (왼쪽, 오른쪽)")]
    [SerializeField] Transform[] shoulders = new Transform[2];
    [SerializeField] Transform[] knees = new Transform[2];

    [Header("증기")]
    [SerializeField] Material steamMaterial;
    [Tooltip("증기가 나오는 굴뚝의 끝 (이 물체 기준)")]
    [SerializeField] Vector3[] vents = new Vector3[0];
    [Tooltip("굴뚝이 증기를 뿜는 간격 (초)")]
    [SerializeField, Min(0.1f)] float chuffEvery = 1.4f;
    [SerializeField] float chuffSize = 0.22f;

    [Header("반응")]
    [Tooltip("이 거리 안의 플레이어를 쳐다본다 (m)")]
    [SerializeField] float noticeDistance = 4.5f;
    [Tooltip("이 거리 안의 총소리에 놀란다 (m)")]
    [SerializeField] float startleDistance = 18f;
    [Tooltip("고개를 좌우로 돌릴 수 있는 각도 (도). 옆의 말과 부딪히지 않을 만큼")]
    [SerializeField] float maxTurn = 32f;

    static readonly Vector3 Nostril = new Vector3(0.39f, -0.4f, 0.066f);       // 머리 기준. 반대쪽은 Z를 뒤집는다
    const float StompTime = 0.75f;

    /// <summary>기계처럼 빠르게 움직여 살짝 지나쳤다가 멈추는 관절의 각도.</summary>
    struct Servo
    {
        public float angle, target;
        float speed;

        public void Step(float stiffness, float damping, float time)
        {
            speed += ((target - angle) * stiffness * stiffness - 2f * damping * stiffness * speed) * time;
            angle += speed * time;
        }

        public void Kick(float amount) => speed += amount;
    }

    Servo turn, nod, twist, earL, earR, sway;
    Quaternion earLeftRest, earRightRest;
    ParticleSystem steam;
    Transform player;
    float gazeDue, earDue, swishDue, swishEnd, stompDue, chewDue, chewEnd, breathDue, chuffDue, startledUntil, seed;
    float stompStart = -10f;
    int stompLeg;
    bool landed = true;

    void Awake()
    {
        seed = Random.Range(0f, 100f);
        earLeftRest = earLeft.localRotation;
        earRightRest = earRight.localRotation;
        steam = SmokePuffs.Create("Steam", transform, steamMaterial, rise: 0.05f, drag: 1.4f, growth: 3f, swirl: 0.25f);
        gazeDue = Time.time + Random.Range(0.5f, 3f);
        swishDue = Time.time + Random.Range(1f, 6f);
        stompDue = Time.time + Random.Range(4f, 12f);
        chewDue = Time.time + Random.Range(3f, 15f);
        breathDue = Time.time + Random.Range(1f, 4f);
    }

    void Start()
    {
        var movement = FindAnyObjectByType<TomatoMovement>();
        if (movement != null) player = movement.transform;
    }

    void OnEnable() => Revolver.Shot += OnShot;
    void OnDisable() => Revolver.Shot -= OnShot;

    void OnShot(Vector3 from, Vector3 to)
    {
        float near = Mathf.Min(Vector3.Distance(from, transform.position), Vector3.Distance(to, transform.position + Vector3.up));
        if (near > startleDistance) return;
        startledUntil = Time.time + Random.Range(1.6f, 2.8f);
        nod.Kick(Mathf.Lerp(260f, 90f, near / startleDistance));
        stompDue = Mathf.Min(stompDue, Time.time + Random.Range(0.25f, 0.8f));
        breathDue = Time.time + Random.Range(0.05f, 0.25f);
    }

    void Update()
    {
        bool startled = Time.time < startledUntil;
        Gaze(startled);
        Ears(startled);
        Tail(startled);
        Legs();
        Steam(startled);

        // 프레임이 늦어져도 튀지 않게 잘게 나누어 계산한다
        for (float left = Mathf.Min(Time.deltaTime, 0.1f); left > 0f; left -= 0.01f)
        {
            float step = Mathf.Min(left, 0.01f);
            turn.Step(7f, 0.6f, step);
            nod.Step(8f, 0.45f, step);
            twist.Step(9f, 0.4f, step);
            earL.Step(26f, 0.4f, step);
            earR.Step(26f, 0.4f, step);
            sway.Step(6f, 0.3f, step);
        }

        // 보일러가 도는 가벼운 떨림을 얹는다
        float hum = Mathf.Sin((Time.time + seed) * 1.7f) * 0.9f + (Mathf.PerlinNoise(Time.time * 9f, seed) - 0.5f) * 0.5f;
        neck.localRotation = Quaternion.Euler(0f, turn.angle * 0.45f, nod.angle * 0.45f + hum);
        head.localRotation = Quaternion.Euler(twist.angle, turn.angle * 0.55f, nod.angle * 0.55f - hum * 0.6f);
        float chew = Time.time < chewEnd ? Mathf.Abs(Mathf.Sin(Time.time * 5f)) * 7f : 0f;
        jaw.localRotation = Quaternion.Euler(0f, 0f, startled ? -12f : -chew);
        earLeft.localRotation = earLeftRest * Quaternion.Euler(0f, earL.angle, Mathf.Max(0f, earL.angle));
        earRight.localRotation = earRightRest * Quaternion.Euler(0f, -earR.angle, Mathf.Max(0f, earR.angle));
        tail.localRotation = Quaternion.Euler(sway.angle, 0f, -Mathf.Abs(sway.angle) * 0.3f);
    }

    void Gaze(bool startled)
    {
        if (Time.time > chewDue)
        {
            chewEnd = Time.time + Random.Range(1.5f, 3.5f);
            chewDue = chewEnd + Random.Range(6f, 18f);
        }
        if (startled)
        {
            nod.target = 20f;
            return;
        }
        if (player != null)
        {
            Vector3 toPlayer = transform.InverseTransformPoint(player.position + Vector3.up * 0.8f) - neck.localPosition;
            float side = -Mathf.Atan2(toPlayer.z, toPlayer.x) * Mathf.Rad2Deg;
            if (new Vector2(toPlayer.x, toPlayer.z).magnitude < noticeDistance && Mathf.Abs(side) < 120f)
            {
                turn.target = Mathf.Clamp(side, -maxTurn, maxTurn);
                nod.target = -4f;
                twist.target = Mathf.Sin((Time.time + seed) * 0.6f) > 0.75f ? 9f : 0f;      // 가끔 고개를 갸웃한다
                gazeDue = Time.time + Random.Range(1f, 2.5f);
                return;
            }
        }
        if (Time.time < gazeDue) return;
        gazeDue = Time.time + Random.Range(2f, 6.5f);
        turn.target = Random.value < 0.4f ? 0f : Random.Range(-0.6f, 0.6f) * maxTurn;
        nod.target = Random.value < 0.3f ? Random.Range(-16f, -9f) : Random.Range(-4f, 4f);
        twist.target = 0f;
        if (Random.value < 0.18f) twist.Kick(Random.value < 0.5f ? 190f : -190f);       // 나사가 풀린 듯 고개를 턴다
    }

    void Ears(bool startled)
    {
        if (startled)
        {
            earL.target = earR.target = 38f;      // 뒤로 젖힌다
            return;
        }
        if (Time.time < earDue) return;
        earDue = Time.time + Random.Range(0.8f, 3.5f);
        if (Random.value < 0.5f) earL.target = Random.Range(-22f, 24f);
        else earR.target = Random.Range(-22f, 24f);
    }

    void Tail(bool startled)
    {
        if (Time.time > swishDue)
        {
            swishEnd = Time.time + Random.Range(0.8f, 2f);
            swishDue = swishEnd + Random.Range(2f, 8f);
        }
        float wind = transform.InverseTransformDirection(VillageWind.Direction).z * VillageWind.Strength;
        bool swishing = startled || Time.time < swishEnd;
        sway.target = -wind * 14f + (swishing ? Mathf.Sin(Time.time * 6.5f) * 24f : 0f);
    }

    void Legs()
    {
        if (Time.time > stompDue && landed)
        {
            stompStart = Time.time;
            stompDue = Time.time + Random.Range(7f, 20f);
            stompLeg = Random.Range(0, 2);
            landed = false;
        }
        if (landed) return;

        // 천천히 들어 올렸다가 세게 내려놓는다
        float t = (Time.time - stompStart) / StompTime;
        float lift = t < 0.6f ? Mathf.SmoothStep(0f, 1f, t / 0.45f) : 1f - Mathf.Pow(Mathf.Clamp01((t - 0.6f) / 0.4f), 2f);
        shoulders[stompLeg].localRotation = Quaternion.Euler(0f, 0f, lift * 24f);
        knees[stompLeg].localRotation = Quaternion.Euler(0f, 0f, -lift * 52f);
        if (t < 1f) return;
        landed = true;
        Vector3 hoof = knees[stompLeg].TransformPoint(new Vector3(0f, -0.5f, 0f));
        for (int i = 0; i < 7; i++)
        {
            Vector2 out2 = Random.insideUnitCircle;
            SmokePuffs.Emit(steam, hoof, new Vector3(out2.x, 0.15f, out2.y) * 0.7f, 0.16f, 0.9f, new Color(0.80f, 0.64f, 0.45f, 0.45f));
        }
    }

    void Steam(bool startled)
    {
        Vector3 drift = VillageWind.Direction * (VillageWind.Strength * 1.2f);
        if (Time.time > chuffDue)
        {
            chuffDue = Time.time + chuffEvery * Random.Range(0.85f, 1.15f) * (startled ? 0.35f : 1f);
            foreach (Vector3 vent in vents)
                for (int i = 0; i < 2; i++)
                    SmokePuffs.Emit(steam, transform.TransformPoint(vent), Vector3.up * Random.Range(0.5f, 0.9f) + drift, chuffSize, Random.Range(1.4f, 2.4f), new Color(0.86f, 0.84f, 0.80f, 0.34f));
        }
        if (Time.time > breathDue)
        {
            breathDue = Time.time + Random.Range(3f, 6f);
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < (startled ? 5 : 3); i++)
                {
                    Vector3 from = head.TransformPoint(new Vector3(Nostril.x, Nostril.y, Nostril.z * side));
                    Vector3 way = head.TransformDirection(new Vector3(0.7f, -0.55f, 0.45f * side)).normalized;
                    SmokePuffs.Emit(steam, from, way * Random.Range(0.8f, 1.6f) + drift * 0.5f, 0.10f, Random.Range(0.5f, 1.0f), new Color(0.93f, 0.92f, 0.90f, 0.42f));
                }
        }
    }
}
