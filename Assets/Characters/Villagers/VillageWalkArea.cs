using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// 주민과 적이 걸어 다닐 수 있는 구역. 게임이 시작될 때 구역 안의 충돌체를 피해 갈 길(NavMesh)을 만든다.
/// 가게나 소품을 옮겨도 다시 구울 필요가 없다. 바닥은 평평하다고 보고, 실제 높이는 VillagerWalk가 맞춘다.
/// </summary>
[DefaultExecutionOrder(-100)]                              // 주민이 길을 찾기 전에 만든다
public class VillageWalkArea : MonoBehaviour
{
    [Tooltip("구역의 가로(X)와 세로(Z) 길이 (m). 중심은 이 오브젝트의 위치")]
    [SerializeField] Vector2 size = new Vector2(10.8f, 32.6f);

    [Tooltip("벽과 소품에서 떨어져 걷는 거리 (m)")]
    [SerializeField, Min(0.1f)] float clearance = 0.5f;

    const float Height = 3f, LowStep = 0.3f;               // LowStep보다 낮은 메시는 땅으로 본다

    NavMeshDataInstance paths;
    Transform player, playerObstacle;

    Bounds Area => new Bounds(transform.position + Vector3.up * (Height / 2f - 0.5f), new Vector3(size.x, Height, size.y));

    void Awake()
    {
        var movement = FindAnyObjectByType<TomatoMovement>();
        if (movement != null) player = movement.transform;
        Build();
        if (player != null) AddPlayerObstacle();
    }

    void OnDestroy() => paths.Remove();

    void Update()
    {
        if (playerObstacle != null) playerObstacle.position = player.position;
    }

    void Build()
    {
        Bounds area = Area;
        var sources = new List<NavMeshBuildSource>
        {
            Box(Matrix4x4.Translate(transform.position + Vector3.down * 0.5f), new Vector3(size.x, 1f, size.y))      // 땅
        };
        Physics.SyncTransforms();
        foreach (Collider part in Physics.OverlapBox(area.center, area.extents, Quaternion.identity, Physics.AllLayers, QueryTriggerInteraction.Ignore))
        {
            if (part is CharacterController || part.GetComponentInParent<Villager>() != null || part.GetComponentInParent<Enemy>() != null) continue;
            if (part is BoxCollider box)
                sources.Add(Box(box.transform.localToWorldMatrix * Matrix4x4.Translate(box.center), box.size));
            else if (part.bounds.max.y > transform.position.y + LowStep)
                sources.Add(Box(Matrix4x4.Translate(part.bounds.center), part.bounds.size));
        }

        NavMeshBuildSettings settings = NavMesh.GetSettingsByIndex(0);
        settings.agentRadius = clearance;
        settings.agentHeight = 1.4f;
        settings.agentClimb = 0.2f;
        settings.overrideVoxelSize = true;
        settings.voxelSize = 0.08f;
        paths = NavMesh.AddNavMeshData(NavMeshBuilder.BuildNavMeshData(settings, sources, area, Vector3.zero, Quaternion.identity));
    }

    static NavMeshBuildSource Box(Matrix4x4 place, Vector3 size) =>
        new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Box, transform = place, size = size, area = 0 };

    // 주민이 플레이어를 비켜 가게 한다. 플레이어에게 붙이지 않고 따라다니게 해서 플레이어의 구성은 그대로 둔다
    void AddPlayerObstacle()
    {
        playerObstacle = new GameObject("Player obstacle").transform;
        playerObstacle.SetParent(transform, false);
        playerObstacle.position = player.position;
        var obstacle = playerObstacle.gameObject.AddComponent<NavMeshObstacle>();
        obstacle.shape = NavMeshObstacleShape.Capsule;
        obstacle.center = Vector3.up * 0.6f;
        obstacle.radius = 0.7f;                             // 몸통이 충돌체보다 넓어 스치지 않게 넉넉히
        obstacle.height = 1.2f;
        obstacle.carving = false;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireCube(transform.position, new Vector3(size.x, 0f, size.y));
    }
}
