using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 화면 아래의 대화창. 글자가 차례로 나오고, E, Space, Enter, 왼쪽 클릭으로 넘긴다. 글자가 나오는 중에 누르면 한꺼번에 나온다.
/// 시간이 멈추면(일시정지) 함께 멈춘다. 다른 스크립트에서는 Dialogue를 부른다.
/// </summary>
public class DialogueBox : MonoBehaviour
{
    const float FadeTime = 0.16f, StayTime = 0.12f;          // 이어지는 대사 사이에서 창이 깜박이지 않게 잠시 남겨 둔다
    const string Hidden = "<color=#00000000>";

    CanvasGroup group;
    RectTransform panel;
    Text speaker, words;
    CanvasGroup next;
    float closedAt = -1f;
    int plays;                                               // 기다리는 것까지 센 대화의 수

    public bool Playing => plays > 0;
    /// <summary>방금 닫혔는가. 대화를 넘긴 키로 다시 말을 걸지 않게 한다.</summary>
    public bool JustClosed => Time.unscaledTime < closedAt + 0.25f;

    bool speaking;

    public void Build(StoryScreen screen)
    {
        var bottom = new Vector2(0.5f, 0f);
        Image back = StoryScreen.AddImage("Panel", transform, screen.DialogueBack, bottom, bottom, new Vector2(0f, 26f), new Vector2(1360f, 270f));
        panel = back.rectTransform;
        group = back.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;

        var topLeft = new Vector2(0f, 1f);
        speaker = screen.AddText("Speaker", panel, 40, screen.NameColor, TextAnchor.MiddleLeft, topLeft, topLeft, new Vector2(150f, -38f), new Vector2(1000f, 52f));
        words = screen.AddText("Words", panel, 34, screen.TextColor, TextAnchor.UpperLeft, topLeft, topLeft, new Vector2(150f, -98f), new Vector2(1010f, 132f));
        words.supportRichText = true;
        words.verticalOverflow = VerticalWrapMode.Truncate;
        words.resizeTextForBestFit = true;                   // 긴 대사는 글자를 줄여 창 안에 넣는다
        words.resizeTextMinSize = 20;
        words.resizeTextMaxSize = 34;

        var corner = new Vector2(1f, 0f);
        Image keyImage = StoryScreen.AddImage("Next", panel, screen.Key, corner, Vector2.one * 0.5f, new Vector2(-128f, 74f), new Vector2(52f, 52f));
        next = keyImage.gameObject.AddComponent<CanvasGroup>();
        next.alpha = 0f;
        screen.AddText("Letter", keyImage.transform, 27, screen.TextColor, TextAnchor.MiddleCenter, Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(0f, 1f), new Vector2(52f, 52f)).text = "E";
    }

    /// <summary>seconds가 0이면 키를 누를 때까지, 아니면 한 줄마다 그 시간만큼 보여 준다.</summary>
    public Coroutine Play(IReadOnlyList<DialogueLine> lines, float seconds)
    {
        plays++;
        PlayerControl.Lock(this);
        return StartCoroutine(Run(lines, seconds));
    }

    /// <summary>모든 대화를 바로 끝낸다.</summary>
    public void Close()
    {
        StopAllCoroutines();
        plays = 0;
        speaking = false;
        closedAt = -1f;
        group.alpha = 0f;
        PlayerControl.Unlock(this);
    }

    IEnumerator Run(IReadOnlyList<DialogueLine> lines, float seconds)
    {
        while (speaking) yield return null;                  // 앞의 대화가 끝나기를 기다린다
        speaking = true;
        foreach (DialogueLine line in lines)
        {
            yield return null;                               // 앞 줄을 넘긴 키가 이 줄까지 넘기지 않게
            speaker.text = Language.Of(line.Speaker);
            next.alpha = 0f;
            Dialogue.Started(line);

            float shown = 0f, age = 0f;
            while (shown < line.Words.Length)
            {
                shown += DialogueLine.LettersPerSecond * Time.deltaTime;
                age += Time.deltaTime;
                if (seconds <= 0f && Pressed()) shown = line.Words.Length;
                Reveal(line.Words, Mathf.Min((int)shown, line.Words.Length));
                yield return null;
            }

            float wait = 0f;
            while (seconds > 0f ? age < seconds : !Pressed())
            {
                age += Time.deltaTime;
                wait += Time.deltaTime;
                next.alpha = seconds > 0f ? 0f : Mathf.Clamp01(wait * 6f) * (0.75f + 0.25f * Mathf.Cos(wait * 4f));
                yield return null;
            }
        }
        speaking = false;
        plays--;
        closedAt = Time.unscaledTime;
        if (!Playing) PlayerControl.Unlock(this);
    }

    // 아직 안 나온 글자도 투명하게 자리를 차지해야 줄이 바뀌며 글자가 튀지 않는다
    void Reveal(string line, int letters) =>
        words.text = letters >= line.Length ? line : line.Substring(0, letters) + Hidden + line.Substring(letters) + "</color>";

    static bool Pressed()
    {
        if (Time.timeScale <= 0f || SceneTravel.Traveling) return false;
        Keyboard keys = Keyboard.current;
        return keys != null && (keys.eKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame || keys.enterKey.wasPressedThisFrame)
            || Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
    }

    void Update()
    {
        bool open = speaking || Time.unscaledTime < closedAt + StayTime;
        group.alpha = Mathf.MoveTowards(group.alpha, open ? 1f : 0f, Time.unscaledDeltaTime / FadeTime);
        panel.anchoredPosition = new Vector2(0f, Mathf.Lerp(6f, 26f, Mathf.SmoothStep(0f, 1f, group.alpha)));
    }
}
