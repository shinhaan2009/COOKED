using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 의뢰의 화면: 일감이 있는 주민 위의 표시, 의뢰 카드, 셋 세기, 위쪽 검은 띠의 점수판, 맞힌 자리에 뜨는 점수, 결과.
/// 처음 부를 때 저절로 생기고 씬과 함께 사라진다.
/// </summary>
[DefaultExecutionOrder(100)]                                // 카메라가 움직인 뒤에 자리를 정한다
public class JobScreen : MonoBehaviour
{
    const int Order = 21;                                    // 전투 화면(20)보다 위, 대화창(30)보다 아래
    const float PopTime = 0.9f, MarkerRange = 22f, MarkerNear = 2.2f;
    static readonly Color Gold = new Color(0.93f, 0.72f, 0.30f), Silver = new Color(0.80f, 0.80f, 0.78f), Bronze = new Color(0.80f, 0.49f, 0.27f), Red = new Color(0.80f, 0.22f, 0.13f);
    static readonly Color Shade = new Color(0.06f, 0.035f, 0.02f, 0.86f);
    static readonly Vector2 Middle = Vector2.one * 0.5f;

    class Popup
    {
        public Text text;
        public Vector3 where;
        public float age;
    }

    static JobScreen instance;

    StoryScreen story;
    Canvas canvas;
    Camera view;
    Transform player;
    RectTransform status;
    CanvasGroup statusGroup;
    Text statusTitle, statusScore, statusTime, statusCombo, statusQuit;
    int shownScore = -1, shownCombo = -1, shownTime = -1;
    float scorePulse;
    readonly List<Popup> pops = new List<Popup>();
    readonly Dictionary<VillageJob, Text> markers = new Dictionary<VillageJob, Text>();

    /// <summary>마지막 물음의 답.</summary>
    public bool Yes { get; private set; }

    public static JobScreen Instance
    {
        get
        {
            if (instance == null) instance = new GameObject("Job screen").AddComponent<JobScreen>();
            return instance;
        }
    }

    void Awake()
    {
        story = StoryScreen.Instance;
        GrowthScreen.MakeCanvas(gameObject, Order);
        canvas = GetComponent<Canvas>();

        // 와이드 화면의 위쪽 검은 띠 안에 점수판을 넣는다
        var top = new Vector2(0.5f, 1f);
        status = StoryScreen.AddArea("Status", transform, top, top, Vector2.zero, new Vector2(900f, 130f));
        statusGroup = status.gameObject.AddComponent<CanvasGroup>();
        statusGroup.alpha = 0f;
        statusTitle = story.AddText("Title", status, 24, story.NameColor, TextAnchor.MiddleCenter, top, top, new Vector2(0f, -8f), new Vector2(700f, 32f));
        statusScore = story.AddText("Score", status, 62, story.TextColor, TextAnchor.MiddleCenter, top, top, new Vector2(0f, -40f), new Vector2(400f, 72f));
        statusTime = story.AddText("Time", status, 48, story.TextColor, TextAnchor.MiddleRight, top, new Vector2(1f, 1f), new Vector2(-170f, -46f), new Vector2(220f, 60f));
        statusCombo = story.AddText("Combo", status, 48, Gold, TextAnchor.MiddleLeft, top, new Vector2(0f, 1f), new Vector2(170f, -46f), new Vector2(220f, 60f));
        statusQuit = story.AddText("Quit", status, 20, story.TextColor, TextAnchor.MiddleLeft, top, new Vector2(0f, 1f), new Vector2(330f, -58f), new Vector2(260f, 30f));
        foreach (Text text in status.GetComponentsInChildren<Text>()) GrowthScreen.Outlined(text);
    }

    public void Watch(VillageJob job)
    {
        if (markers.ContainsKey(job)) return;
        Text mark = story.AddText("Work", transform, 40, Gold, TextAnchor.MiddleCenter, Vector2.zero, Middle, Vector2.zero, new Vector2(60f, 50f));
        mark.text = "$";
        GrowthScreen.Outlined(mark);
        mark.canvasRenderer.SetAlpha(0f);
        markers[job] = mark;
    }

    void LateUpdate()
    {
        if (view == null) view = Camera.main;
        if (view == null) return;
        if (player == null)
        {
            var movement = FindAnyObjectByType<TomatoMovement>();
            if (movement == null) return;
            player = movement.transform;
        }
        bool film = WesternFilm.Now != null && WesternFilm.Now.Rolling;
        foreach ((VillageJob job, Text mark) in markers)
        {
            bool shown = job != null && job.Offering && job.Giver != null && !film && !PlayerControl.Locked;
            float distance = shown ? Vector3.Distance(job.Giver.position, player.position) : 0f;
            shown = shown && distance < MarkerRange && distance > MarkerNear;
            if (shown) shown = Place(mark.rectTransform, job.Giver.position + Vector3.up * (1.65f + 0.05f * Mathf.Sin(Time.time * 3f)));
            mark.canvasRenderer.SetAlpha(shown ? 1f : 0f);
        }

        for (int i = pops.Count - 1; i >= 0; i--)
        {
            Popup pop = pops[i];
            pop.age += Time.deltaTime / PopTime;
            if (pop.age >= 1f)
            {
                Destroy(pop.text.gameObject);
                pops.RemoveAt(i);
                continue;
            }
            bool seen = Place(pop.text.rectTransform, pop.where + Vector3.up * (0.2f + 0.5f * pop.age));
            pop.text.canvasRenderer.SetAlpha(seen ? Mathf.InverseLerp(1f, 0.6f, pop.age) : 0f);
            pop.text.rectTransform.localScale = Vector3.one * (1f + 0.7f * Mathf.Exp(-pop.age * 14f));
        }

        scorePulse = Mathf.MoveTowards(scorePulse, 0f, Time.deltaTime / 0.18f);
        statusScore.rectTransform.localScale = Vector3.one * (1f + 0.18f * scorePulse);
    }

    bool Place(RectTransform label, Vector3 where)
    {
        Vector3 spot = view.WorldToScreenPoint(where);
        label.anchoredPosition = new Vector2(spot.x, spot.y) / canvas.scaleFactor;
        return spot.z > 0f;
    }

    /// <summary>세계의 한 자리에 글을 잠깐 띄운다.</summary>
    public void Pop(Vector3 where, string words, bool bad = false)
    {
        Text text = story.AddText("Pop", transform, 40, bad ? Red : Gold, TextAnchor.MiddleCenter, Vector2.zero, Middle, Vector2.zero, new Vector2(900f, 50f));
        text.text = words;
        GrowthScreen.Outlined(text);
        pops.Add(new Popup { text = text, where = where });
    }

    // ---- 점수판 ----
    public void ShowStatus(string title)
    {
        statusTitle.text = title;
        statusQuit.text = Language.Of("Q: give up");
        shownScore = shownCombo = shownTime = -1;
        statusGroup.alpha = 1f;
    }

    public void HideStatus() => statusGroup.alpha = 0f;

    public void SetStatus(int score, int combo, float seconds)
    {
        if (score != shownScore)
        {
            if (score > shownScore && shownScore >= 0) scorePulse = 1f;
            statusScore.text = (shownScore = score).ToString();
        }
        if (combo != shownCombo) statusCombo.text = (shownCombo = combo) > 1 ? "x" + combo : "";
        int whole = seconds < 0f ? -2 : Mathf.CeilToInt(seconds);
        if (whole == shownTime) return;
        shownTime = whole;
        statusTime.text = whole < 0 ? "" : $"{whole / 60}:{whole % 60:00}";
        statusTime.color = whole >= 0 && whole <= 5 ? Red : story.TextColor;
    }

    // ---- 카드 ----
    /// <summary>카드를 띄우고 E(예)나 Q(아니요)를 기다린다. 답은 Yes에 남는다.</summary>
    public IEnumerator Ask(string title, string words, string facts, string yes, string no)
    {
        CanvasGroup card = Card(360f);
        Line(card.transform, title, 52, story.NameColor, -34f, 64f);
        Line(card.transform, words, 32, story.TextColor, -116f, 90f);
        Line(card.transform, facts, 27, Gold, -214f, 36f);
        Choices(card.transform, yes, no);
        yield return Wait(card, no != null);
    }

    /// <summary>알리기만 하고 E를 기다린다.</summary>
    public IEnumerator Tell(string title, string words)
    {
        yield return Ask(title, words, "", "OK", null);
        Yes = false;
    }

    public IEnumerator Result(VillageJob.Rank rank, int score, int best, bool record, string next)
    {
        JobSounds.Play(rank == VillageJob.Rank.None ? JobSounds.Kind.Lose : JobSounds.Kind.Win);
        CanvasGroup card = Card(420f);
        (string name, Color color) = rank switch
        {
            VillageJob.Rank.Gold => ("GOLD", Gold),
            VillageJob.Rank.Silver => ("SILVER", Silver),
            VillageJob.Rank.Bronze => ("BRONZE", Bronze),
            _ => ("NO MEDAL", story.TextColor),
        };
        Text medal = Line(card.transform, Language.Of(name), 66, color, -30f, 80f);
        Text points = Line(card.transform, "0", 78, story.TextColor, -112f, 90f);
        Line(card.transform, record ? Language.Of("New record!") : string.Format(Language.Of("Best {0}"), best), 30, record ? Gold : story.TextColor, -206f, 40f);
        Line(card.transform, next, 27, story.TextColor, -254f, 36f);
        Choices(card.transform, "One more time", "Done");
        medal.canvasRenderer.SetAlpha(0f);
        card.alpha = 1f;
        // 점수가 차오른 뒤에 등급이 찍힌다
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.7f)
        {
            points.text = Mathf.RoundToInt(score * (1f - (1f - t) * (1f - t))).ToString();
            yield return null;
        }
        points.text = score.ToString();
        medal.canvasRenderer.SetAlpha(1f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.2f)
        {
            medal.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.8f, 1f, t * t);
            yield return null;
        }
        medal.rectTransform.localScale = Vector3.one;
        yield return Wait(card, true);
    }

    public IEnumerator Countdown()
    {
        Text count = story.AddText("Count", transform, 170, story.TextColor, TextAnchor.MiddleCenter, Middle, Middle, new Vector2(0f, 60f), new Vector2(900f, 220f));
        GrowthScreen.Outlined(count);
        foreach (string word in new[] { "3", "2", "1", Language.Of("DRAW!") })
        {
            count.text = word;
            JobSounds.Play(word.Length == 1 ? JobSounds.Kind.Tick : JobSounds.Kind.Go);
            float length = word.Length == 1 ? 0.6f : 0.35f;
            for (float t = 0f; t < length; t += Time.deltaTime)
            {
                count.rectTransform.localScale = Vector3.one * (1f + 0.5f * Mathf.Exp(-t * 12f));
                yield return null;
            }
        }
        Destroy(count.gameObject);
    }

    CanvasGroup Card(float height)
    {
        Image back = StoryScreen.AddImage("Card", transform, null, Middle, Middle, Vector2.zero, new Vector2(980f, height));
        back.color = Shade;
        // 위아래의 가는 줄
        foreach (float edge in new[] { 0f, 1f })
        {
            Image line = StoryScreen.AddImage("Line", back.transform, null, new Vector2(0.5f, edge), new Vector2(0.5f, edge), Vector2.zero, new Vector2(980f, 4f));
            line.color = story.NameColor;
        }
        var group = back.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        return group;
    }

    Text Line(Transform card, string words, int size, Color color, float y, float height)
    {
        var top = new Vector2(0.5f, 1f);
        Text text = story.AddText("Line", card, size, color, TextAnchor.MiddleCenter, top, top, new Vector2(0f, y), new Vector2(900f, height));
        text.text = words;
        return text;
    }

    void Choices(Transform card, string yes, string no)
    {
        if (no == null) Choice(card, "E", yes, 0f);
        else
        {
            Choice(card, "E", yes, -210f);
            Choice(card, "Q", no, 210f);
        }
    }

    void Choice(Transform card, string key, string words, float x)
    {
        var bottom = new Vector2(0.5f, 0f);
        RectTransform place = StoryScreen.AddArea("Choice", card, bottom, bottom, new Vector2(x, 26f), new Vector2(380f, 56f));
        Text text = story.AddText("Words", place, 32, story.TextColor, TextAnchor.MiddleLeft, Middle, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(400f, 56f));
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.text = Language.Of(words);
        float wide = 66f + text.preferredWidth;
        text.rectTransform.anchoredPosition = new Vector2(66f - wide * 0.5f, 0f);
        Image cap = StoryScreen.AddImage("Key", place, story.Key, Middle, new Vector2(0f, 0.5f), new Vector2(-wide * 0.5f, 0f), new Vector2(54f, 54f));
        story.AddText("Letter", cap.transform, 28, story.TextColor, TextAnchor.MiddleCenter, Middle, Middle, Vector2.zero, new Vector2(54f, 54f)).text = key;
    }

    IEnumerator Wait(CanvasGroup card, bool mayRefuse)
    {
        Yes = false;
        for (float age = 0f; ; age += Time.deltaTime)
        {
            card.alpha = Mathf.Max(card.alpha, Mathf.Clamp01(age / 0.2f));
            Keyboard keys = Keyboard.current;
            if (age > 0.3f && Time.timeScale > 0f && keys != null)          // 대화를 넘기던 E가 바로 답이 되지 않게
            {
                if (keys.eKey.wasPressedThisFrame)
                {
                    Yes = true;
                    break;
                }
                if (mayRefuse && keys.qKey.wasPressedThisFrame) break;
            }
            yield return null;
        }
        Destroy(card.gameObject);
        yield return null;                                  // 같은 키가 다음 화면까지 이어지지 않게
    }
}
