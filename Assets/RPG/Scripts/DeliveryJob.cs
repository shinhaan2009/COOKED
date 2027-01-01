using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 술집 주인의 배달. 병이 든 상자를 머리에 이고 주민들에게 시간 안에 나른다.
/// 갑자기 멈추거나 돌면 상자가 기울고, 너무 기울면 병이 떨어져 깨진다. 남은 시간과 병이 점수가 된다.
/// </summary>
[DefaultExecutionOrder(200)]                                // 몸을 기울이는 스크립트들이 뼈를 움직인 뒤에 상자를 얹는다
public class DeliveryJob : VillageJob
{
    [SerializeField] GameObject crate, bottle, shard;

    [Tooltip("배달을 받을 수 있는 주민")]
    [SerializeField] Transform[] customers = new Transform[0];

    const int Stops = 4, Bottles = 6, BottlePoints = 12, SecondPoints = 6;
    const float HandOver = 1.7f, HeadTop = 1.06f, CrateSize = 0.62f, CrownDepth = 0.12f, CrateSink = 0.03f;
    const float Spring = 70f, Damping = 7f, Push = 4.6f, Spill = 21f, SpillAgain = 0.7f;      // 기울기의 탄성, 잦아드는 정도, 가속이 미는 힘, 병이 떨어지는 각도, 다음 병까지의 시간

    readonly List<Transform> cargo = new List<Transform>();
    Transform load, body;
    Vector3 seat;                                            // 몸통 뼈에서 본 상자의 자리
    TomatoMovement movement;
    Vector3 lastVelocity;
    Vector2 tilt, tiltSpeed;
    float nextSpill;

    protected override IEnumerator Play()
    {
        movement = Player.GetComponent<TomatoMovement>();
        MakeLoad();
        var left = new List<Transform>();
        Transform last = null;
        for (int stop = 0; stop < Stops && cargo.Count > 0; stop++)
        {
            if (left.Count == 0) left.AddRange(customers);
            left.Remove(last);
            Transform goal = left[Random.Range(0, left.Count)];
            left.Remove(goal);
            last = goal;
            string name = Language.Of(NameOf(goal));
            Objectives.Set(string.Format(Language.Of("Deliver to the {0}"), name), goal);
            float slack = Mathf.Max(1.15f, 1.7f - stop * 0.1f - Stage * 0.06f);
            TimeLeft = Mathf.Max(TimeLeft, 0f) * 0.5f + 2.5f + Flat(goal.position - Player.position).magnitude / 2.4f * slack;

            while (Flat(goal.position - Player.position).magnitude > HandOver)
            {
                if (TimeLeft <= 0f || cargo.Count == 0) yield break;
                Balance();
                yield return null;
            }
            Hit(cargo.Count * BottlePoints + Mathf.CeilToInt(TimeLeft) * SecondPoints, goal.position + Vector3.up * 1.2f);
            Combo += 2;                                     // 한 집마다 배수가 오른다
            JobSounds.Play(JobSounds.Kind.Pickup, goal.position);
        }
    }

    static Vector3 Flat(Vector3 way) => new Vector3(way.x, 0f, way.z);

    // 주민 프리팹의 이름을 화면의 이름으로
    static string NameOf(Transform who) => who.name switch
    {
        "CoachDriver" => "Coach Driver",
        "SaloonKeeper" => "Saloon Keeper",
        "Fertilizer" => "Fertilizer Seller",
        _ => who.name,
    };

    void MakeLoad()
    {
        load = new GameObject("Load").transform;
        load.SetParent(Player, false);
        load.position = Crown(out body);
        if (body != null) seat = body.InverseTransformPoint(load.position);
        Transform box = Instantiate(crate, load).transform;
        box.localScale = new Vector3(CrateSize, CrateSize * 0.55f, CrateSize);
        VillageWind.IgnoreShots(box.gameObject);
        for (int i = 0; i < Bottles; i++)
        {
            Transform one = Instantiate(bottle, load).transform;
            one.localPosition = new Vector3((i % 3 - 1) * 0.12f, 0.12f, (i / 3 - 0.5f) * 0.17f);
            VillageWind.IgnoreShots(one.gameObject);
            cargo.Add(one);
        }
        lastVelocity = movement.Velocity;
        tilt = tiltSpeed = Vector2.zero;
        nextSpill = Time.time + 1f;
    }

    // 머리 꼭대기의 한가운데와, 그곳의 피부를 움직이는 뼈. 지금 자세의 피부에서 가장 높은 부분을 잰다
    Vector3 Crown(out Transform bone)
    {
        bone = null;
        SkinnedMeshRenderer skin = null;
        foreach (var part in Player.GetComponentsInChildren<SkinnedMeshRenderer>())
            if (skin == null || part.sharedMesh.vertexCount > skin.sharedMesh.vertexCount) skin = part;
        if (skin == null || !skin.sharedMesh.isReadable) return Player.position + Vector3.up * HeadTop;
        var shape = new Mesh();
        skin.BakeMesh(shape, true);
        Vector3[] points = shape.vertices;
        Destroy(shape);
        float top = float.MinValue;
        for (int i = 0; i < points.Length; i++)
        {
            points[i] = skin.transform.TransformPoint(points[i]);
            top = Mathf.Max(top, points[i].y);
        }
        BoneWeight[] weights = skin.sharedMesh.boneWeights;
        var pulls = new float[skin.bones.Length];
        var area = new Bounds();
        int strongest = -1;
        for (int i = 0; i < points.Length; i++)
        {
            if (points[i].y < top - CrownDepth) continue;
            if (strongest < 0) area = new Bounds(points[i], Vector3.zero);
            else area.Encapsulate(points[i]);
            int main = weights[i].boneIndex0;
            pulls[main] += weights[i].weight0;
            if (strongest < 0 || pulls[main] > pulls[strongest]) strongest = main;
        }
        bone = skin.bones[strongest];
        return new Vector3(area.center.x, top - CrateSink, area.center.z);
    }

    void Balance()
    {
        float time = Mathf.Min(Time.deltaTime, 0.033f);
        if (time <= 0f) return;
        Vector3 pull = (movement.Velocity - lastVelocity) / Time.deltaTime;
        lastVelocity = movement.Velocity;
        // 가속하는 쪽의 반대로 넘어가려 한다
        tiltSpeed += (new Vector2(-pull.x, -pull.z) * (Push * 10f) - tilt * Spring - tiltSpeed * Damping) * time;
        tilt += tiltSpeed * time;
        load.rotation = Quaternion.Euler(tilt.y, 0f, -tilt.x) * Player.rotation;
        if (tilt.magnitude < Spill || Time.time < nextSpill) return;

        nextSpill = Time.time + SpillAgain;
        Transform fallen = cargo[cargo.Count - 1];
        cargo.RemoveAt(cargo.Count - 1);
        GlassBottle.Make(bottle, shard, fallen.position, transform).Toss(new Vector3(tilt.x, 0f, tilt.y) * 0.05f + Vector3.up * 1.2f, Player.position.y);
        Destroy(fallen.gameObject);
        BreakCombo();
        Screen.Pop(fallen.position, Language.Of("Spilled!"), true);
    }

    // 애니메이션이 몸을 움직인 뒤에 머리를 따라간다
    void LateUpdate()
    {
        if (load != null && body != null) load.position = body.TransformPoint(seat);
    }

    protected override void CleanUp()
    {
        if (load != null) Destroy(load.gameObject);
        cargo.Clear();
        Objectives.Clear();
    }
}
