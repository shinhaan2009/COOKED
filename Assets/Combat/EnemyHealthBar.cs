using UnityEngine;
using UnityEngine.UI;

/// <summary>적의 머리 위에 뜨는 체력 바. 맞으면 나타났다가 조금 뒤 사라지고, 항상 카메라를 향한다.</summary>
public class EnemyHealthBar : MonoBehaviour
{
    const float Width = 0.9f, Height = 0.075f, Edge = 0.015f;
    const float ShowTime = 4f, FadeTime = 0.4f, Drain = 1.6f;

    static readonly Color Back = new Color(0.1f, 0.07f, 0.05f, 0.85f), Fill = new Color(0.80f, 0.20f, 0.13f);

    CanvasGroup group;
    RectTransform fill;
    Transform view;
    float shown = 1f, target = 1f, hideAt = -1f;

    public static EnemyHealthBar Create(Transform owner, float height)
    {
        var bar = new GameObject("Health bar", typeof(Canvas), typeof(CanvasGroup)).AddComponent<EnemyHealthBar>();
        bar.transform.SetParent(owner, false);
        bar.transform.localPosition = Vector3.up * height;
        return bar;
    }

    void Awake()
    {
        GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        ((RectTransform)transform).sizeDelta = new Vector2(Width, Height);
        group = GetComponent<CanvasGroup>();
        group.alpha = 0f;
        AddImage("Back", Back, 0f);
        fill = AddImage("Fill", Fill, Edge);
        if (Camera.main != null) view = Camera.main.transform;
    }

    RectTransform AddImage(string label, Color color, float inset)
    {
        var image = new GameObject(label, typeof(Image)).GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        RectTransform rect = image.rectTransform;
        rect.SetParent(transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.one * inset;
        rect.offsetMax = Vector2.one * -inset;
        return rect;
    }

    /// <summary>남은 체력(0~1)을 보여 준다.</summary>
    public void Show(float left)
    {
        target = left;
        hideAt = Time.time + (left > 0f ? ShowTime : 0.5f);
    }

    void LateUpdate()
    {
        group.alpha = Mathf.MoveTowards(group.alpha, Time.time < hideAt ? 1f : 0f, Time.deltaTime / FadeTime * (Time.time < hideAt ? 6f : 1f));
        shown = Mathf.MoveTowards(shown, target, Drain * Time.deltaTime);
        // 채워진 부분만 왼쪽에서부터 남긴다
        fill.anchorMax = new Vector2(Mathf.Lerp(2f * Edge / Width, 1f, shown), 1f);
        fill.gameObject.SetActive(shown > 0f);
        if (view != null) transform.rotation = view.rotation;
    }
}
