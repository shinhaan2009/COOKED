using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 성장의 화면: 스탯 바 아래의 레벨과 돈, 얻은 것이 떠오르는 글, 레벨이 올랐을 때 특성 셋 가운데 하나를 고르는 카드.
/// 고르는 동안에는 시간이 멈춘다. PlayerGrowth가 만든다.
/// </summary>
public class GrowthScreen : MonoBehaviour
{
    const int Order = 40;                                    // 대화창(30)보다 위, 끝 화면(55)보다 아래
    const float CardWidth = 400f, CardHeight = 300f, CardGap = 40f;
    const float NoteTime = 2.2f, NoteRise = 60f;
    static readonly Color Gold = new Color(0.93f, 0.72f, 0.30f), Shade = new Color(0.06f, 0.035f, 0.02f, 0.82f), Paper = new Color(0.90f, 0.82f, 0.66f), Ink = new Color(0.17f, 0.10f, 0.06f);

    static readonly Dictionary<Growth.Perk, (string name, string effect)> Words = new Dictionary<Growth.Perk, (string, string)>
    {
        { Growth.Perk.Skin, ("Thicker skin", "Max freshness +25") },
        { Growth.Perk.Sugar, ("Riper flesh", "Sweetness +12, harder shots") },
        { Growth.Perk.Hands, ("Quick hands", "Shoot 18% faster") },
        { Growth.Perk.Roots, ("Strong legs", "Run 8% faster") },
        { Growth.Perk.Price, ("Fine produce", "Earn 25% more money") },
    };

    class Note
    {
        public Text text;
        public float age;
    }

    /// <summary>특성을 고르는 중인가.</summary>
    public static bool Choosing { get; private set; }

    PlayerHudRow row;
    Text money;
    PlayerHealth life;
    readonly List<Note> notes = new List<Note>();

    void Start()
    {
        MakeCanvas(gameObject, Order);
        life = FindAnyObjectByType<PlayerHealth>();
        var hud = FindAnyObjectByType<PlayerHud>();
        if (hud != null)
        {
            row = hud.AddLine(1);
            foreach (Text text in row.GetComponentsInChildren<Text>()) Outlined(text);      // 이 줄은 바탕의 붓 자국을 벗어난다
            money = StoryScreen.Instance.AddText("Money", hud.Panel, 30, Gold, TextAnchor.MiddleCenter, new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(90f, -182f), new Vector2(200f, 36f));
            Outlined(money);
        }
        Growth.Changed += Draw;
        Growth.Earned += OnEarned;
        Draw();
        if (row != null) row.Show(LevelName, Growth.Xp, Growth.XpToNext, Gold, true);
        StartCoroutine(OfferPerks());
    }

    void OnDestroy()
    {
        Growth.Changed -= Draw;
        Growth.Earned -= OnEarned;
        if (Choosing) Time.timeScale = 1f;
        Choosing = false;
    }

    static string LevelName => string.Format(Language.Of("Level {0}"), Growth.Level);

    void Draw()
    {
        if (row != null) row.Show(LevelName, Growth.Xp, Growth.XpToNext, Gold, false);
        if (money != null) money.text = "$" + Growth.Money;
    }

    // ---- 얻은 것 ----
    void OnEarned(int xp, int cash)
    {
        if (cash > 0) AddNote($"+${cash}", Gold);
        if (xp > 0) AddNote(string.Format(Language.Of("+{0} XP"), xp), StoryScreen.Instance.TextColor);
    }

    void AddNote(string words, Color color)
    {
        foreach (Note other in notes) other.text.rectTransform.anchoredPosition += Vector2.up * 46f;
        Text text = StoryScreen.Instance.AddText("Note", transform, 38, color, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.one * 0.5f, new Vector2(0f, 120f), new Vector2(600f, 50f));
        Outlined(text);
        notes.Add(new Note { text = text });
    }

    void Update()
    {
        for (int i = notes.Count - 1; i >= 0; i--)
        {
            Note note = notes[i];
            note.age += Time.unscaledDeltaTime / NoteTime;
            if (note.age >= 1f)
            {
                Destroy(note.text.gameObject);
                notes.RemoveAt(i);
                continue;
            }
            note.text.rectTransform.anchoredPosition += Vector2.up * (NoteRise * Time.unscaledDeltaTime * (1f - note.age));
            note.text.canvasRenderer.SetAlpha(Mathf.Clamp01(note.age * 10f) * Mathf.InverseLerp(1f, 0.6f, note.age));
        }
    }

    // ---- 특성 고르기 ----
    IEnumerator OfferPerks()
    {
        while (true)
        {
            // 대화, 연출, 의뢰, 일시정지 중에는 기다린다. 의뢰는 결과를 본 뒤에 고른다
            bool free = Growth.Choices > 0 && !PlayerControl.Locked && VillageJob.Current == null && Time.timeScale > 0f
                && !SceneTravel.Traveling && !StoryScene.Playing && (life == null || !life.IsDead);
            if (free) yield return Offer();
            else yield return null;
        }
    }

    IEnumerator Offer()
    {
        Choosing = true;
        float usual = Time.timeScale;
        Time.timeScale = 0f;
        PlayerControl.Lock(this);

        var perks = new List<Growth.Perk>(Words.Keys);
        while (perks.Count > 3) perks.RemoveAt(Random.Range(0, perks.Count));

        StoryScreen story = StoryScreen.Instance;
        Vector2 middle = Vector2.one * 0.5f;
        Image back = StoryScreen.AddImage("Perks", transform, null, Vector2.zero, middle, Vector2.zero, Vector2.zero);
        back.color = Shade;
        back.rectTransform.anchorMax = Vector2.one;
        var group = back.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        story.AddText("Title", back.transform, 84, story.NameColor, TextAnchor.MiddleCenter, middle, middle, new Vector2(0f, 300f), new Vector2(1400f, 110f)).text = LevelName;
        story.AddText("Lead", back.transform, 34, story.TextColor, TextAnchor.MiddleCenter, middle, middle, new Vector2(0f, 222f), new Vector2(1400f, 50f)).text = Language.Of("Choose how you ripen");

        var cards = new RectTransform[perks.Count];
        for (int i = 0; i < perks.Count; i++)
        {
            float x = (i - (perks.Count - 1) * 0.5f) * (CardWidth + CardGap);
            Image card = StoryScreen.AddImage("Card", back.transform, null, middle, middle, new Vector2(x, 0f), new Vector2(CardWidth, CardHeight));
            card.color = Paper;
            cards[i] = card.rectTransform;
            var top = new Vector2(0.5f, 1f);
            story.AddText("Number", card.transform, 60, new Color(0.62f, 0.16f, 0.09f), TextAnchor.MiddleCenter, top, top, new Vector2(0f, -22f), new Vector2(CardWidth, 70f)).text = (i + 1).ToString();
            story.AddText("Name", card.transform, 42, Ink, TextAnchor.MiddleCenter, top, top, new Vector2(0f, -104f), new Vector2(CardWidth - 30f, 56f)).text = Language.Of(Words[perks[i]].name);
            story.AddText("Effect", card.transform, 28, Ink, TextAnchor.UpperCenter, top, top, new Vector2(0f, -172f), new Vector2(CardWidth - 50f, 80f)).text = Language.Of(Words[perks[i]].effect);
            int owned = Growth.Count(perks[i]);
            if (owned > 0) story.AddText("Owned", card.transform, 24, new Color(Ink.r, Ink.g, Ink.b, 0.65f), TextAnchor.MiddleCenter, top, top, new Vector2(0f, -252f), new Vector2(CardWidth, 32f)).text = string.Format(Language.Of("Owned: {0}"), owned);
        }
        story.AddText("Keys", back.transform, 28, story.TextColor, TextAnchor.MiddleCenter, middle, middle, new Vector2(0f, -220f), new Vector2(1400f, 44f)).text = Language.Of("Press 1, 2 or 3, or click a card");

        int picked = -1;
        for (float age = 0f; picked < 0; age += Time.unscaledDeltaTime)
        {
            group.alpha = Mathf.Clamp01(age / 0.25f);
            if (age > 0.4f && !PauseMenu.Paused) picked = ReadPick(cards);       // 쏘던 손이 바로 고르지 않게
            yield return null;
        }

        Growth.Choose(perks[picked]);
        for (float age = 0f; age < 0.35f; age += Time.unscaledDeltaTime)
        {
            cards[picked].localScale = Vector3.one * (1f + 0.12f * Mathf.Sin(age / 0.35f * Mathf.PI));
            group.alpha = Mathf.InverseLerp(0.35f, 0.18f, age);
            yield return null;
        }
        Destroy(back.gameObject);
        PlayerControl.Unlock(this);
        Time.timeScale = usual;
        Choosing = false;
    }

    static int ReadPick(RectTransform[] cards)
    {
        Keyboard keys = Keyboard.current;
        if (keys != null)
        {
            if (keys.digit1Key.wasPressedThisFrame || keys.numpad1Key.wasPressedThisFrame) return 0;
            if (keys.digit2Key.wasPressedThisFrame || keys.numpad2Key.wasPressedThisFrame) return 1;
            if (keys.digit3Key.wasPressedThisFrame || keys.numpad3Key.wasPressedThisFrame) return 2;
        }
        Mouse mouse = Mouse.current;
        if (mouse == null) return -1;
        for (int i = 0; i < cards.Length; i++)
        {
            bool over = RectTransformUtility.RectangleContainsScreenPoint(cards[i], mouse.position.ReadValue());
            cards[i].localScale = Vector3.one * (over ? 1.05f : 1f);
            if (over && mouse.leftButton.wasPressedThisFrame) return i;
        }
        return -1;
    }

    // ---- 화면 만들기 (JobScreen도 쓴다) ----
    public static void MakeCanvas(GameObject screen, int order)
    {
        var canvas = screen.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = order;
        var scaler = screen.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
    }

    public static void Outlined(Text text)
    {
        var outline = text.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.05f, 0.03f, 0.02f, 0.95f);
        outline.effectDistance = new Vector2(2f, -2f);
    }
}
