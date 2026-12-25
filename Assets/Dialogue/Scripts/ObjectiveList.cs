using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 이 씬에서 차례로 할 일. 문구와 순서는 Inspector에서 고친다. 하나를 끝내면 다음 것이 화면에 나온다.
/// </summary>
public class ObjectiveList : MonoBehaviour
{
    public enum Finish
    {
        [Tooltip("대상 가까이 가면 끝난다")] Arrive,
        [Tooltip("대상 주민과 대화를 마치면 끝난다")] Talk,
        [Tooltip("다른 스크립트가 Next()를 부르거나 씬이 바뀔 때까지 남는다")] Manual,
    }

    [Serializable]
    public class Step
    {
        [Tooltip("화면에 나오는 문구")]
        public string text;
        public Transform target;
        public Finish finish;
        [Tooltip("Arrive일 때, 대상에 이만큼 가까워지면 끝난다 (m)")]
        [Min(0.1f)] public float distance = 2f;
        [Tooltip("대상의 위치에서 표시까지의 높이 (m)")]
        public float markerHeight = 1.75f;
    }

    [SerializeField] List<Step> steps = new List<Step>();

    int current = -1;
    Transform player;

    void OnEnable() => VillagerTalk.Finished += OnTalked;

    void OnDisable() => VillagerTalk.Finished -= OnTalked;

    void Start()
    {
        var movement = FindAnyObjectByType<TomatoMovement>();
        if (movement != null) player = movement.transform;
        Next();
    }

    /// <summary>지금 할 일을 끝내고 다음으로 넘어간다.</summary>
    public void Next()
    {
        current++;
        if (current >= steps.Count) Objectives.Clear();
        else Objectives.Set(steps[current].text, steps[current].target, steps[current].markerHeight);
    }

    void Update()
    {
        if (current >= steps.Count || steps[current].finish != Finish.Arrive || steps[current].target == null || player == null) return;
        Vector3 way = steps[current].target.position - player.position;
        way.y = 0f;
        if (way.sqrMagnitude < steps[current].distance * steps[current].distance) Next();
    }

    void OnTalked(VillagerTalk villager)
    {
        if (current >= 0 && current < steps.Count && steps[current].finish == Finish.Talk && steps[current].target == villager.transform) Next();
    }
}
