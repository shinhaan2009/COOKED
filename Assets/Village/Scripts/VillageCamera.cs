using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 마을 거리용 카메라. 대상의 남쪽 뒤에서 따라가되, 좌우로는 조금만 움직여 항상 거리 안쪽에 머문다.
/// 그래서 토마토가 가게 처마 밑에 서도 건물이 화면을 가리지 않는다.
/// 마을 밖 농장처럼 트인 곳에서는 옆으로도 토마토를 따라간다.
/// 마우스 스크롤로 확대(위)하고 축소(아래)한다. 가까이 갈수록 눈높이가 낮아져 토마토가 화면 가운데에 온다.
/// Home을 정하면 집 안에서는 방 안에 들어가 비춘다. 집의 벽과 지붕은 숨기지 않는다.
/// Shops의 가게에 들어가면 짧게 어두워졌다가 가게 안의 구도로 바뀐다.
/// </summary>
public class VillageCamera : MonoBehaviour
{
    [Tooltip("따라갈 대상")]
    [SerializeField] Transform target;

    [Tooltip("땅에서 카메라까지의 높이 (m)")]
    [SerializeField] float height = 3.1f;

    [Tooltip("대상에서 남쪽으로 떨어진 거리 (m). 시작할 때의 거리이다")]
    [SerializeField, Min(1f)] float distance = 6.3f;

    [Tooltip("대상이 옆으로 움직일 때 함께 움직이는 비율")]
    [SerializeField, Range(0f, 1f)] float sideFollow = 0.55f;

    [Tooltip("거리 중심에서 옆으로 벗어날 수 있는 최대 거리 (m)")]
    [SerializeField, Min(0f)] float maxSide = 2.2f;

    [Tooltip("바라보는 높이 (m)")]
    [SerializeField] float lookHeight = 1.35f;

    [Tooltip("대상보다 앞쪽을 바라보는 거리 (m)")]
    [SerializeField] float lookAhead = 0.6f;

    [Tooltip("따라잡는 데 걸리는 시간 (초)")]
    [SerializeField, Min(0f)] float smoothTime = 0.25f;

    [Header("마을 밖 트인 곳")]
    [Tooltip("카메라가 이 위치(z)보다 북쪽으로 가면 옆으로 넓게 따라가기 시작한다")]
    [SerializeField] float openStart = 21f;

    [Tooltip("이 위치(z)부터는 완전히 넓게 따라간다")]
    [SerializeField] float openEnd = 27f;

    [Tooltip("트인 곳에서 옆으로 벗어날 수 있는 최대 거리 (m)")]
    [SerializeField, Min(0f)] float openMaxSide = 15f;

    [Header("스크롤 확대와 축소")]
    [Tooltip("가장 확대했을 때의 거리 (m)")]
    [SerializeField, Min(1f)] float minDistance = 2.6f;

    [Tooltip("가장 축소했을 때의 거리 (m)")]
    [SerializeField, Min(1f)] float maxDistance = 10f;

    [Tooltip("스크롤 한 칸에 거리가 바뀌는 비율")]
    [SerializeField, Range(0.01f, 0.5f)] float zoomStep = 0.12f;

    [Tooltip("확대와 축소가 따라잡는 데 걸리는 시간 (초)")]
    [SerializeField, Min(0f)] float zoomSmoothTime = 0.12f;

    [Header("집 안")]
    [Tooltip("카메라가 따라 들어갈 집. 비워 두면 쓰지 않는다")]
    [SerializeField] HomeRoom home;

    [Header("가게 안")]
    [Tooltip("들어갈 수 있는 가게들")]
    [SerializeField] ShopRoom[] shops = new ShopRoom[0];

    // 집을 드나들 때 카메라가 따라 움직이는 시간
    const float HomeSmoothTime = 0.3f;

    // 가장 확대했을 때의 구도
    const float NearHeight = 1.5f;
    const float NearLookHeight = 0.62f;
    const float NearSideFollow = 0.85f;
    const float NearMaxSide = 3f;
    // 트인 곳에서 옆으로 따라가는 비율
    const float OpenSideFollow = 0.92f;

    // 대화 구도: 바뀌는 데 걸리는 시간, 대화창에 가리지 않게 아래쪽을 바라보는 정도 (m)
    const float WatchSmoothTime = 0.35f;
    const float WatchLookDown = 0.3f;

    Transform watched;      // 대상과 함께 비출 상대
    float watchDistance;
    float watching;         // 0이면 평소, 1이면 대화 구도
    float watchVelocity;

    Camera lens;
    float outsideView;      // 밖에서의 화각
    bool atHome;
    float indoors;          // 0이면 밖, 1이면 방 안의 구도
    float indoorsVelocity;

    readonly RoomFade fade = new RoomFade();
    ShopRoom shop;          // 지금 비추는 가게. 밖이면 null

    Vector3 focus;
    Vector3 velocity;
    float zoom;             // 지금 거리
    float targetZoom;       // 스크롤로 정한 거리
    float zoomVelocity;

    /// <summary>카메라가 가게 안을 비추고 있는지</summary>
    public bool InShop => shop != null;

    /// <summary>StopWatching을 부를 때까지 대상과 other를 함께 가까이서 비춘다. 그동안 스크롤은 쓰지 않는다.</summary>
    public void Watch(Transform other, float fromDistance)
    {
        watched = other;
        watchDistance = fromDistance;
    }

    public void StopWatching() => watched = null;

    void Start()
    {
        if (target == null)
        {
            Debug.LogWarning("VillageCamera: 따라갈 대상(Target)이 비어 있습니다.", this);
            enabled = false;
            return;
        }
        focus = target.position;
        zoom = targetZoom = distance;
        if (TryGetComponent(out lens)) outsideView = lens.fieldOfView;
        if (home != null && lens != null)
        {
            atHome = home.Contains(target.position, false);
            indoors = atHome ? 1f : 0f;
        }
        ShowShop(ShopAt(target.position));
        Place();
    }

    void OnDisable() => ShowShop(null);

    // 대상이 Update에서 움직인 뒤에 따라가야 떨리지 않는다
    void LateUpdate()
    {
        if (target == null || Time.deltaTime <= 0f) return;

        // 비율로 바꿔야 가까울 때와 멀 때 한 칸의 느낌이 같다
        bool watch = watched != null;
        if (!watch) targetZoom = Mathf.Clamp(targetZoom * Mathf.Pow(1f - zoomStep, ReadScroll()), minDistance, maxDistance);
        watching = Mathf.SmoothDamp(watching, watch ? 1f : 0f, ref watchVelocity, WatchSmoothTime);
        // 대화 구도에서 돌아올 때도 천천히 물러난다
        zoom = Mathf.SmoothDamp(zoom, watch ? Mathf.Min(watchDistance, targetZoom) : targetZoom, ref zoomVelocity, Mathf.Lerp(zoomSmoothTime, WatchSmoothTime, watch ? 1f : watching * 2f));
        focus = Vector3.SmoothDamp(focus, watch ? (target.position + watched.position) * 0.5f : target.position, ref velocity, Mathf.Lerp(smoothTime, WatchSmoothTime, watch ? 1f : watching));
        if (home != null && lens != null)
        {
            atHome = home.Contains(target.position, atHome);
            indoors = Mathf.SmoothDamp(indoors, atHome ? 1f : 0f, ref indoorsVelocity, HomeSmoothTime);
        }
        // 문을 지나면 완전히 어두워진 순간에 구도를 바꾼다
        ShopRoom next = ShopAt(target.position);
        if (fade.Step(next != shop, Time.deltaTime)) ShowShop(next);
        Place();
    }

    ShopRoom ShopAt(Vector3 point)
    {
        foreach (ShopRoom room in shops)
            if (room != null && room.Contains(point, room == shop)) return room;
        return null;
    }

    void ShowShop(ShopRoom next)
    {
        if (next == shop) return;
        if (shop != null) shop.Open(false);
        shop = next;
        if (shop != null) shop.Open(true);
        if (lens != null) lens.fieldOfView = shop != null ? shop.FieldOfView : outsideView;
        // 밖의 구도에서 끌려오지 않고 바로 자리를 잡는다
        if (watched == null && target != null) focus = target.position;   // 가게 안에서 게임을 끄면 대상이 먼저 사라진다
        velocity = Vector3.zero;
    }

    // 휠 한 칸을 1로 돌려준다. 위로 굴리면 양수
    static float ReadScroll()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null) return 0f;
        float scroll = mouse.scroll.ReadValue().y;
        if (Mathf.Abs(scroll) >= 20f) scroll /= 120f;      // Input System 설정에 따라 한 칸이 120으로 들어온다
        return Mathf.Clamp(scroll, -5f, 5f);
    }

    void Place()
    {
        if (shop != null)
        {
            shop.Frame(focus, zoom, minDistance, out Vector3 shopEye, out Vector3 shopLook);
            transform.position = shopEye;
            transform.LookAt(shopLook);
            return;
        }
        // 0이면 가장 확대, 1이면 기본 구도. 기본보다 멀어지면 같은 각도로 물러난다
        float t = Mathf.InverseLerp(Mathf.Min(minDistance, distance - 0.01f), distance, zoom);
        float look = Mathf.Lerp(NearLookHeight + focus.y, lookHeight, t) - WatchLookDown * watching;
        float up = Mathf.Lerp(NearHeight + focus.y, height, t) + (height - lookHeight) * Mathf.Max(zoom / distance - 1f, 0f);
        // 건물 사이에서는 0, 농장에서는 1
        float open = Mathf.InverseLerp(openStart, openEnd, focus.z - zoom);
        float limit = Mathf.Lerp(Mathf.Lerp(NearMaxSide, maxSide, t), openMaxSide, open);
        float follow = Mathf.Lerp(Mathf.Lerp(NearSideFollow, sideFollow, t), OpenSideFollow, open);
        float lookSide = Mathf.Lerp(Mathf.Lerp(1f, 0.8f, t), 1f, open);
        float side = Mathf.Clamp(focus.x * follow, -limit, limit);

        Vector3 eye = new Vector3(side, up, focus.z - zoom);
        Vector3 lookAt = new Vector3(focus.x * lookSide, look, focus.z + lookAhead * t);
        if (home != null && lens != null) EnterHome(ref eye, ref lookAt);
        transform.position = eye;
        transform.LookAt(lookAt);
    }

    void EnterHome(ref Vector3 eye, ref Vector3 lookAt)
    {
        // 밖에 있을 때는 앞벽 뒤로 물러나지 않는다. 모자란 거리는 위로 올라가 채운다
        if (eye.z < home.FrontEdge)
        {
            eye.z = home.FrontEdge;
            float back = Mathf.Max(focus.z - eye.z, 0f);
            float near = Mathf.InverseLerp(distance, minDistance, back);
            lookAt.y = Mathf.Lerp(lookAt.y, NearLookHeight + focus.y, near);
            eye.y = back < minDistance
                ? HomeRoom.Rise(back, minDistance, NearHeight, NearLookHeight) + focus.y
                : Mathf.Min(eye.y, Mathf.Lerp(height, NearHeight + focus.y, near) + Mathf.Max(eye.y - height, 0f) * (1f - near));
        }
        if (indoors > 0.001f)
        {
            home.Frame(focus, zoom, minDistance, out Vector3 roomEye, out Vector3 roomLook);
            // 높이는 문에 닿기 전에 먼저 맞춰, 문을 지날 때 위아래로 출렁이지 않게 한다
            float low = Mathf.Lerp(eye.y, roomEye.y, Mathf.SmoothStep(0f, 1f, indoors * 2.5f));
            eye = Vector3.Lerp(eye, roomEye, indoors);
            eye.y = low;
            lookAt = Vector3.Lerp(lookAt, roomLook, indoors);
        }
        eye = home.ThroughDoor(eye);
        lens.fieldOfView = Mathf.Lerp(outsideView, home.FieldOfView, indoors);
    }
}
