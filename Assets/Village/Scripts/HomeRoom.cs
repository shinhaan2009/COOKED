using UnityEngine;

/// <summary>
/// 카메라가 들어갈 수 있는 집. 대상이 안에 있으면 카메라도 방 안에서 비추고, 밖에 있으면 앞벽 밖에서 비춘다.
/// 그래서 벽과 지붕을 숨기지 않아도 화면이 가려지지 않는다. 문은 북쪽(+Z)에 있다. VillageCamera가 쓴다.
/// 씬에서 이 물체를 선택하면 방이 노란 상자, 문이 하늘색 상자로 보인다.
/// </summary>
public class HomeRoom : MonoBehaviour
{
    [Tooltip("카메라가 움직일 수 있는 방 안의 공간 (월드 좌표). 벽과 들보에서 조금 떨어뜨린다")]
    [SerializeField] Bounds room = new Bounds(new Vector3(0f, 1.1f, -17f), new Vector3(4.8f, 2f, 6.5f));

    [Tooltip("문의 가운데 (월드 좌표, 바닥)")]
    [SerializeField] Vector3 door = new Vector3(0f, 0f, -13.5f);

    [Tooltip("카메라가 문을 지날 때 쓰는 너비와 높이 (m)")]
    [SerializeField] Vector2 doorSize = new Vector2(1.2f, 1.55f);

    [Tooltip("대상이 이 위치(z)보다 북쪽으로 나가면 카메라도 집 밖으로 나온다")]
    [SerializeField] float yardEnd = -10.2f;

    [Tooltip("문 앞길의 너비 (m). 길에서 벗어나 있으면 카메라는 밖에 머문다")]
    [SerializeField] float pathWidth = 2.8f;

    [Tooltip("밖에서 카메라가 앞벽에서 떨어지는 거리 (m)")]
    [SerializeField, Min(0.3f)] float frontGap = 0.75f;

    [Tooltip("방 안에서의 화각 (도). 좁은 곳이라 넓게 본다")]
    [SerializeField, Range(30f, 80f)] float fieldOfView = 54f;

    // 문턱에서 카메라가 들락날락하지 않게 하는 여유 (m)
    const float Margin = 0.2f;
    const float LookHeight = 0.85f;
    // 문에서 멀어지면 너비와 높이의 제한이 풀리는 정도
    const float WidthOpening = 7f, HeightOpening = 5f;

    public float FieldOfView => fieldOfView;
    public float FrontEdge => door.z + frontGap;

    public bool Contains(Vector3 point, bool inside)
    {
        float margin = inside ? Margin : -Margin;
        if (point.z < door.z) return true;
        return point.z < yardEnd + margin && Mathf.Abs(point.x - door.x) < pathWidth * 0.5f + margin;
    }

    /// <summary>방 안에서 focus를 뒤에서 비추는 카메라 위치와 바라볼 곳</summary>
    public void Frame(Vector3 focus, float distance, float near, out Vector3 eye, out Vector3 look)
    {
        // 대상이 밖으로 나갈수록 문 쪽으로 다가가, 밖으로 나올 때 조금만 움직이게 한다
        float leaving = Mathf.InverseLerp(door.z - 0.5f, yardEnd, focus.z);
        float z = Mathf.Clamp(focus.z - Mathf.Lerp(distance, Mathf.Min(distance, near + 0.2f), leaving), room.min.z, room.max.z);
        float back = focus.z - z;
        float up = back < near ? Rise(back, near, 1.5f, LookHeight) : Mathf.Lerp(1.5f, 1.85f, Mathf.InverseLerp(near, near + 2f, back));
        eye = new Vector3(Mathf.Clamp(focus.x * 0.8f, room.min.x, room.max.x), Mathf.Min(up, room.max.y), z);
        look = new Vector3(focus.x, LookHeight, focus.z + 0.3f);
    }

    /// <summary>뒤로 물러날 곳이 없으면 그만큼 위로 올라가 거리를 지킨다. back이 near이면 높이는 height이다.</summary>
    public static float Rise(float back, float near, float height, float look)
    {
        float reach = near * near + (height - look) * (height - look);
        return look + Mathf.Sqrt(Mathf.Max(reach - back * back, 0f));
    }

    /// <summary>문틀에 걸리지 않게 한다. 문에 가까울수록 좁고 낮은 곳만 지난다.</summary>
    public Vector3 ThroughDoor(Vector3 eye)
    {
        float away = Mathf.Max(Mathf.Abs(eye.z - door.z) - 0.2f, 0f);
        float side = doorSize.x * 0.5f + away * WidthOpening;
        eye.x = Mathf.Clamp(eye.x, door.x - side, door.x + side);
        eye.y = Mathf.Min(eye.y, door.y + doorSize.y + away * HeightOpening);
        return eye;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(room.center, room.size);
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(door + Vector3.up * doorSize.y * 0.5f, new Vector3(doorSize.x, doorSize.y, 0.1f));
    }
}
