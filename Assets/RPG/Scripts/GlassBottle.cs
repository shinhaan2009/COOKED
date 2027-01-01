using System;
using UnityEngine;

/// <summary>쏘면 깨지는 병. 세워 두면(Stand) 정해진 시간 뒤에 사라지고, 던지면(Toss) 돌며 날아가 떨어진다.</summary>
public class GlassBottle : Shootable
{
    const float Rise = 0.18f, Gravity = 6.2f;                // 올라오는 시간, 날아가는 병의 중력 (맞힐 틈이 나게 실제보다 느리다)
    const float Middle = 0.17f;                              // 병 가운데의 높이 (m)
    const int Shards = 11;

    GameObject shard;
    Vector3 velocity, spin;
    float age, life, ground;
    bool flying, done;
    Transform body;

    /// <summary>깨졌을 때: 자신과 남은 시간의 비율(0~1).</summary>
    public event Action<GlassBottle, float> Broken;
    /// <summary>맞히지 못하고 사라지거나 떨어졌을 때.</summary>
    public event Action<GlassBottle> Missed;

    public Vector3 Heart => body.position;
    public Vector3 Foot { get; private set; }

    public static GlassBottle Make(GameObject model, GameObject shard, Vector3 place, Transform parent)
    {
        var bottle = new GameObject("Bottle").AddComponent<GlassBottle>();
        bottle.transform.SetParent(parent, false);
        bottle.shard = shard;
        bottle.Foot = place;
        // 가운데를 축으로 돌게 한 겹 감싼다
        bottle.body = bottle.transform;
        bottle.transform.position = place + Vector3.up * Middle;
        Transform view = Instantiate(model, bottle.transform).transform;
        view.localPosition = Vector3.down * Middle;
        VillageWind.IgnoreShots(view.gameObject);
        return bottle;
    }

    public void Stand(float seconds)
    {
        life = seconds;
        transform.rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
        transform.localScale = Vector3.one * 0.01f;
        AddTarget(Vector3.zero, 0.21f);
    }

    public void Toss(Vector3 speed, float floor)
    {
        flying = true;
        velocity = speed;
        ground = floor;
        life = 10f;
        spin = new Vector3(UnityEngine.Random.Range(260f, 420f), UnityEngine.Random.Range(-60f, 60f), UnityEngine.Random.Range(-160f, 160f));
        AddTarget(Vector3.zero, 0.27f);
        JobSounds.Play(JobSounds.Kind.Throw, transform.position);
    }

    void Update()
    {
        if (done) return;
        age += Time.deltaTime;
        if (flying)
        {
            velocity += Vector3.down * (Gravity * Time.deltaTime);
            transform.position += velocity * Time.deltaTime;
            transform.Rotate(spin * Time.deltaTime, Space.World);
            if (transform.position.y > ground + 0.1f) return;
            Shatter(Vector3.up);
            Miss();
            return;
        }
        float shown = Mathf.Min(age / Rise, (life - age) / Rise);
        transform.localScale = Vector3.one * Mathf.Clamp(shown, 0.01f, 1f);
        if (age >= life) Miss();
    }

    void Miss()
    {
        done = true;
        Missed?.Invoke(this);
        Destroy(gameObject);
    }

    protected override void Struck(float damage, RaycastHit hit)
    {
        if (done) return;
        done = true;
        Shatter(-hit.normal);
        Broken?.Invoke(this, Mathf.Clamp01(1f - age / life));
        Destroy(gameObject);
    }

    void Shatter(Vector3 push)
    {
        JobSounds.Play(JobSounds.Kind.Glass, transform.position);
        Debris debris = Debris.At(flying ? ground : Mathf.Max(0f, Foot.y - 0.01f));
        for (int i = 0; i < Shards; i++)
        {
            Vector3 way = UnityEngine.Random.insideUnitSphere;
            debris.Add(shard, transform.position + transform.up * (way.y * 0.14f) + way * 0.05f, UnityEngine.Random.rotation,
                way * 2.2f + push * 1.6f + Vector3.up * 1.4f + velocity * 0.4f, UnityEngine.Random.Range(0.6f, 1.7f));
        }
    }
}
