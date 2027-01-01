using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 콜로라도감자잎벌레. 감자뿐 아니라 토마토의 잎도 먹는, 서부에서 퍼진 해충이다.
/// 플레이어 가까이의 밭고랑에서 흙을 들썩이며 솟아 작물을 갉아 먹고, 먹는 만큼 뚱뚱해진다.
/// 작은 것은 밟으면 터진다. 다 자란 것은 밟히지 않고 덤벼들며, 총으로 뒤집은 뒤에 밟아야 한다.
/// 총소리가 나면 작은 것들은 흙 속에 숨었다가 가까운 곳에서 다시 나온다.
/// </summary>
public class Beetle : Shootable
{
    enum State { Rising, Eating, Hiding, Charging, Flipped, Dead }

    const float Stride = 0.24f, Swing = 26f, Lift = 20f;     // 한 걸음의 길이 (m), 다리가 앞뒤와 위로 움직이는 각도
    const float SmallSize = 1.15f, FatSize = 2.3f;
    const float RiseTime = 0.75f, HideTime = 1.3f, FlipTime = 3.5f, Turn = 260f;
    const float Depth = 0.4f;                                // 흙 속에 있을 때의 깊이. 크기에 곱한다
    const float BackHeight = 0.28f;                          // 뒤집혔을 때 등이 땅에 닿게 하는 높이
    const float NoticeRange = 1.7f;                          // 플레이어가 이보다 가까우면 달아난다 (m)
    const float ShoveWait = 1.6f;                            // 들이받은 뒤 다시 덤빌 때까지 (초)
    static readonly Vector3[] Hips = { new Vector3(0.10f, 0.11f, 0.13f), new Vector3(0.125f, 0.11f, 0.02f), new Vector3(0.11f, 0.11f, -0.10f) };
    static readonly float[] HipYaws = { -32f, 0f, 34f };

    readonly Transform[] legs = new Transform[6];
    Transform hull, player;
    GameObject wing, leg, body;
    State state;
    Vector2 furrow;                                          // 달아날 수 있는 고랑의 Z 범위
    float age, eaten, eatTime, speed, step, size, calm, nextChew;

    static readonly List<Beetle> All = new List<Beetle>();

    /// <summary>밟혀 죽었을 때.</summary>
    public event Action<Beetle> Stomped;
    /// <summary>작은 것이 총에 맞아 죽었을 때.</summary>
    public event Action<Beetle> Shot;
    /// <summary>작물을 다 먹고 뚱뚱해졌을 때.</summary>
    public event Action<Beetle> Fattened;
    /// <summary>총에 맞아 뒤집혔을 때.</summary>
    public event Action<Beetle> Flipped;
    /// <summary>플레이어를 들이받았을 때.</summary>
    public event Action<Beetle> Rammed;

    public bool Fat { get; private set; }
    public bool OnItsBack => state == State.Flipped;
    public Vector3 Heart => transform.position + Vector3.up * (0.2f * size);

    /// <param name="furrow">달아날 수 있는 고랑의 Z 범위</param>
    /// <param name="eatTime">다 자랄 때까지 먹는 시간 (초)</param>
    /// <param name="speed">다 자란 뒤 덤비는 속도 (m/s). 작을 때는 이 절반으로 달아난다</param>
    public static Beetle Make(GameObject body, GameObject wing, GameObject leg, Vector3 place, Vector2 furrow, float eatTime, float speed, Transform player, Transform parent)
    {
        var beetle = new GameObject("Beetle").AddComponent<Beetle>();
        beetle.transform.SetParent(parent, false);
        beetle.transform.SetPositionAndRotation(place, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
        (beetle.body, beetle.wing, beetle.leg, beetle.furrow, beetle.eatTime, beetle.speed, beetle.player) = (body, wing, leg, furrow, eatTime, speed, player);
        beetle.Build();
        return beetle;
    }

    void Build()
    {
        hull = new GameObject("Hull").transform;
        hull.SetParent(transform, false);
        Instantiate(body, hull);
        Instantiate(wing, hull);
        Instantiate(wing, hull).transform.localScale = new Vector3(-1f, 1f, 1f);     // 날개와 다리 모델은 오른쪽 것이라 왼쪽은 뒤집어 쓴다
        for (int i = 0; i < 6; i++)
        {
            legs[i] = new GameObject("Leg").transform;
            legs[i].SetParent(hull, false);
            Vector3 hip = Hips[i / 2];
            bool isLeft = i % 2 == 1;
            legs[i].localPosition = new Vector3(isLeft ? -hip.x : hip.x, hip.y, hip.z);
            Transform view = Instantiate(leg, legs[i]).transform;
            if (isLeft) view.localScale = new Vector3(-1f, 1f, 1f);
        }
        VillageWind.IgnoreShots(gameObject);
        AddTarget(new Vector3(0f, 0.17f, 0f), 0.3f);
        Transform target = transform.Find("Target");
        target.SetParent(hull, false);                       // 흙 속에 있을 때는 총에 맞지 않는다
        Physics.IgnoreCollision(target.GetComponent<Collider>(), player.GetComponent<CharacterController>());     // 몸에 막히면 밟을 수 없다
        Grow();
        hull.localPosition = Vector3.down * Depth;
    }

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    void Grow()
    {
        size = Fat ? FatSize : Mathf.Lerp(SmallSize, FatSize * 0.8f, eaten / eatTime);
        transform.localScale = Vector3.one * size;
    }

    void Enter(State next)
    {
        state = next;
        age = 0f;
    }

    void Update()
    {
        if (state == State.Dead || Time.deltaTime <= 0f) return;
        age += Time.deltaTime;
        calm -= Time.deltaTime;
        switch (state)
        {
            case State.Rising: Rise(); break;
            case State.Eating: Eat(); break;
            case State.Hiding: Hide(); break;
            case State.Charging: Charge(); break;
            case State.Flipped: Wriggle(); break;
        }
        if (Underfoot()) Die(player.forward, true);
    }

    // 솟는 중인 것도 절반쯤 나오면 밟을 수 있다
    bool Underfoot()
    {
        bool open = state == State.Eating || state == State.Flipped || (state == State.Rising && age > RiseTime * 0.6f);
        return open && Away().magnitude < 0.34f + 0.17f * size;
    }

    Vector3 Away() => Vector3.ProjectOnPlane(transform.position - player.position, Vector3.up);

    void Rise()
    {
        // 처음에는 흙만 들썩이고, 그 뒤에 튀어나온다
        if (UnityEngine.Random.value < Time.deltaTime * 14f) StepMarks.Kick(transform.position, 1);
        float up = Mathf.InverseLerp(0.45f, 1f, age / RiseTime);
        hull.localPosition = Vector3.up * (Mathf.Lerp(-Depth, 0f, up) + 0.12f * Mathf.Sin(up * Mathf.PI));
        if (age < RiseTime) return;
        hull.localPosition = Vector3.zero;
        StepMarks.Kick(transform.position, 4);
        Enter(State.Eating);
    }

    void Eat()
    {
        Vector3 away = Away();
        if (away.magnitude < NoticeRange)
        {
            // 고랑을 따라 플레이어의 반대쪽으로 달아난다. 플레이어보다 느리다
            float way = Mathf.Sign(away.z);
            Vector3 place = transform.position;
            float z = Mathf.Clamp(place.z + way * speed * 0.5f * Time.deltaTime, furrow.x, furrow.y), moved = Mathf.Abs(z - place.z);
            transform.position = new Vector3(place.x, place.y, z);
            Face(new Vector3(0f, 0f, way));
            Walk(moved);
            return;
        }
        eaten += Time.deltaTime;
        Grow();
        hull.localRotation = Quaternion.Euler(8f + 6f * Mathf.Sin(Time.time * 20f), 0f, 0f);
        if (Time.time > nextChew)
        {
            nextChew = Time.time + UnityEngine.Random.Range(1.4f, 2.4f);
            JobSounds.Play(JobSounds.Kind.Crunch, transform.position);
        }
        if (eaten < eatTime) return;
        Fat = true;
        Grow();
        calm = 0.6f;
        StepMarks.Kick(transform.position, 6);
        Enter(State.Charging);
        Fattened?.Invoke(this);
    }

    /// <summary>총소리에 놀라 흙 속으로 숨는다. 다 자란 것은 놀라지 않는다.</summary>
    public void Duck()
    {
        if (state != State.Eating && state != State.Rising) return;
        StepMarks.Kick(transform.position, 3);
        Enter(State.Hiding);
    }

    void Hide()
    {
        hull.localPosition = Vector3.MoveTowards(hull.localPosition, Vector3.down * Depth, Time.deltaTime * 2.5f);
        if (age < HideTime) return;
        Vector3 place = transform.position;
        transform.position = new Vector3(place.x, place.y, Mathf.Clamp(place.z + UnityEngine.Random.Range(-1.8f, 1.8f), furrow.x, furrow.y));
        Enter(State.Rising);
    }

    void Charge()
    {
        Vector3 away = Away();
        if (calm > 0f)
        {
            // 덤비기 전에 몸을 치켜든다
            hull.localRotation = Quaternion.Slerp(hull.localRotation, Quaternion.Euler(-16f, 0f, 0f), Time.deltaTime * 12f);
            Face(-away);
            return;
        }
        Face(-away);
        float moved = speed * Time.deltaTime;
        transform.position += transform.forward * moved;
        KeepApart();
        Walk(moved);
        if (away.magnitude > 0.34f + 0.17f * size) return;
        calm = ShoveWait;
        Rammed?.Invoke(this);
    }

    // 덤비는 것끼리 한 덩어리로 겹치지 않게 서로 밀어낸다
    void KeepApart()
    {
        foreach (Beetle other in All)
        {
            if (other == this || !other.Fat) continue;
            Vector3 gap = Vector3.ProjectOnPlane(transform.position - other.transform.position, Vector3.up);
            float room = 0.26f * (size + other.size);
            if (gap.magnitude < room && gap != Vector3.zero) transform.position += gap.normalized * ((room - gap.magnitude) * Mathf.Min(1f, 6f * Time.deltaTime));
        }
    }

    void Wriggle()
    {
        float over = Mathf.Clamp01(age / 0.28f), back = Mathf.InverseLerp(FlipTime - 0.3f, FlipTime, age);
        float turn = 180f * (over - back);
        hull.localRotation = Quaternion.Euler(0f, 0f, turn + (over >= 1f && back <= 0f ? Mathf.Sin(Time.time * 9f) * 9f : 0f));
        hull.localPosition = Vector3.up * (BackHeight * turn / 180f + 0.2f * Mathf.Sin(over * Mathf.PI));
        for (int i = 0; i < 6; i++)
            legs[i].localRotation = Quaternion.Euler(0f, HipYaws[i / 2] * (i % 2 == 1 ? -1f : 1f), Mathf.Sin(Time.time * 17f + i * 1.9f) * 28f);
        if (age < FlipTime) return;
        hull.localPosition = Vector3.zero;
        hull.localRotation = Quaternion.identity;
        calm = 0.4f;
        Enter(State.Charging);
    }

    void Face(Vector3 way)
    {
        way.y = 0f;
        if (way.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(way), Turn * Time.deltaTime);
    }

    void Walk(float moved)
    {
        step += moved / (Stride * size);
        for (int i = 0; i < 6; i++)
        {
            bool first = (i / 2 + i % 2) % 2 == 0;           // 왼쪽 앞뒤와 오른쪽 가운데가 한 조
            float phase = (step + (first ? 0f : 0.5f)) * Mathf.PI * 2f;
            float side = i % 2 == 1 ? -1f : 1f;
            float yaw = (HipYaws[i / 2] - Mathf.Cos(phase) * Swing) * side;
            float raise = Mathf.Max(0f, Mathf.Sin(phase)) * Lift * side;
            legs[i].localRotation = Quaternion.Euler(0f, yaw, raise);
        }
        hull.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(step * Mathf.PI * 2f) * 2.5f);
    }

    protected override void Struck(float damage, RaycastHit hit)
    {
        if (state == State.Dead || state == State.Flipped) return;
        Juice.Squirt(Juice.Kind.Gold, hit.point, hit.normal + Vector3.up * 0.6f, 35f, new Vector2(0.8f, 2.4f), 10);
        if (!Fat)
        {
            Die(-hit.normal, false);
            return;
        }
        JobSounds.Play(JobSounds.Kind.Squash, transform.position);
        Enter(State.Flipped);
        Flipped?.Invoke(this);
    }

    void Die(Vector3 push, bool stomped)
    {
        state = State.Dead;
        JobSounds.Play(JobSounds.Kind.Squash, transform.position);
        Juice.Pool(Juice.Kind.Gold, transform.position, (stomped ? 0.55f : 0.4f) * size, stomped ? 0.4f : 2f);
        if (stomped)
            for (int i = 0; i < 6; i++)                      // 밟히면 옆으로 납작하게 터진다
                Juice.Squirt(Juice.Kind.Gold, transform.position + Vector3.up * 0.1f, Quaternion.Euler(0f, i * 60f, 0f) * Vector3.forward + Vector3.up * 0.35f, 25f, new Vector2(1f, 2.6f), Fat ? 6 : 3);
        Debris debris = Debris.At(transform.position.y);
        push.y = 0f;
        Vector3 out_ = push * 1.2f + Vector3.up * (stomped ? 1.2f : 2.2f);
        if (!stomped) debris.Add(body, transform.position, transform.rotation, out_, size);
        debris.Add(wing, transform.position, transform.rotation, out_ + transform.right * 1.6f + Vector3.up, size);
        debris.Add(wing, transform.position, transform.rotation, out_ - transform.right * 1.6f + Vector3.up, size, true);
        for (int i = 0; i < 6; i++)
            debris.Add(leg, legs[i].position, legs[i].rotation, out_ * 0.6f + UnityEngine.Random.insideUnitSphere * 2f, size, i % 2 == 1);
        (stomped ? Stomped : Shot)?.Invoke(this);
        Destroy(gameObject);
    }
}
