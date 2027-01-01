using System.Collections;
using UnityEngine;

/// <summary>
/// 역마차를 타는 조건: 레벨과 삯. 마부와 이야기하면 조건을 알려 주고, 채울 때까지 목표에 얼마나 모았는지 보여 준다.
/// StagecoachRide와 같은 물체에 붙인다. 이 스크립트를 빼면 전처럼 바로 탈 수 있다.
/// </summary>
[RequireComponent(typeof(StagecoachRide))]
public class CoachFare : MonoBehaviour
{
    [SerializeField, Min(1)] int level = 4;
    [SerializeField, Min(0)] int fare = 60;
    [SerializeField] VillagerTalk driver;

    [Tooltip("조건을 채운 뒤의 목표 (영어)")]
    [SerializeField] string rideText = "Ride the stagecoach";
    [Tooltip("모자랄 때 마부의 말. {0}은 레벨, {1}은 삯 (영어)")]
    [SerializeField] string refusal = "[TEMP] The fare is ${1}, and I only haul produce of level {0} and up. Folks in town have work for you.";

    const float MarkerHeight = 2.1f;

    bool asked;

    bool Ready => Growth.Level >= level && Growth.Money >= fare;

    void OnEnable() => VillagerTalk.Finished += OnTalked;

    void OnDisable() => VillagerTalk.Finished -= OnTalked;

    void OnTalked(VillagerTalk who)
    {
        if (who != driver) return;
        asked = true;
        if (!Ready) StartCoroutine(Refuse());
    }

    IEnumerator Refuse()
    {
        yield return Dialogue.Say("Coach Driver", string.Format(Language.Of(refusal), level, fare));
    }

    // 의뢰를 하는 동안에는 의뢰의 목표가 나온다
    void Update()
    {
        if (!asked || VillageJob.Current != null || SceneTravel.Traveling) return;
        string text = Ready ? rideText : string.Format(Language.Of("Earn your fare: level {0}/{1}, ${2}/${3}"), Mathf.Min(Growth.Level, level), level, Growth.Money, fare);
        if (Objectives.Text != text) Objectives.Set(text, Ready ? transform : null, MarkerHeight);
    }

    /// <summary>삯을 낸다. 모자라면 거짓이다.</summary>
    public bool Pay() => Ready && Growth.Pay(fare);
}
