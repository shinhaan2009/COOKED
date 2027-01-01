using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 들어갈 수 있는 가게 하나. 대상이 문을 지나 들어오면 VillageCamera가 이 방의 구도로 바꾼다.
/// 카메라는 남쪽 벽이 있던 자리에서 방 안을 비춘다. 그동안 남쪽 벽은 그림자만 남기고 보이지 않는다.
/// 씬에서 이 물체를 선택하면 방이 노란 상자로 보인다.
/// </summary>
public class ShopRoom : MonoBehaviour
{
    [Tooltip("벽 안쪽의 공간 (월드 좌표). 아래는 마루, 위는 천장")]
    [SerializeField] Bounds room;

    [Tooltip("문이 있는 쪽. 서쪽 가게는 +1(동쪽 벽), 동쪽 가게는 -1(서쪽 벽)")]
    [SerializeField] int doorSide = 1;

    [Tooltip("방 안에 있을 때 보이지 않게 할 남쪽 벽")]
    [SerializeField] GameObject southWall;

    [Tooltip("방 안에 있을 때 보이지 않게 할, 남쪽 골목에 놓인 것들")]
    [SerializeField] GameObject[] inAlley = new GameObject[0];

    [Tooltip("카메라가 남쪽 벽 밖으로 물러날 수 있는 거리 (m)")]
    [SerializeField, Min(0f)] float stepBack = 1.1f;

    [Tooltip("방 안에서의 화각 (도). 좁은 곳이라 넓게 본다")]
    [SerializeField, Range(30f, 80f)] float fieldOfView = 54f;

    // 문턱에서 들락날락하지 않게, 들어온 것으로 보는 자리와 나간 것으로 보는 자리를 떼어 놓는다 (m)
    const float EnterDepth = 0.3f, LeaveDepth = -0.2f;
    const float SideMargin = 1.25f;         // 카메라가 동쪽과 서쪽 벽에서 떨어지는 거리. 작으면 벽의 남쪽 끝 단면이 보인다
    const float CeilingMargin = 0.32f;      // 들보 아래

    public float FieldOfView => fieldOfView;

    public bool Contains(Vector3 point, bool inside)
    {
        if (point.z < room.min.z - 0.2f || point.z > room.max.z + 0.2f || point.y > room.max.y) return false;
        float depth = doorSide > 0 ? room.max.x - point.x : point.x - room.min.x;
        return depth > (inside ? LeaveDepth : EnterDepth) && depth < room.size.x + 0.3f;
    }

    /// <summary>focus를 남쪽에서 비추는 카메라 위치와 바라볼 곳</summary>
    public void Frame(Vector3 focus, float distance, float near, out Vector3 eye, out Vector3 look)
    {
        float z = Mathf.Max(focus.z - distance, room.min.z - stepBack);
        float back = focus.z - z, floor = room.min.y;
        // 물러날 곳이 모자라면 위로 올라가 거리를 지킨다
        float up = back < near ? HomeRoom.Rise(back, near, 1.6f, 0.85f) : Mathf.Lerp(1.6f, 2.05f, Mathf.InverseLerp(near, near + 2f, back));
        float reach = Mathf.Max(room.extents.x - SideMargin, 0f);
        eye = new Vector3(Mathf.Clamp(Mathf.Lerp(room.center.x, focus.x, 0.6f), room.center.x - reach, room.center.x + reach), Mathf.Min(floor + up, room.max.y - CeilingMargin), z);
        // 가까이서 내려다볼 때는 조금 앞을 봐서, 벽 밖의 땅이 화면에 들어오지 않게 한다
        look = new Vector3(Mathf.Lerp(eye.x, focus.x, 0.05f), floor + 0.85f, focus.z + Mathf.Lerp(1f, 0.3f, Mathf.InverseLerp(1.5f, 3.5f, back)));
    }

    /// <summary>카메라가 방을 비추는 동안 true</summary>
    public void Open(bool open)
    {
        Hide(southWall, open);
        foreach (GameObject thing in inAlley) Hide(thing, open);
    }

    // 끄지 않고 그림자만 남겨야 벽이 막던 햇빛이 방 안으로 새지 않는다
    static void Hide(GameObject thing, bool hidden)
    {
        if (thing == null) return;
        foreach (Renderer view in thing.GetComponentsInChildren<Renderer>())
            view.shadowCastingMode = hidden ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(room.center, room.size);
    }
}
