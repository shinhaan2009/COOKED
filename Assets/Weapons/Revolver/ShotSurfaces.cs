using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 총알과 커서가 맞히는 표면. 가게처럼 걸어 다닐 때 단순한 상자로 막는 건물도, 눈에 보이는 모양 그대로 맞게 한다.
/// 건물 모델마다 총알 전용 충돌체를 만들되 아무것과도 부딪히지 않게 해서, 걷는 데는 영향이 없다.
/// </summary>
public static class ShotSurfaces
{
    const int Layer = 30;                                    // 총알 전용. 다른 곳에서 쓰지 않는 레이어

    static readonly RaycastHit[] hits = new RaycastHit[64];
    static readonly HashSet<Scene> prepared = new HashSet<Scene>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset()
    {
        prepared.Clear();
        SceneManager.sceneUnloaded -= Forget;
        SceneManager.sceneUnloaded += Forget;
    }

    static void Forget(Scene scene) => prepared.Remove(scene);

    /// <summary>씬에 놓인 모델에 총알 전용 충돌체를 붙인다. 씬마다 한 번만 한다.</summary>
    public static void Prepare(Scene scene)
    {
        if (!prepared.Add(scene)) return;
        for (int other = 0; other < 32; other++) Physics.IgnoreLayerCollision(Layer, other);

        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (MeshRenderer view in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (view.TryGetComponent(out Collider _) || !view.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null) continue;
                if (!filter.sharedMesh.isReadable)
                {
                    Debug.LogWarning($"{filter.sharedMesh.name}: 모델의 Read/Write가 꺼져 있어 총알이 지나갑니다.", view);
                    continue;
                }
                var surface = new GameObject("Shot surface") { layer = Layer };
                surface.transform.SetParent(view.transform, false);
                var shape = surface.AddComponent<MeshCollider>();
                shape.cookingOptions = MeshColliderCookingOptions.UseFastMidphase;      // 삼각형 순서를 바꾸지 않아야 재질을 찾을 수 있다
                shape.sharedMesh = filter.sharedMesh;
            }
    }

    /// <summary>
    /// 눈에 보이는 것 가운데 minDistance보다 먼 가장 가까운 표면을 찾는다.
    /// ignore에 속한 것, 보이지 않는 벽, 화면에서 숨긴 지붕은 지나친다. 몸(ShotBody)은 눈에 보이는 모양 그대로 맞는다.
    /// </summary>
    public static bool TryHit(Ray ray, float range, LayerMask layers, Transform ignore, float minDistance, out RaycastHit nearest)
    {
        bool found = TryHitWorld(ray, range, layers, ignore, minDistance, out nearest);
        if (!ShotBody.TryHit(ray, found ? nearest.distance : range, ignore, minDistance, out RaycastHit body)) return found;
        nearest = body;
        return true;
    }

    /// <summary>몸(ShotBody)은 빼고, 땅과 건물 같은 것만 맞힌다. 튄 방울이 떨어질 곳을 찾을 때 쓴다.</summary>
    public static bool TryHitWorld(Ray ray, float range, out RaycastHit nearest) => TryHitWorld(ray, range, Physics.DefaultRaycastLayers, null, 0f, out nearest);

    static bool TryHitWorld(Ray ray, float range, LayerMask layers, Transform ignore, float minDistance, out RaycastHit nearest)
    {
        nearest = default;
        bool found = false;
        int count = Physics.RaycastNonAlloc(ray, hits, range, layers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            if (hits[i].distance < minDistance || (found && hits[i].distance >= nearest.distance)) continue;
            if ((ignore != null && hits[i].transform.IsChildOf(ignore)) || ShotBody.Of(hits[i].collider) != null) continue;
            Renderer view = ViewOf(hits[i].collider);
            if (view == null && hits[i].collider.GetComponentInParent<Shootable>() == null) continue;
            if (view != null && (!view.enabled || view.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly)) continue;
            nearest = hits[i];
            found = true;
        }
        return found;
    }

    /// <summary>충돌체가 나타내는, 화면에 보이는 물체. 보이지 않는 벽이면 null.</summary>
    public static Renderer ViewOf(Collider collider)
    {
        Renderer view = collider.GetComponentInParent<Renderer>();
        return view != null ? view : collider.GetComponentInChildren<Renderer>();
    }

    /// <summary>맞은 삼각형의 재질. 알 수 없으면 null.</summary>
    public static Material MaterialAt(RaycastHit hit)
    {
        if (hit.collider is not MeshCollider shape || hit.triangleIndex < 0) return null;
        Renderer view = ViewOf(shape);
        if (view == null) return null;

        Material[] materials = view.sharedMaterials;
        int index = hit.triangleIndex * 3;
        for (int i = 0; i < shape.sharedMesh.subMeshCount && i < materials.Length; i++)
        {
            var part = shape.sharedMesh.GetSubMesh(i);
            if (index >= part.indexStart && index < part.indexStart + part.indexCount) return materials[i];
        }
        return null;
    }
}
