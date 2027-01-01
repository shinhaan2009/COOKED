using UnityEngine;
using UnityEngine.UI;

/// <summary>가게를 드나들 때 카메라가 바뀌는 순간을 가리는 짧은 암전. 스탯 바와 목표 표시는 가리지 않는다.</summary>
public class RoomFade
{
    const float OutTime = 0.12f, InTime = 0.22f;
    const int Order = -10;                  // 다른 화면들보다 아래

    Image cover;
    float dark;

    /// <summary>한 프레임만큼 어두워지거나 밝아진다. 완전히 어두워졌으면 true.</summary>
    public bool Step(bool darken, float time)
    {
        if (!darken && dark <= 0f) return false;
        if (cover == null) Create();
        dark = Mathf.MoveTowards(dark, darken ? 1f : 0f, time / (darken ? OutTime : InTime));
        cover.color = new Color(0f, 0f, 0f, dark);
        cover.enabled = dark > 0f;
        return darken && dark >= 1f;
    }

    void Create()
    {
        var screen = new GameObject("Shop door fade", typeof(Canvas));
        var canvas = screen.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = Order;
        cover = new GameObject("Cover", typeof(Image)).GetComponent<Image>();
        cover.transform.SetParent(screen.transform, false);
        cover.raycastTarget = false;
        cover.rectTransform.anchorMin = Vector2.zero;
        cover.rectTransform.anchorMax = Vector2.one;
        cover.rectTransform.offsetMin = cover.rectTransform.offsetMax = Vector2.zero;
    }
}
