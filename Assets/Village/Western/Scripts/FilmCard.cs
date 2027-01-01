using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 화면을 멈추고 물감으로 칠한 듯한 두 색 그림으로 바꾼 뒤 인물의 이름을 크게 쓴다.
/// 멈추는 것은 화면을 찍은 사진이고 게임의 시간은 흐르므로, 일시정지와 섞여도 괜찮다.
/// </summary>
public class FilmCard : MonoBehaviour
{
    [System.Serializable]
    struct Ink { public Color dark, middle, light; }

    [SerializeField] Material paint;

    [Tooltip("카드마다 차례로 쓰는 색: 어두운 곳, 중간, 밝은 곳")]
    [SerializeField] Ink[] inks = new Ink[0];

    [SerializeField] AudioClip sound;
    [SerializeField, Range(0f, 1f)] float volume = 0.7f;

    const int Order = 60;                                    // 대화창(30)과 끝 화면(55)보다 위, 일시정지(90)보다 아래
    const float PaintTime = 0.28f, SlamTime = 0.13f, LeaveTime = 0.12f;
    static readonly int Amount = Shader.PropertyToID("_Amount"), Seed = Shader.PropertyToID("_Seed"), Aspect = Shader.PropertyToID("_Aspect"),
        Dark = Shader.PropertyToID("_Dark"), Middle = Shader.PropertyToID("_Middle"), Light = Shader.PropertyToID("_Light");

    CanvasGroup group;
    RawImage picture;
    Text title;
    readonly List<Outline> edges = new List<Outline>();
    AudioSource voice;
    Texture2D photo;
    int count;

    public bool Showing { get; private set; }

    void Awake()
    {
        var screen = new GameObject("Film card", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        screen.transform.SetParent(transform, false);
        var canvas = screen.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = Order;
        var scaler = screen.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        group = screen.GetComponent<CanvasGroup>();
        group.alpha = 0f;

        picture = new GameObject("Picture", typeof(RawImage)).GetComponent<RawImage>();
        picture.raycastTarget = false;
        picture.material = paint = new Material(paint);
        RectTransform rect = picture.rectTransform;
        rect.SetParent(screen.transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;

        var corner = new Vector2(0.5f, 0f);
        title = StoryScreen.Instance.AddText("Name", screen.transform, 118, Color.white, TextAnchor.LowerCenter, corner, corner, new Vector2(0f, 168f), new Vector2(1700f, 150f));
        title.resizeTextForBestFit = true;
        title.resizeTextMinSize = 60;
        title.resizeTextMaxSize = 118;
        title.verticalOverflow = VerticalWrapMode.Truncate;
        // 그림 위에서도 읽히도록 포스터처럼 굵은 테두리를 두른다
        foreach (float width in new[] { 3f, 5f })
        {
            var edge = title.gameObject.AddComponent<Outline>();
            edge.effectDistance = new Vector2(width, width);
            edge.useGraphicAlpha = true;
            edges.Add(edge);
        }
        screen.SetActive(false);

        voice = gameObject.AddComponent<AudioSource>();
        voice.playOnAwake = false;
    }

    void OnDestroy()
    {
        Destroy(paint);
        if (photo != null) Destroy(photo);
    }

    /// <summary>지금 화면을 멈춰 카드로 만들고 seconds 동안 보여 준다. silent이면 카드의 소리를 내지 않는다.</summary>
    public IEnumerator Show(string words, float seconds, bool silent = false)
    {
        if (Showing) yield break;
        Showing = true;
        yield return new WaitForEndOfFrame();
        if (photo != null) Destroy(photo);
        photo = ScreenCapture.CaptureScreenshotAsTexture();
        picture.texture = photo;
        Ink ink = inks[count++ % inks.Length];
        paint.SetColor(Dark, ink.dark);
        paint.SetColor(Middle, ink.middle);
        paint.SetColor(Light, ink.light);
        paint.SetFloat(Seed, Random.value);
        paint.SetFloat(Aspect, (float)Screen.width / Screen.height);
        title.text = Language.Of(words);
        title.color = ink.light;
        foreach (Outline edge in edges) edge.effectColor = ink.dark;
        group.gameObject.SetActive(true);
        group.alpha = 1f;
        if (!silent && sound != null) voice.PlayOneShot(sound, volume);

        for (float age = 0f; age < seconds; age += Time.deltaTime)
        {
            paint.SetFloat(Amount, Mathf.Clamp01(age / PaintTime));
            float slam = Mathf.Clamp01((age - 0.1f) / SlamTime);
            title.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.5f, 1f + 0.015f * age, slam * slam);
            title.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-5f, 1.6f, slam));
            title.enabled = age > 0.1f;
            group.alpha = Mathf.Clamp01((seconds - age) / LeaveTime);
            yield return null;
        }
        Hide();
    }

    /// <summary>카드를 바로 치운다. 보여 주던 코루틴을 멈춘 뒤에도 부를 수 있다.</summary>
    public void Hide()
    {
        Showing = false;
        group.alpha = 0f;
        group.gameObject.SetActive(false);
    }
}
