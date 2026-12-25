using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 대상이 구역 안에 있는 동안 물체를 화면에서만 숨긴다. 충돌 판정은 그대로 남는다.
/// 카메라가 구역 안에 들어와도 숨긴다. 화면을 축소하면 카메라가 집 자리까지 물러나기 때문이다.
/// 집 안이 보이도록 지붕과 앞벽을 걷어 내는 데 쓴다. 구역은 씬에서 이 물체를 선택하면 노란 상자로 보인다.
/// </summary>
public class HideWhenNear : MonoBehaviour
{
    [Tooltip("위치를 확인할 대상 (토마토)")]
    [SerializeField] Transform target;

    [Tooltip("구역 안에 있을 때 숨길 물체")]
    [SerializeField] GameObject[] objectsToHide;

    [SerializeField] Vector3 zoneCenter;
    [SerializeField] Vector3 zoneSize = Vector3.one;

    readonly List<Renderer> renderers = new List<Renderer>();
    Transform view;
    bool hidden;

    void Start()
    {
        if (Camera.main != null) view = Camera.main.transform;
        foreach (GameObject item in objectsToHide)
            if (item != null) renderers.AddRange(item.GetComponentsInChildren<Renderer>());
        Apply(IsInside());
    }

    void LateUpdate()
    {
        bool inside = IsInside();
        if (inside != hidden) Apply(inside);
    }

    /// <summary>참이면 숨긴 것을 모두 보인다. 컷신에서 벽을 바깥에서 비출 때 쓴다.</summary>
    public static bool ShowAll { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear() => ShowAll = false;

    bool IsInside()
    {
        if (ShowAll) return false;
        Bounds zone = new Bounds(zoneCenter, zoneSize);
        if (target != null && zone.Contains(target.position)) return true;
        if (view == null) return false;
        Vector3 eye = view.position;
        return zone.Contains(new Vector3(eye.x, zoneCenter.y, eye.z));      // 카메라 높이는 따지지 않는다
    }

    void Apply(bool hide)
    {
        hidden = hide;
        foreach (Renderer item in renderers) item.enabled = !hide;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(zoneCenter, zoneSize);
    }
}
