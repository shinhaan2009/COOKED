using UnityEngine;

/// <summary>스탯 바 한 줄. 값이 바뀌면 바가 부드럽게 따라간다.</summary>
public class PlayerHudRow : MonoBehaviour
{
    [SerializeField] UnityEngine.UI.Text label;
    [SerializeField] UnityEngine.UI.Image fill;
    [SerializeField] UnityEngine.UI.Text number;

    [Tooltip("바가 새 값까지 가는 데 걸리는 시간 (초)")]
    [SerializeField, Min(0f)] float smoothTime = 0.2f;

    float target;
    float velocity;

    public void Show(PlayerStats.Stat stat, Color color, bool instant)
    {
        Show(Language.Of(stat.name), stat.value, stat.max, color, instant);
    }

    public void Show(string words, float value, float max, Color color, bool instant)
    {
        label.text = words;
        fill.color = color;
        number.text = Mathf.RoundToInt(value).ToString();
        target = max > 0f ? Mathf.Clamp01(value / max) : 0f;
        if (instant)
        {
            fill.fillAmount = target;
            velocity = 0f;
        }
    }

    // 게임이 일시 정지되어도 바는 마저 움직인다
    void Update()
    {
        if (Mathf.Approximately(fill.fillAmount, target) || Time.unscaledDeltaTime <= 0f) return;
        fill.fillAmount = Mathf.SmoothDamp(fill.fillAmount, target, ref velocity, smoothTime,
            Mathf.Infinity, Time.unscaledDeltaTime);
    }
}
