using UnityEngine;

/// <summary>이야기 장면(컷신, 끝 화면)이 나오는 중인지 알린다.</summary>
public static class StoryScene
{
    public static bool Playing { get; internal set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear() => Playing = false;
}
