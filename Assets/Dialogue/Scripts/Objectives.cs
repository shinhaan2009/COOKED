using System;
using UnityEngine;

/// <summary>
/// 화면 오른쪽 위에 다음에 할 일을 보여 준다. 대상이 있으면 그 위에(화면 밖이면 가장자리에) 표시와 거리가 나온다.
/// 씬이 바뀌면 지워지므로, 새 씬에서는 Start나 그 뒤에 부른다.
/// </summary>
public static class Objectives
{
    public static event Action Changed;

    public static string Text { get; private set; } = "";
    public static Transform Target { get; private set; }
    /// <summary>대상의 위치에서 표시까지의 높이 (m).</summary>
    public static float Height { get; private set; }

    public static void Set(string text, Transform target = null, float height = 1.75f)
    {
        _ = StoryScreen.Instance;                           // 그려 줄 화면이 없으면 만든다
        Change(text, target, height);
    }

    public static void Clear() => Change("", null, 0f);

    static void Change(string text, Transform target, float height)
    {
        Text = text ?? "";
        Target = target;
        Height = height;
        Changed?.Invoke();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset()
    {
        Changed = null;
        Text = "";
        Target = null;
    }
}
