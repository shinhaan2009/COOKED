using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 데모의 끝. 이 물체의 상자(Trigger)에 들어가면, 곧 레스토랑의 정문을 나서면 마지막 대사와 끝 화면이 나오고 시작 메뉴로 돌아간다.
/// </summary>
[RequireComponent(typeof(BoxCollider), typeof(StoryCamera))]
public class DemoEnding : MonoBehaviour
{
    [Tooltip("정문을 나선 뒤의 대사")]
    [SerializeField] TextAsset lines;

    [Header("끝 화면의 글")]
    [SerializeField] string title = "COOKED!!";
    [SerializeField] string message = "End of the demo";
    [SerializeField] string thanks = "Thank you for playing";
    [SerializeField] string prompt = "Press any key";

    [Tooltip("끝난 뒤 열 씬의 이름")]
    [SerializeField] string nextScene = "MainMenu";

    [SerializeField] StoryShot faceShot, lastShot;

    const float FaceTime = 1.2f, LastTime = 2.6f, FadeTime = 1.6f, TextTime = 0.9f, PromptDelay = 1.2f;

    StoryCamera view;
    TomatoFace face;
    bool started;

    void Awake() => view = GetComponent<StoryCamera>();

    void OnTriggerEnter(Collider other)
    {
        var player = other.GetComponentInParent<PlayerHealth>();
        if (started || player == null || player.IsDead) return;
        started = true;
        StartCoroutine(Play(player));
    }

    void OnLine(DialogueLine line)
    {
        if (line.Mood.HasValue) face.Resting = line.Mood.Value;
    }

    void OnDestroy()
    {
        Dialogue.LineStarted -= OnLine;
        if (!started) return;
        StoryScene.Playing = false;
        PlayerControl.Unlock(this);
    }

    IEnumerator Play(PlayerHealth player)
    {
        StoryScene.Playing = true;
        PlayerControl.Lock(this);
        Enemy.Unaware = true;
        Objectives.Clear();
        var before = FindAnyObjectByType<BrotherScene>();
        if (before != null) before.Finish();

        // 숨을 돌리는 토마톨리오
        faceShot.transform.position += Flat(player.transform.position - transform.position);
        player.GetComponent<TomatoMovement>().Face(0f);
        face = player.GetComponentInChildren<TomatoFace>();
        face.Resting = TomatoFace.Expression.Sad;
        view.Begin();
        view.Cut(faceShot);
        yield return new WaitForSeconds(FaceTime);
        Dialogue.LineStarted += OnLine;
        yield return Dialogue.Play(lines);
        Dialogue.LineStarted -= OnLine;

        // 멀어지며 어두워진다
        view.Cut(lastShot);
        yield return new WaitForSeconds(LastTime);
        yield return ShowCard();
        SceneTravel.Go(Application.isEditor || Application.CanStreamedLevelBeLoaded(nextScene) ? nextScene : gameObject.scene.name);
    }

    IEnumerator ShowCard()
    {
        var canvas = new GameObject("Ending card", typeof(Canvas), typeof(CanvasScaler)).GetComponent<Canvas>();
        canvas.transform.SetParent(transform, false);
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 55;                            // 대화창(30)보다 위, 일시정지(90)보다 아래
        var scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        Image dark = StoryScreen.AddImage("Dark", canvas.transform, null, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
        dark.rectTransform.anchorMax = Vector2.one;
        Text name = AddText(canvas, title, 170, 90f, new Color(0.86f, 0.22f, 0.13f));
        Text end = AddText(canvas, message, 56, -50f, StoryScreen.Instance.TextColor);
        Text thank = AddText(canvas, thanks, 36, -130f, StoryScreen.Instance.TextColor);
        Text press = AddText(canvas, prompt, 30, -330f, StoryScreen.Instance.NameColor);

        yield return Fade(FadeTime, t => dark.color = new Color(0.035f, 0.02f, 0.015f, t));
        yield return Fade(TextTime, t => name.canvasRenderer.SetAlpha(t));
        yield return Fade(TextTime, t => { end.canvasRenderer.SetAlpha(t); thank.canvasRenderer.SetAlpha(t); });
        yield return new WaitForSeconds(PromptDelay);
        for (float age = 0f; !Pressed(); age += Time.deltaTime)
        {
            press.canvasRenderer.SetAlpha(0.6f - 0.4f * Mathf.Cos(age * 2.5f));
            yield return null;
        }
    }

    static Text AddText(Canvas canvas, string words, int size, float height, Color color)
    {
        Vector2 middle = Vector2.one * 0.5f;
        Text text = StoryScreen.Instance.AddText(words, canvas.transform, size, color, TextAnchor.MiddleCenter, middle, middle, new Vector2(0f, height), new Vector2(1600f, size * 1.5f));
        text.text = Language.Of(words);
        text.canvasRenderer.SetAlpha(0f);
        return text;
    }

    static IEnumerator Fade(float seconds, System.Action<float> paint)
    {
        for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
        {
            paint(Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        paint(1f);
    }

    // Esc는 일시정지에 쓰므로 뺀다
    static bool Pressed()
    {
        if (Time.timeScale <= 0f) return false;
        Keyboard keys = Keyboard.current;
        return keys != null && keys.anyKey.wasPressedThisFrame && !keys.escapeKey.wasPressedThisFrame
            || Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
    }

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
}
