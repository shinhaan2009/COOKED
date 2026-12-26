using UnityEngine;
using UnityEngine.UI;

/// <summary>화면 오른쪽 위의 목표 문구와, 갈 곳을 알려 주는 표시. 내용은 Objectives가 정한다.</summary>
[DefaultExecutionOrder(100)]                                // 카메라가 움직인 뒤에 자리를 정한다
public class ObjectiveView : MonoBehaviour
{
    const float FadeTime = 0.35f, Slide = 46f;
    const float HideNear = 2.6f, ShowFar = 3.6f;             // 다 왔으면 표시를 숨긴다 (m)
    const float SideMargin = 90f, TopMargin = 250f, BottomMargin = 90f;       // 화면 밖을 가리킬 때 가장자리에서 떨어진 거리. 위쪽은 스탯 바와 목표를 피한다

    Canvas canvas;
    CanvasGroup panel, pointer;
    RectTransform panelRect, pointerRect, arrow;
    Text words, distance;
    Transform player;
    Camera view;
    string shown = "";

    public void Build(StoryScreen screen)
    {
        canvas = GetComponent<Canvas>();
        var topRight = Vector2.one;
        Image back = StoryScreen.AddImage("Panel", transform, screen.ObjectiveBack, topRight, topRight, new Vector2(0f, -34f), new Vector2(660f, 150f));
        panelRect = back.rectTransform;
        panel = back.gameObject.AddComponent<CanvasGroup>();
        panel.alpha = 0f;
        LocalText.Show(screen.AddText("Title", panelRect, 22, screen.NameColor, TextAnchor.MiddleRight, topRight, topRight, new Vector2(-48f, -28f), new Vector2(500f, 30f)), "Objective");
        words = screen.AddText("Words", panelRect, 34, screen.TextColor, TextAnchor.UpperRight, topRight, topRight, new Vector2(-48f, -60f), new Vector2(520f, 72f));
        words.verticalOverflow = VerticalWrapMode.Truncate;
        words.resizeTextForBestFit = true;
        words.resizeTextMinSize = 18;
        words.resizeTextMaxSize = 34;

        var middle = Vector2.one * 0.5f;
        pointerRect = StoryScreen.AddArea("Pointer", transform, Vector2.zero, middle, Vector2.zero, new Vector2(60f, 60f));
        pointer = pointerRect.gameObject.AddComponent<CanvasGroup>();
        pointer.alpha = 0f;
        StoryScreen.AddImage("Icon", pointerRect, screen.Marker, middle, middle, Vector2.zero, new Vector2(58f, 58f));
        arrow = StoryScreen.AddArea("Arrow", pointerRect, middle, middle, Vector2.zero, Vector2.zero);
        StoryScreen.AddImage("Tip", arrow, screen.Arrow, middle, middle, new Vector2(0f, 46f), new Vector2(34f, 25f));
        distance = screen.AddText("Distance", pointerRect, 27, screen.TextColor, TextAnchor.MiddleCenter, middle, middle, new Vector2(0f, -45f), new Vector2(140f, 34f));
        var outline = distance.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.05f, 0.03f, 0.02f, 1f);
        outline.effectDistance = new Vector2(2f, -2f);
    }

    void LateUpdate()
    {
        bool hidden = Dialogue.Playing || PlayerControl.Locked;
        ShowWords(hidden);
        ShowPointer(hidden);
    }

    // 문구가 바뀌면 옛 문구가 사라진 뒤에 새 문구가 옆에서 들어온다
    void ShowWords(bool hidden)
    {
        bool visible = !hidden && Objectives.Text != "" && shown == Objectives.Text;
        panel.alpha = Mathf.MoveTowards(panel.alpha, visible ? 1f : 0f, Time.deltaTime / FadeTime);
        if (panel.alpha <= 0f && shown != Objectives.Text) LocalText.Show(words, shown = Objectives.Text);
        panelRect.anchoredPosition = new Vector2(Slide * (1f - Mathf.SmoothStep(0f, 1f, panel.alpha)), panelRect.anchoredPosition.y);
    }

    void ShowPointer(bool hidden)
    {
        if (view == null) view = Camera.main;
        if (player == null)
        {
            var movement = FindAnyObjectByType<TomatoMovement>();
            if (movement != null) player = movement.transform;
        }
        Transform target = Objectives.Target;
        float amount = 0f;
        if (target != null && view != null && player != null)
        {
            Vector3 way = target.position - player.position;
            way.y = 0f;
            amount = hidden || shown != Objectives.Text ? 0f : Mathf.InverseLerp(HideNear, ShowFar, way.magnitude);
            Aim(target.position + Vector3.up * Objectives.Height);
            string meters = $"{Mathf.RoundToInt(way.magnitude)} m";
            if (distance.text != meters) distance.text = meters;
        }
        pointer.alpha = target == null ? 0f : Mathf.MoveTowards(pointer.alpha, amount, Time.deltaTime / FadeTime);
    }

    void Aim(Vector3 spot)
    {
        Vector2 size = ((RectTransform)transform).rect.size;
        Vector3 seen = view.WorldToViewportPoint(spot);
        Vector2 middle = size * 0.5f, place = Vector2.Scale(new Vector2(seen.x, seen.y), size);
        if (seen.z < 0f) place = middle * 2f - place;        // 카메라 뒤에 있으면 좌우와 위아래가 뒤집혀 나온다

        bool inside = seen.z > 0f && place.x > SideMargin * 0.5f && place.x < size.x - SideMargin * 0.5f && place.y > BottomMargin && place.y < size.y - 50f;
        if (!inside)
        {
            // 화면 가운데에서 대상 쪽으로 그은 선이 가장자리와 만나는 곳
            Vector2 way = place - middle;
            if (seen.z < 0f && way.y > 0f) way.y = -way.y;   // 뒤에 있는 것은 아래쪽 가장자리로
            if (way.sqrMagnitude < 1f) way = Vector2.down;
            float toSide = (middle.x - SideMargin) / Mathf.Max(Mathf.Abs(way.x), 0.001f);
            float toEnd = (middle.y - (way.y > 0f ? TopMargin : BottomMargin)) / Mathf.Max(Mathf.Abs(way.y), 0.001f);
            place = middle + way * Mathf.Min(toSide, toEnd);
            arrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(-way.x, way.y) * Mathf.Rad2Deg);
        }
        arrow.gameObject.SetActive(!inside);
        if (inside) place.y += 4f * Mathf.Sin(Time.time * 3f);
        pointerRect.anchoredPosition = place;
    }
}
