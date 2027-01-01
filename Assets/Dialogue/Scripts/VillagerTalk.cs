using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// 주민에게 말을 걸 수 있게 한다. 대사는 대사 파일에서 고친다. 다시 말을 걸면 파일의 다음 부분("---" 아래)이 나오고, 마지막 부분은 되풀이된다.
/// </summary>
[RequireComponent(typeof(Villager))]
public class VillagerTalk : Interactable
{
    [Tooltip("대사 파일 (Assets/Dialogue/Lines)")]
    [SerializeField] TextAsset lines;

    const float HoldFace = 600f;                             // 넘길 때까지 표정을 유지한다
    const float CameraDistance = 3.5f;
    // 카메라에서 볼 때 둘이 겹치면 토마토가 옆으로 비켜선다: 옆과 앞뒤 거리 (m), 걸을 수 있는 시간 (초)
    const float Beside = 1.3f, FrontBack = 0.7f, StepTime = 2.5f;

    /// <summary>말을 걸었을 때. 대사가 나오기 전이다.</summary>
    public static event Action<VillagerTalk> Started;
    /// <summary>대화를 끝까지 마쳤을 때.</summary>
    public static event Action<VillagerTalk> Finished;
    /// <summary>처음 말을 걸었을 때 대사보다 먼저 보여 줄 연출. 주민과 그 이름(영어)을 받는다. 없으면 바로 대사가 나온다.</summary>
    public static Func<VillagerTalk, string, IEnumerator> Introduction;

    Villager villager;
    VillagerWalk walk;
    int talks;

    public override bool Available => lines != null && (walk == null || !walk.Upset);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear()
    {
        Started = Finished = null;
        Introduction = null;
    }

    void Awake()
    {
        villager = GetComponent<Villager>();
        walk = GetComponent<VillagerWalk>();
    }

    public override void Use(Transform player) => StartCoroutine(Talk(player));

    IEnumerator Talk(Transform player)
    {
        var movement = player.GetComponent<TomatoMovement>();
        var stats = player.GetComponent<PlayerStats>();
        var face = player.GetComponentInChildren<TomatoFace>();
        var view = Camera.main != null ? Camera.main.GetComponent<VillageCamera>() : null;

        void Act(DialogueLine line)
        {
            if (line.SaidBy(stats))
            {
                villager.Talk(0f);
                if (face != null) face.Show(line.Mood ?? TomatoFace.Expression.Neutral, HoldFace);
            }
            else if (line.Speaker != "")
            {
                villager.Talk(line.Seconds);
                if (line.Mood is TomatoFace.Expression mood) villager.Show(ToVillager(mood), HoldFace);
                else villager.Show(Villager.Expression.Neutral, 0f);
            }
        }

        PlayerControl.Lock(this);
        if (walk != null) walk.Engage(true);
        if (view != null) view.Watch(transform, CameraDistance);
        Coroutine step = movement != null ? StartCoroutine(StandBeside(movement, view)) : null;
        Started?.Invoke(this);
        if (talks == 0 && Introduction != null) yield return Introduction(this, NameIn(stats));
        Dialogue.LineStarted += Act;

        yield return Dialogue.Play(lines, talks++);

        Dialogue.LineStarted -= Act;
        villager.Talk(0f);
        villager.Show(Villager.Expression.Neutral, 0f);
        if (face != null) face.Show(TomatoFace.Expression.Neutral, 0f);
        if (movement != null)
        {
            StopCoroutine(step);
            movement.StopStepping();
            movement.StopFacing();
        }
        if (view != null) view.StopWatching();
        if (walk != null) walk.Engage(false);
        PlayerControl.Unlock(this);
        Finished?.Invoke(this);
    }

    // 첫 대사들에서 주인공이 아닌 사람의 이름을 찾는다
    string NameIn(PlayerStats stats)
    {
        foreach (var part in DialogueLine.Read(lines))
            foreach (DialogueLine line in part)
                if (line.Speaker != "" && !line.SaidBy(stats)) return line.Speaker;
        return "";
    }

    // 주민을 바라보게 하고, 한쪽이 다른 쪽의 얼굴을 가리는 자리이면 옆으로 비켜서게 한다
    IEnumerator StandBeside(TomatoMovement movement, VillageCamera view)
    {
        Transform player = movement.transform;
        Vector3 right = Vector3.right;
        if (view != null) right = Vector3.ProjectOnPlane(view.transform.right, Vector3.up).normalized;
        Vector3 forward = Vector3.Cross(right, Vector3.up);
        Vector3 from = player.position - transform.position;
        float side = Vector3.Dot(from, right), depth = Mathf.Clamp(Vector3.Dot(from, forward), -FrontBack, FrontBack);

        if (Mathf.Abs(side) < Beside - 0.1f)
        {
            // 가까운 쪽이 막혀 있으면 반대쪽으로 간다. 둘 다 막혀 있으면 그대로 선다
            float near = side < 0f ? -Beside : Beside;
            Vector3 Spot(float x) => new Vector3(transform.position.x, player.position.y, transform.position.z) + right * x + forward * depth;
            if (IsClear(player, Spot(near))) movement.StepTo(Spot(near));
            else if (IsClear(player, Spot(-near))) movement.StepTo(Spot(-near));
        }

        for (float end = Time.time + StepTime; Time.time < end;)
        {
            Vector3 way = transform.position - player.position;
            movement.Face(Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg);
            yield return null;
        }
        movement.StopStepping();
    }

    // 플레이어가 point까지 곧게 걸어갈 수 있는가
    bool IsClear(Transform player, Vector3 point)
    {
        Vector3 up = Vector3.up * 0.75f, way = point - player.position;
        foreach (RaycastHit hit in Physics.SphereCastAll(player.position + up, 0.4f, way.normalized, way.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            if (!hit.transform.IsChildOf(player) && !hit.transform.IsChildOf(transform)) return false;
        return true;
    }

    // 주민의 얼굴에는 없는 표정을 가까운 것으로 바꾼다
    static Villager.Expression ToVillager(TomatoFace.Expression mood) => mood switch
    {
        TomatoFace.Expression.Smile or TomatoFace.Expression.Smirk => Villager.Expression.Smile,
        TomatoFace.Expression.Angry => Villager.Expression.Angry,
        TomatoFace.Expression.Surprised => Villager.Expression.Surprised,
        TomatoFace.Expression.Sad or TomatoFace.Expression.Pain => Villager.Expression.Sad,
        _ => Villager.Expression.Neutral,
    };
}
