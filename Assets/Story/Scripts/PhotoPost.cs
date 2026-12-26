using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 레스토랑이 올린 사진 한 장. 접시 위의 형을 찍어 보여 주고 좋아요가 올라간다. 필요 없으면 이 컴포넌트를 끄면 된다.
/// 문구는 영어로 적고 한국어는 Assets/Language/Resources/Korean.txt에 있다.
/// </summary>
public class PhotoPost : MonoBehaviour
{
    [SerializeField] string account = "RESTAURANT", dish = "Tomato pasta", likesLine = "{0} likes";
    [SerializeField] int firstLikes = 2100, likesPerSecond = 6400;

    const float Width = 380f, SlideTime = 0.35f;

    Texture2D photo;
    RawImage picture;
    RectTransform card;
    Text count;
    float age, goal, shown, likes;

    /// <summary>지금 화면을 찍어 오른쪽에 띄운다. 번쩍임은 이것이 끝난 뒤에 할 것.</summary>
    public IEnumerator Take()
    {
        if (!isActiveAndEnabled) yield break;
        yield return new WaitForEndOfFrame();
        if (photo != null) Destroy(photo);
        photo = ScreenCapture.CaptureScreenshotAsTexture();
        if (card == null) Build();
        // 위아래 검은 띠를 뺀 가운데의 정사각형만 쓴다
        const float bar = 0.11f, tall = 1f - 2f * bar;
        float wide = Mathf.Min(1f, tall * photo.height / photo.width);
        picture.texture = photo;
        picture.uvRect = new Rect(0.53f - wide * 0.5f, bar, wide, tall);
        likes = firstLikes;
        goal = 1f;
    }

    public void Hide() => goal = 0f;

    void OnDestroy()
    {
        if (photo != null) Destroy(photo);
    }

    void Update()
    {
        if (card == null) return;
        shown = Mathf.MoveTowards(shown, goal, Time.deltaTime / SlideTime);
        card.gameObject.SetActive(shown > 0f);
        card.anchoredPosition = new Vector2(Mathf.Lerp(Width + 80f, -70f, Mathf.SmoothStep(0f, 1f, shown)), 70f);
        likes += likesPerSecond * Time.deltaTime * goal;
        count.text = string.Format(Language.Of(likesLine), Mathf.FloorToInt(likes).ToString("N0"));
    }

    void Build()
    {
        var canvas = new GameObject("Photo post", typeof(Canvas), typeof(CanvasScaler)).GetComponent<Canvas>();
        canvas.transform.SetParent(transform, false);
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 26;
        var scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        Vector2 right = new Vector2(1f, 0.5f), top = new Vector2(0.5f, 1f), corner = new Vector2(0f, 1f);
        var ink = new Color(0.14f, 0.10f, 0.08f);
        Image back = StoryScreen.AddImage("Card", canvas.transform, null, right, right, Vector2.zero, new Vector2(Width, 530f));
        back.color = new Color(0.97f, 0.95f, 0.91f);
        card = back.rectTransform;
        card.localRotation = Quaternion.Euler(0f, 0f, -2.5f);
        StoryScreen screen = StoryScreen.Instance;
        screen.AddText("Account", card, 28, ink, TextAnchor.MiddleLeft, corner, corner, new Vector2(20f, -8f), new Vector2(Width - 40f, 48f)).text = Language.Of(account);
        picture = StoryScreen.AddArea("Photo", card, top, top, new Vector2(0f, -60f), new Vector2(Width - 24f, Width - 24f)).gameObject.AddComponent<RawImage>();
        picture.raycastTarget = false;
        count = screen.AddText("Likes", card, 32, new Color(0.80f, 0.13f, 0.08f), TextAnchor.MiddleLeft, corner, corner, new Vector2(20f, -420f), new Vector2(Width - 40f, 48f));
        screen.AddText("Dish", card, 28, ink, TextAnchor.MiddleLeft, corner, corner, new Vector2(20f, -468f), new Vector2(Width - 40f, 44f)).text = Language.Of(dish);
        card.anchoredPosition = new Vector2(Width + 80f, 70f);
    }
}
