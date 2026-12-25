using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 대화창, 목표, E 키 안내, 검은 막을 그리는 화면. 처음 필요할 때 Resources/StoryScreen 프리팹에서 저절로 생기고 씬이 바뀌어도 남는다.
/// 글꼴, 그림, 색은 그 프리팹에서 고친다.
/// </summary>
public class StoryScreen : MonoBehaviour
{
    [SerializeField] Font font;
    [SerializeField] Sprite dialogueBack, objectiveBack, key, marker, arrow;
    [SerializeField] Color textColor = new Color(0.92f, 0.87f, 0.78f);
    [SerializeField] Color nameColor = new Color(0.93f, 0.66f, 0.30f);

    static StoryScreen instance;
    static bool quitting;

    public static bool Exists => instance != null;

    public static StoryScreen Instance
    {
        get
        {
            if (instance == null && !quitting) instance = Instantiate(Resources.Load<StoryScreen>("StoryScreen"));
            return instance;
        }
    }

    public DialogueBox Box { get; private set; }
    public Curtain Curtain { get; private set; }

    public Sprite DialogueBack => dialogueBack;
    public Sprite ObjectiveBack => objectiveBack;
    public Sprite Key => key;
    public Sprite Marker => marker;
    public Sprite Arrow => arrow;
    public Color TextColor => textColor;
    public Color NameColor => nameColor;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear()
    {
        instance = null;
        quitting = false;
        Application.quitting -= Quit;
        Application.quitting += Quit;
    }

    static void Quit() => quitting = true;

    void Awake()
    {
        instance = this;
        name = "Story screen";
        DontDestroyOnLoad(gameObject);
        AddLayer<ObjectiveView>("Objective", 5).Build(this);
        AddLayer<PromptView>("Prompt", 6).Build(this);
        Box = AddLayer<DialogueBox>("Dialogue", 30);
        Box.Build(this);
        Curtain = AddLayer<Curtain>("Curtain", 100);
        Curtain.Build();
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy() => SceneManager.sceneLoaded -= OnSceneLoaded;

    // 다시 시작하거나 다른 씬으로 가면 앞 씬의 대화와 목표를 치운다. 새 씬의 Start보다 먼저 불린다
    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        Box.Close();
        Objectives.Clear();
        if (!SceneTravel.Traveling) Curtain.Open();
    }

    T AddLayer<T>(string label, int order) where T : MonoBehaviour
    {
        var layer = new GameObject(label, typeof(Canvas), typeof(CanvasScaler));
        layer.transform.SetParent(transform, false);
        var canvas = layer.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = order;
        var scaler = layer.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        return layer.AddComponent<T>();
    }

    /// <summary>빈 자리. anchor는 부모의 어느 점에, pivot은 자신의 어느 점을 맞출지 정한다.</summary>
    public static RectTransform AddArea(string label, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        var rect = new GameObject(label, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    public static Image AddImage(string label, Transform parent, Sprite sprite, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        var image = AddArea(label, parent, anchor, pivot, position, size).gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        return image;
    }

    public Text AddText(string label, Transform parent, int size, Color color, TextAnchor align, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 area)
    {
        var text = AddArea(label, parent, anchor, pivot, position, area).gameObject.AddComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.color = color;
        text.alignment = align;
        text.supportRichText = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }
}
