using UnityEngine;

/// <summary>화면 전체를 검게 덮거나 걷는다. 코루틴에서 yield return ScreenFade.Out(1f)로 기다릴 수 있다.</summary>
public static class ScreenFade
{
    /// <summary>검게 덮는다. In을 부르거나 씬이 다시 열릴 때까지 그대로 있다.</summary>
    public static Coroutine Out(float seconds) => StoryScreen.Instance.Curtain.FadeTo(1f, seconds);

    public static Coroutine In(float seconds) => StoryScreen.Instance.Curtain.FadeTo(0f, seconds);
}
