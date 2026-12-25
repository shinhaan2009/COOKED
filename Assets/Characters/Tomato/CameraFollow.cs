using UnityEngine;

/// <summary>
/// 카메라가 대상을 부드럽게 따라간다. 각도는 바꾸지 않는다.
/// 거리와 높이는 씬에서 카메라를 놓은 위치를 그대로 쓴다.
/// </summary>
public class CameraFollow : MonoBehaviour
{
    [Tooltip("따라갈 대상")]
    [SerializeField] Transform target;

    [Tooltip("따라잡는 데 걸리는 시간 (초). 0이면 바로 붙는다.")]
    [SerializeField, Min(0f)] float smoothTime = 0.25f;

    Vector3 offset;
    Vector3 velocity;

    void Start()
    {
        if (target == null)
        {
            Debug.LogWarning("CameraFollow: 따라갈 대상(Target)이 비어 있습니다.", this);
            enabled = false;
            return;
        }
        offset = transform.position - target.position;
    }

    // 대상이 Update에서 움직인 뒤에 따라가야 떨리지 않는다
    void LateUpdate()
    {
        if (target == null) return;
        transform.position = Vector3.SmoothDamp(transform.position, target.position + offset, ref velocity, smoothTime);
    }
}
