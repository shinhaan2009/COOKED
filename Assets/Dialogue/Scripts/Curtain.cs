using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>화면 전체를 덮는 검은 막. ScreenFade가 부른다.</summary>
public class Curtain : MonoBehaviour
{
    const float LongestFrame = 0.05f;                        // 씬을 연 직후의 긴 프레임에 한꺼번에 밝아지지 않게

    Image cover;
    Coroutine fading;

    public void Build()
    {
        cover = StoryScreen.AddImage("Cover", transform, null, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
        cover.rectTransform.anchorMax = Vector2.one;
        Paint(0f);
    }

    public Coroutine FadeTo(float goal, float seconds)
    {
        if (fading != null) StopCoroutine(fading);
        return fading = StartCoroutine(Fade(goal, seconds));
    }

    /// <summary>바로 걷는다.</summary>
    public void Open()
    {
        if (fading != null) StopCoroutine(fading);
        Paint(0f);
    }

    IEnumerator Fade(float goal, float seconds)
    {
        float start = cover.color.a;
        for (float t = 0f; t < 1f; t += Mathf.Min(Time.unscaledDeltaTime, LongestFrame) / Mathf.Max(seconds, 0.001f))
        {
            Paint(Mathf.SmoothStep(start, goal, t));
            yield return null;
        }
        Paint(goal);
    }

    void Paint(float amount)
    {
        cover.color = new Color(0f, 0f, 0f, amount);
        cover.enabled = amount > 0f;
    }
}
