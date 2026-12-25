using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 컷신 동안 게임 카메라를 빌려 StoryShot의 구도로 비춘다. 위아래에 검은 띠를 두르고 스탯 바를 숨긴다.
/// Begin으로 시작하고, Cut으로 구도를 바꾸고, End로 원래 카메라에 돌려준다.
/// </summary>
[DefaultExecutionOrder(100)]                                 // 원래 카메라가 자리를 잡은 뒤에 섞는다
public class StoryCamera : MonoBehaviour
{
    const float BarHeight = 0.105f, BarTime = 0.45f;         // 화면 높이에 대한 띠의 비율, 나타나는 시간 (초)
    const float PushTime = 6f;                               // 다가가는 움직임이 잦아드는 시간 (초). 대사가 길어도 얼굴을 뚫지 않는다

    Camera view;
    VillageCamera follow;
    Canvas[] hud;
    RectTransform top, bottom;
    StoryShot shot;
    float usualView, age, bars, barsGoal;
    float back = -1f, backTime;                              // 원래 카메라로 돌아가는 중이면 0에서 1로 커진다
    Vector3 leftAt;
    Quaternion leftFacing;
    float leftView;

    public bool Active { get; private set; }

    public void Begin()
    {
        if (Active) return;
        Active = true;
        if (view == null)
        {
            view = Camera.main;
            follow = view.GetComponent<VillageCamera>();
            usualView = view.fieldOfView;
            MakeBars();
        }
        follow.enabled = false;
        back = -1f;
        barsGoal = 1f;
        var player = FindAnyObjectByType<PlayerHud>();
        hud = player != null ? player.GetComponentsInParent<Canvas>() : new Canvas[0];
        if (hud.Length == 0 && player != null) hud = player.GetComponentsInChildren<Canvas>();
        foreach (Canvas canvas in hud) canvas.enabled = false;
    }

    /// <summary>구도를 바로 바꾼다. 이미 그 구도면 그대로 둔다.</summary>
    public void Cut(StoryShot next)
    {
        if (next == null || next == shot) return;
        shot = next;
        age = 0f;
        HideWhenNear.ShowAll = shot.showWalls;
        Place();                                             // 벽을 숨기는 HideWhenNear가 이번 프레임에 새 자리를 보게 한다
    }

    /// <summary>seconds에 걸쳐 원래 카메라로 돌아간다.</summary>
    public void End(float seconds)
    {
        if (!Active) return;
        Active = false;
        shot = null;
        HideWhenNear.ShowAll = false;
        leftAt = view.transform.position;
        leftFacing = view.transform.rotation;
        leftView = view.fieldOfView;
        back = 0f;
        backTime = Mathf.Max(seconds, 0.01f);
        barsGoal = 0f;
        follow.enabled = true;
        foreach (Canvas canvas in hud)
            if (canvas != null) canvas.enabled = true;
    }

    void OnDestroy() => HideWhenNear.ShowAll = false;

    void LateUpdate()
    {
        if (view == null) return;
        bars = Mathf.MoveTowards(bars, barsGoal, Time.deltaTime / BarTime);
        float height = BarHeight * Mathf.SmoothStep(0f, 1f, bars);
        top.anchorMin = new Vector2(0f, 1f - height);
        bottom.anchorMax = new Vector2(1f, height);

        if (shot != null)
        {
            age += Time.deltaTime;
            Place();
        }
        else if (back >= 0f && back < 1f)
        {
            back = Mathf.Min(back + Time.deltaTime / backTime, 1f);
            float t = Mathf.SmoothStep(0f, 1f, back);
            Transform eye = view.transform;
            eye.SetPositionAndRotation(Vector3.Lerp(leftAt, eye.position, t), Quaternion.Slerp(leftFacing, eye.rotation, t));
            view.fieldOfView = Mathf.Lerp(leftView, usualView, t);
        }
    }

    void Place()
    {
        Transform from = shot.transform;
        var sway = new Vector3(Mathf.PerlinNoise(age * 0.7f, 3f) - 0.5f, Mathf.PerlinNoise(8f, age * 0.6f) - 0.5f, 0f) * (2f * shot.shake);
        view.transform.SetPositionAndRotation(from.position + from.forward * (shot.push * PushTime * (1f - Mathf.Exp(-age / PushTime))), from.rotation * Quaternion.Euler(sway));
        view.fieldOfView = shot.fieldOfView;
    }

    void MakeBars()
    {
        var canvas = new GameObject("Cinema bars", typeof(Canvas)).GetComponent<Canvas>();
        canvas.transform.SetParent(transform, false);
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 25;                            // 전투 화면(20)보다 위, 대화창(30)보다 아래
        top = Bar(canvas.transform, 1f);
        bottom = Bar(canvas.transform, 0f);
    }

    static RectTransform Bar(Transform parent, float edge)
    {
        var image = new GameObject("Bar", typeof(Image)).GetComponent<Image>();
        image.color = Color.black;
        image.raycastTarget = false;
        RectTransform rect = image.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0f, edge);
        rect.anchorMax = new Vector2(1f, edge);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }
}
