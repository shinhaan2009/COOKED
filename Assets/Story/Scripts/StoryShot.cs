using UnityEngine;

/// <summary>
/// 컷신의 카메라 한 자리. 이 물체의 위치와 방향이 곧 구도이므로 씬에서 옮기고 돌려 고친다.
/// (구도를 맞추는 쉬운 방법: 씬 화면을 원하는 구도로 두고 GameObject > Align With View)
/// </summary>
public class StoryShot : MonoBehaviour
{
    [Tooltip("위아래 화각 (도). 작을수록 가까이 당겨 보인다")]
    [Range(10f, 90f)] public float fieldOfView = 40f;

    [Tooltip("장면이 이어지는 동안 앞으로 다가가는 속도 (m/s). 음수면 물러난다")]
    public float push = 0.05f;

    [Tooltip("손으로 든 카메라처럼 흔들리는 정도 (도)")]
    [Min(0f)] public float shake = 0.15f;

    [Tooltip("가까이 가면 숨는 벽(HideWhenNear)을 이 구도에서는 모두 보인다. 벽을 바깥에서 비출 때 쓴다")]
    public bool showWalls;

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.5f, 0.1f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawFrustum(Vector3.zero, fieldOfView, 1.2f, 0.05f, 16f / 9f);
    }
}
