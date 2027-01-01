using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// 마을을 스파게티 웨스턴처럼 찍는다. 밖에 있는 동안 화면을 2.35:1로 자르고, 컷이 있으면 게임 카메라 대신 그 구도를 비춘다.
/// 컷은 도착 장면(FilmArrival), 이름 카드(FilmCard), 대화(FilmTalk), 대치(Standoff), 기다림(FilmIdle)이 정한다.
/// VillageCamera는 끄지 않는다. 매 프레임 게임 카메라가 자리를 잡은 뒤에 덮어쓰므로, 컷이 끝나면 바로 원래 화면이다.
/// </summary>
[DefaultExecutionOrder(90)]                                 // 게임 카메라(0)보다 뒤, 목표와 안내 화면(100)보다 앞
public class WesternFilm : MonoBehaviour
{
    /// <summary>숫자가 큰 쪽이 화면을 차지한다.</summary>
    public enum Rank { Idle, Smoke, Talk, Standoff, Card, Arrival }

    [Tooltip("밖에서의 화면 비율 (가로 / 세로). 0이면 자르지 않는다")]
    [SerializeField, Min(0f)] float frame = 2.35f;

    [Tooltip("스탯 바가 바뀐 뒤 이만큼 지나면 물러난다 (초)")]
    [SerializeField, Min(0f)] float hudStays = 5f;

    [Tooltip("컷을 찍는 동안 그늘진 얼굴에 비추는 빛의 세기")]
    [SerializeField, Range(0f, 2f)] float fill = 0.55f;

    [Tooltip("집과 가게 안에서 더하는 노출과 빼는 대비. 색 보정은 햇빛에 맞춘 것이라 안에서는 너무 어둡다")]
    [SerializeField] Vector2 indoors = new Vector2(0.45f, 10f);

    const float BarTime = 1.6f, HudTime = 0.6f;
    const int BarOrder = -5;                                 // 문을 지날 때의 어둠(-10)보다 위, 스탯 바(0)보다 아래

    public static WesternFilm Now { get; private set; }

    Camera view;
    VillageCamera follow;
    HomeRoom home;
    RectTransform top, bottom;
    CanvasGroup hud, objective, prompt;
    PlayerStats stats;
    PlayerWeapon weapon;
    Object owner;
    Light board;
    ColorAdjustments grade;
    float sunnyExposure, sunnyContrast, inside = 1f;
    Rank rank;
    FilmShot shot;
    float age, bars, hudUntil, usualView = 42f;
    bool atHome = true;

    public FilmActor Player { get; private set; }
    public Camera View => view;
    /// <summary>영화의 구도가 화면을 차지하고 있는가.</summary>
    public bool Rolling => shot != null;
    /// <summary>하늘 아래에 있는가. 집과 가게 안에서는 거짓이다.</summary>
    public bool Outdoors => !atHome && (follow == null || !follow.InShop);
    /// <summary>게임 카메라가 있을 자리. 컷이 화면을 차지한 동안에도 바뀐다.</summary>
    public Vector3 UsualEye { get; private set; }

    void Awake()
    {
        Now = this;
        MakeBars();
        board = new GameObject("Fill", typeof(Light)).GetComponent<Light>();
        board.transform.SetParent(transform, false);
        board.type = LightType.Directional;
        board.color = new Color(1f, 0.87f, 0.7f);
        board.shadows = LightShadows.None;
        board.intensity = fill;
        board.enabled = false;
    }

    void OnDestroy()
    {
        if (Now == this) Now = null;
        if (stats != null) stats.Changed -= ShowHud;
        // 목표와 안내 화면은 다음 씬에도 남는다
        if (objective != null) objective.alpha = 1f;
        if (prompt != null) prompt.alpha = 1f;
    }

    void Start()
    {
        view = Camera.main;
        var movement = FindAnyObjectByType<TomatoMovement>();
        if (view == null || movement == null)
        {
            Debug.LogWarning("WesternFilm: 카메라나 플레이어를 찾지 못했습니다.", this);
            enabled = false;
            return;
        }
        follow = view.GetComponent<VillageCamera>();
        home = FindAnyObjectByType<HomeRoom>();
        Player = new FilmActor(movement.transform);
        weapon = movement.GetComponent<PlayerWeapon>();
        stats = movement.GetComponent<PlayerStats>();
        if (stats != null) stats.Changed += ShowHud;
        foreach (Volume volume in FindObjectsByType<Volume>())
            if (volume.isGlobal && grade == null && volume.profile.TryGet(out grade))
            {
                sunnyExposure = grade.postExposure.value;
                sunnyContrast = grade.contrast.value;
            }
        ShowHud();
        var bar = FindAnyObjectByType<PlayerHud>();
        if (bar != null) hud = Group(bar.gameObject);
        foreach (Transform layer in StoryScreen.Instance.transform)
        {
            if (layer.name == "Objective") objective = Group(layer.gameObject);
            else if (layer.name == "Prompt") prompt = Group(layer.gameObject);
        }
    }

    static CanvasGroup Group(GameObject screen) => screen.TryGetComponent(out CanvasGroup group) ? group : screen.AddComponent<CanvasGroup>();

    void ShowHud() => hudUntil = Time.time + hudStays;

    /// <summary>who가 화면을 차지해도 되는가. 더 급한 컷이 돌고 있으면 거짓이다.</summary>
    public bool MayCut(Object who, Rank wanted) => shot == null || owner == who || owner == null || wanted > rank;

    /// <summary>구도를 바로 바꾼다. 더 급한 쪽이 화면을 쓰고 있으면 아무 일도 없고 거짓을 돌려준다.</summary>
    public bool Cut(Object who, Rank as_, FilmShot next)
    {
        if (next == null || !isActiveAndEnabled || !MayCut(who, as_)) return false;
        owner = who;
        rank = as_;
        shot = next;
        age = 0f;
        return true;
    }

    /// <summary>who의 컷을 끝내고 게임 카메라로 돌아간다.</summary>
    public void Release(Object who)
    {
        if (owner != who) return;
        owner = null;
        shot = null;
        if (view != null && (follow == null || !follow.InShop)) view.fieldOfView = usualView;
    }

    void LateUpdate()
    {
        if (Time.deltaTime <= 0f) return;
        atHome = home != null && home.Contains(Player.Root.position, atHome);
        UsualEye = view.transform.position;
        if (shot == null) usualView = view.fieldOfView;
        else if (owner == null) shot = null;                 // 컷을 낸 쪽이 사라졌다

        ShowBars();
        FadeScreens();
        Expose();
        board.enabled = shot != null && fill > 0f;
        if (shot == null) return;

        age += Time.deltaTime;
        (Vector3 eye, Vector3 look) = shot.Place(age);
        // 손으로 든 듯한 아주 작은 흔들림. 완전히 멈춘 화면은 사진처럼 보인다
        var sway = new Vector3(Mathf.PerlinNoise(age * 0.5f, 3f) - 0.5f, Mathf.PerlinNoise(8f, age * 0.45f) - 0.5f, 0f) * (shot.View * 0.012f);
        view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye) * Quaternion.Euler(sway));
        view.fieldOfView = shot.View;
        // 반사판처럼 카메라 뒤 위쪽에서 비춘다
        board.transform.rotation = view.transform.rotation * Quaternion.Euler(18f, 22f, 0f);
    }

    void Expose()
    {
        if (grade == null) return;
        inside = Mathf.MoveTowards(inside, Outdoors ? 0f : 1f, Time.deltaTime / 0.8f);
        grade.postExposure.value = sunnyExposure + indoors.x * inside;
        grade.contrast.value = sunnyContrast - indoors.y * inside;
    }

    void ShowBars()
    {
        bars = shot != null ? 1f : Mathf.MoveTowards(bars, Outdoors ? 1f : 0f, Time.deltaTime / BarTime);
        float crop = frame > 0f ? Mathf.Max(0f, 1f - (float)Screen.width / Screen.height / frame) * 0.5f : 0f;
        float height = crop * Mathf.SmoothStep(0f, 1f, bars);
        top.anchorMin = new Vector2(0f, 1f - height);
        bottom.anchorMax = new Vector2(1f, height);
    }

    // 컷 동안에는 글자를 모두 치우고, 평소에도 쓸 일이 없으면 스탯 바가 물러난다
    void FadeScreens()
    {
        if (weapon != null && weapon.Aiming || !Outdoors) ShowHud();
        if (hud != null) hud.alpha = shot != null ? 0f : Mathf.MoveTowards(hud.alpha, Time.time < hudUntil ? 1f : 0f, Time.deltaTime / HudTime);
        float words = shot != null ? 0f : 1f;
        if (objective != null) objective.alpha = words;
        if (prompt != null) prompt.alpha = words;
    }

    void MakeBars()
    {
        var canvas = new GameObject("Film frame", typeof(Canvas)).GetComponent<Canvas>();
        canvas.transform.SetParent(transform, false);
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = BarOrder;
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
