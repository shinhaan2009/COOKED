using UnityEngine;

/// <summary>역마차에 타면 다른 씬으로 간다. 지금 목표가 이 물체를 가리킬 때만 탈 수 있다.</summary>
public class StagecoachRide : Interactable
{
    [Tooltip("도착할 씬의 이름")]
    [SerializeField] string scene = "Restaurant";

    [Tooltip("켜면 목표와 상관없이 언제나 탈 수 있다")]
    [SerializeField] bool always;

    public override bool Available => !SceneTravel.Traveling && (always || Objectives.Target == transform);

    public override void Use(Transform player)
    {
        if (TryGetComponent(out CoachFare fare) && !fare.Pay()) return;
        SceneTravel.Go(scene);
    }
}
