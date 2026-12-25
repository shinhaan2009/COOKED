using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 어느 씬에서나 대화창을 띄운다. 씬에 미리 놓을 것은 없다.
/// 코루틴에서 yield return Dialogue.Play(대사 파일)처럼 부르면 끝날 때까지 기다린다. 그동안 플레이어의 조작은 막힌다.
/// </summary>
public static class Dialogue
{
    /// <summary>대사 한 줄이 나오기 시작할 때. 말하는 인물의 표정과 동작을 맞추는 데 쓴다.</summary>
    public static event Action<DialogueLine> LineStarted;

    public static bool Playing => StoryScreen.Exists && StoryScreen.Instance.Box.Playing;

    /// <summary>대사 파일의 part번째 부분(0부터)을 보여 준다. 부분이 모자라면 마지막 부분을 쓴다.</summary>
    public static Coroutine Play(TextAsset file, int part = 0)
    {
        List<List<DialogueLine>> parts = file != null ? DialogueLine.Read(file) : new List<List<DialogueLine>>();
        if (parts.Count == 0) Debug.LogWarning("Dialogue: 보여 줄 대사가 없습니다. " + (file != null ? file.name : "(대사 파일을 정하지 않음)"), file);
        return Play(parts.Count == 0 ? new List<DialogueLine>() : parts[Mathf.Clamp(part, 0, parts.Count - 1)]);
    }

    public static Coroutine Play(IReadOnlyList<DialogueLine> lines) => StoryScreen.Instance.Box.Play(lines, 0f);

    /// <summary>한 줄만 보여 준다. seconds가 0이면 키를 누를 때까지, 아니면 그 시간 뒤에 넘어간다.</summary>
    public static Coroutine Say(string speaker, string words, float seconds = 0f, TomatoFace.Expression? mood = null) =>
        StoryScreen.Instance.Box.Play(new[] { new DialogueLine(speaker, words, mood) }, seconds);

    internal static void Started(DialogueLine line) => LineStarted?.Invoke(line);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear() => LineStarted = null;
}
