using UnityEngine;

/// <summary>플레이어가 지나가면 다음에 쓰러졌을 때 이 자리에서 다시 시작한다. 앞(Z)이 시작할 때 바라볼 쪽이다.</summary>
[RequireComponent(typeof(BoxCollider))]
public class Checkpoint : MonoBehaviour
{
    void OnTriggerEnter(Collider other)
    {
        var player = other.GetComponentInParent<PlayerHealth>();
        if (player != null) player.SetRestart(transform.position, transform.eulerAngles.y);
    }

    void OnDrawGizmos()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, 0.3f);
        Gizmos.DrawRay(transform.position, transform.forward);
    }
}
