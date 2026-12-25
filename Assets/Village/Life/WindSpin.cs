using UnityEngine;

/// <summary>바람의 세기에 맞춰 풍차 날개를 앞(Z)을 축으로 돌린다. 무거운 날개라 천천히 빨라지고 느려진다.</summary>
public class WindSpin : MonoBehaviour
{
    [Tooltip("바람이 약할 때와 셀 때의 도는 속도 (도/초)")]
    [SerializeField] Vector2 speed = new Vector2(25f, 170f);

    [Tooltip("바람을 따라가는 데 걸리는 시간 (초)")]
    [SerializeField, Min(0.01f)] float lag = 2.5f;

    float now, change;

    void Awake()
    {
        VillageWind.IgnoreShots(gameObject);
        now = speed.x;
        transform.Rotate(0f, 0f, Random.Range(0f, 360f), Space.Self);
    }

    void Update()
    {
        now = Mathf.SmoothDamp(now, Mathf.Lerp(speed.x, speed.y, VillageWind.Strength), ref change, lag);
        transform.Rotate(0f, 0f, now * Time.deltaTime, Space.Self);
    }
}
