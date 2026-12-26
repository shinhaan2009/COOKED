using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 전투 화면 효과: 맞았을 때 가장자리가 붉어지고, 적을 물리치면 오른 스탯이 떠오르고, 쓰러지면 다시 시작 안내가 나온다.
/// </summary>
public class CombatScreen : MonoBehaviour
{
    [SerializeField] Font font;
    [SerializeField] Color sweetnessColor = new Color(0.98f, 0.45f, 0.33f);
    [SerializeField] Color freshnessColor = new Color(0.66f, 0.84f, 0.48f);

    const float HurtTime = 0.7f, GainTime = 1.9f, GainRise = 70f, DeathDelay = 0.7f, DeathFade = 0.6f;
    static readonly Color Bone = new Color(0.96f, 0.92f, 0.82f);

    class Gain
    {
        public Text text;
        public float age;
        public Vector2 start;
    }

    PlayerHealth life;
    PlayerCombat combat;
    Image hurt;
    Texture2D edge;
    CanvasGroup death;
    Text retry;
    readonly List<Gain> gains = new List<Gain>();
    float hurtLeft, sinceDeath = -1f;

    void Awake()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;                           // 스탯 바보다 위
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        hurt = AddImage("Hurt", transform, Color.clear);
        edge = MakeEdge();
        hurt.sprite = Sprite.Create(edge, new Rect(0f, 0f, edge.width, edge.height), Vector2.one * 0.5f);

        death = AddImage("Death", transform, new Color(0.07f, 0.03f, 0.02f, 0.72f)).gameObject.AddComponent<CanvasGroup>();
        death.alpha = 0f;
        AddText("Title", death.transform, "YOU'RE COOKED!!", 120, new Vector2(0f, 60f), Bone);
        retry = AddText("Retry", death.transform, "Press R to try again", 44, new Vector2(0f, -60f), Bone);
    }

    void Start()
    {
        life = FindAnyObjectByType<PlayerHealth>();
        combat = FindAnyObjectByType<PlayerCombat>();
        if (life != null)
        {
            life.Hurt += OnHurt;
            life.Died += OnDied;
        }
        if (combat != null) combat.Gained += OnGained;
    }

    void OnDestroy()
    {
        if (life != null)
        {
            life.Hurt -= OnHurt;
            life.Died -= OnDied;
        }
        if (combat != null) combat.Gained -= OnGained;
        Destroy(hurt.sprite);
        Destroy(edge);
    }

    void OnHurt(float damage) => hurtLeft = 1f;

    void OnDied() => sinceDeath = 0f;

    void OnGained(string stat, float amount)
    {
        bool sweet = stat == PlayerStats.Sweetness;
        // 함께 오른 스탯은 위아래로 나란히 띄운다
        var start = new Vector2(0f, 170f - 56f * gains.FindAll(g => g.age < 0.3f).Count);
        gains.Add(new Gain { text = AddText("Gain", transform, $"+{Mathf.RoundToInt(amount)} {Language.Of(stat)}", 46, start, sweet ? sweetnessColor : freshnessColor), start = start });
    }

    void Update()
    {
        hurtLeft = Mathf.MoveTowards(hurtLeft, 0f, Time.deltaTime / HurtTime);
        hurt.color = new Color(0.72f, 0.06f, 0.03f, hurtLeft * 0.85f);

        for (int i = gains.Count - 1; i >= 0; i--)
        {
            Gain gain = gains[i];
            gain.age += Time.deltaTime;
            float t = gain.age / GainTime;
            if (t >= 1f)
            {
                Destroy(gain.text.gameObject);
                gains.RemoveAt(i);
                continue;
            }
            gain.text.rectTransform.anchoredPosition = gain.start + Vector2.up * (GainRise * (1f - (1f - t) * (1f - t)));
            gain.text.canvasRenderer.SetAlpha(Mathf.Clamp01(t * 8f) * Mathf.InverseLerp(1f, 0.65f, t));
        }

        if (sinceDeath < 0f) return;
        sinceDeath += Time.unscaledDeltaTime;
        death.alpha = Mathf.Clamp01((sinceDeath - DeathDelay) / DeathFade);
        retry.enabled = life.CanRestart;
    }

    // 가운데는 투명하고 가장자리로 갈수록 진해지는 그림
    static Texture2D MakeEdge()
    {
        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                float alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.3f, Mathf.Sqrt(u * u + v * v)));
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    static Image AddImage(string label, Transform parent, Color color)
    {
        var image = new GameObject(label, typeof(Image)).GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        RectTransform rect = image.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return image;
    }

    Text AddText(string label, Transform parent, string words, int size, Vector2 position, Color color)
    {
        var text = new GameObject(label, typeof(Text), typeof(Shadow)).GetComponent<Text>();
        text.font = font;
        text.text = Language.Of(words);
        text.fontSize = size;
        text.color = color;
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        text.GetComponent<Shadow>().effectDistance = new Vector2(2f, -2f);
        text.rectTransform.SetParent(parent, false);
        text.rectTransform.sizeDelta = new Vector2(1200f, size * 1.4f);
        text.rectTransform.anchoredPosition = position;
        return text;
    }
}
