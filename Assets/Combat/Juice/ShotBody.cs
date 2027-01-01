using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 총에 맞는 몸. 눈에 보이는 모양 그대로 맞게 하고, 어느 부위인지 알려 준다.
/// 맞은 자리에는 상처가 남아 과즙이나 피가 몸을 타고 흐르고, 한동안 땅에 뚝뚝 떨어진다.
/// 모델의 Read/Write가 켜져 있어야 한다.
/// </summary>
[DefaultExecutionOrder(60)]                                 // 자세가 모두 정해진 뒤에 흘린다
public class ShotBody : MonoBehaviour
{
    public enum Part { Body, Head, Arm, Leg }

    public struct Wound
    {
        public Part part;
        public bool right;                                   // 오른쪽 팔다리
        public Vector3 point, normal, direction;             // 맞은 자리와 총알이 나아간 쪽
        public Transform bone;
        public Vector3 place, outward;                       // bone 기준의 자리와 방향
    }

    // 상처 그림이 덮는 크기 (m)와, 그림 안에서 상처가 있는 자리 (0~1)
    const float PatchWide = 0.34f, PatchHigh = 0.68f;
    static readonly Vector2 HoleSpot = new Vector2(0.5f, 150f / 1024f), SlashSpot = new Vector2(0.5f, 148f / 1024f);
    const float Offset = 0.003f;                             // 살갗과 겹쳐 깜빡이지 않게 띄우는 거리 (m)
    const float Generous = 0.12f;                            // 팔다리 사이처럼 살짝 빗나간 총알도 맞은 것으로 치는 거리 (m)
    const float FlowTime = 3.2f, SpurtTime = 2.2f, BleedTime = 26f;
    const float FadeAfter = 80f, FadeTime = 12f;             // 살아 있으면 상처가 아문다
    const int MaxPatches = 7;

    // 모델마다 한 번만 읽어 두는 값
    class Model
    {
        public Vector3[] vertices, normals;
        public BoneWeight[] weights;
        public Matrix4x4[] bindposes;
        public int[] triangles;
        public string[] shapeNames;
        public Vector3[][] shapeMoves;
    }

    class Patch
    {
        public Wound wound;
        public SkinnedMeshRenderer view;
        public float born, nextDrip;
        public float strength;
    }

    static readonly List<ShotBody> all = new List<ShotBody>();
    static readonly Dictionary<Mesh, Model> models = new Dictionary<Mesh, Model>();

    SkinnedMeshRenderer skin;
    Collider solid;
    Model model;
    Transform[] bones;
    Part[] parts;                                            // 뼈마다의 부위
    bool[] rights;
    Mesh pose;
    readonly List<Vector3> points = new List<Vector3>();     // 지금 자세의 꼭짓점 (skin 기준)
    int poseFrame = -1;
    readonly List<Patch> patches = new List<Patch>();
    MaterialPropertyBlock block;
    int lastTriangle;

    public Juice.Kind Kind { get; private set; }
    /// <summary>참이면 상처가 아물지 않는다.</summary>
    public bool Dead { get; set; }
    /// <summary>눈에 보이는 몸의 한가운데.</summary>
    public Vector3 Middle => skin.bounds.center;
    /// <summary>맞았을 때.</summary>
    public event Action<Wound> Struck;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear()
    {
        all.Clear();
        models.Clear();
    }

    /// <summary>owner를 총에 맞는 몸으로 만든다.</summary>
    public static ShotBody Add(GameObject owner, Juice.Kind kind)
    {
        ShotBody made = owner.AddComponent<ShotBody>();
        made.Kind = kind;
        return made;
    }

    /// <summary>collider의 주인. 몸이 아니면 null.</summary>
    public static ShotBody Of(Collider collider)
    {
        foreach (ShotBody one in all)
            if (one.solid == collider) return one;
        return null;
    }

    void Awake()
    {
        solid = GetComponent<Collider>();
        foreach (SkinnedMeshRenderer view in GetComponentsInChildren<SkinnedMeshRenderer>())
            if (skin == null || view.sharedMesh.vertexCount > skin.sharedMesh.vertexCount) skin = view;
        if (skin == null || !skin.sharedMesh.isReadable)
        {
            Debug.LogWarning("ShotBody: 모델이 없거나 모델의 Read/Write가 꺼져 있어 상처가 나지 않습니다.", this);
            enabled = false;
            return;
        }
        model = Read(skin.sharedMesh);
        bones = skin.bones;
        parts = new Part[bones.Length];
        rights = new bool[bones.Length];
        for (int i = 0; i < bones.Length; i++)
        {
            string bone = bones[i].name;
            rights[i] = bone.EndsWith("_R");
            parts[i] = bone.StartsWith("Leg") || bone.StartsWith("Foot") || bone.StartsWith("Toe") ? Part.Leg
                : bone.StartsWith("Arm") || bone.StartsWith("Hand") || bone.StartsWith("Fingers") || bone.StartsWith("Thumb") ? Part.Arm
                : bone.StartsWith("Head") ? Part.Head : Part.Body;
        }
        pose = new Mesh { name = "Shot body pose" };
        pose.MarkDynamic();
        block = new MaterialPropertyBlock();
    }

    void OnEnable() => all.Add(this);

    void OnDisable() => all.Remove(this);

    void OnDestroy()
    {
        if (pose != null) Destroy(pose);
        foreach (Patch patch in patches)
            if (patch.view != null) Destroy(patch.view.sharedMesh);
    }

    static Model Read(Mesh mesh)
    {
        if (models.TryGetValue(mesh, out Model known)) return known;
        var made = new Model
        {
            vertices = mesh.vertices, normals = mesh.normals, weights = mesh.boneWeights, bindposes = mesh.bindposes, triangles = mesh.triangles,
            shapeNames = new string[mesh.blendShapeCount], shapeMoves = new Vector3[mesh.blendShapeCount][],
        };
        for (int i = 0; i < made.shapeNames.Length; i++)
        {
            made.shapeNames[i] = mesh.GetBlendShapeName(i);
            made.shapeMoves[i] = new Vector3[made.vertices.Length];
            mesh.GetBlendShapeFrameVertices(i, mesh.GetBlendShapeFrameCount(i) - 1, made.shapeMoves[i], null, null);
        }
        return models[mesh] = made;
    }

    // ---- 맞히기 ----
    /// <summary>ray에 가장 먼저 맞는 몸을 찾는다. ignore에 속한 몸은 지나친다.</summary>
    public static bool TryHit(Ray ray, float range, Transform ignore, float minDistance, out RaycastHit nearest)
    {
        nearest = default;
        bool found = false;
        foreach (ShotBody one in all)
        {
            if (one.solid == null || !one.solid.enabled || (ignore != null && one.transform.IsChildOf(ignore))) continue;
            if (!one.Raycast(ray, range, minDistance, out RaycastHit hit) || (found && hit.distance >= nearest.distance)) continue;
            nearest = hit;
            found = true;
        }
        return found;
    }

    bool Raycast(Ray ray, float range, float minDistance, out RaycastHit hit)
    {
        hit = default;
        Bounds bounds = skin.bounds;
        bounds.Expand(0.3f);
        if (!bounds.IntersectRay(ray, out float near) || near > range) return false;

        BakePose();
        Matrix4x4 toLocal = skin.transform.worldToLocalMatrix;
        Vector3 from = toLocal.MultiplyPoint3x4(ray.origin), way = toLocal.MultiplyVector(ray.direction);      // way의 길이를 그대로 두면 거리가 월드 기준이 된다
        int triangle = Trace(from, way, minDistance, out float distance);
        Vector3 point, normal;
        if (triangle >= 0)
        {
            point = ray.GetPoint(distance);
            normal = NormalOf(triangle);
        }
        else
        {
            if (!solid.Raycast(ray, out RaycastHit _, range)) return false;
            int vertex = Closest(from, way, minDistance, out distance);
            if (vertex < 0) return false;
            triangle = TriangleOf(vertex);
            point = skin.transform.TransformPoint(points[vertex]);
            normal = NormalOf(triangle);
            if (Vector3.Dot(normal, ray.direction) > 0f) normal = -ray.direction;
        }
        if (distance > range) return false;

        // 충돌체를 담은 RaycastHit는 물리에서만 얻을 수 있으므로, 한 번 맞힌 뒤 자리를 고친다
        Vector3 middle = solid.bounds.center;
        if (!solid.Raycast(new Ray(middle - ray.direction * 4f, ray.direction), out hit, 8f)) return false;
        hit.point = point;
        hit.normal = normal;
        hit.distance = distance;
        lastTriangle = triangle;
        return true;
    }

    void BakePose()
    {
        if (poseFrame == Time.frameCount) return;
        poseFrame = Time.frameCount;
        skin.BakeMesh(pose, true);
        pose.GetVertices(points);
    }

    int Trace(Vector3 from, Vector3 way, float minDistance, out float nearest)
    {
        nearest = float.MaxValue;
        int found = -1;
        int[] triangles = model.triangles;
        for (int i = 0; i < triangles.Length; i += 3)
        {
            Vector3 a = points[triangles[i]], ab = points[triangles[i + 1]] - a, ac = points[triangles[i + 2]] - a;
            Vector3 p = Vector3.Cross(way, ac);
            float det = Vector3.Dot(ab, p);
            if (det < 1e-12f) continue;                      // 뒷면이거나 나란하다
            Vector3 s = from - a;
            float u = Vector3.Dot(s, p);
            if (u < 0f || u > det) continue;
            Vector3 q = Vector3.Cross(s, ab);
            float v = Vector3.Dot(way, q);
            if (v < 0f || u + v > det) continue;
            float distance = Vector3.Dot(ac, q) / det;
            if (distance < minDistance || distance >= nearest) continue;
            nearest = distance;
            found = i;
        }
        return found;
    }

    // 총알이 지나간 선에 가장 가까운 꼭짓점
    int Closest(Vector3 from, Vector3 way, float minDistance, out float along)
    {
        int found = -1;
        float best = Generous * Generous, length = way.sqrMagnitude;
        along = 0f;
        for (int i = 0; i < points.Count; i++)
        {
            float t = Vector3.Dot(points[i] - from, way) / length;
            if (t < minDistance) continue;
            float miss = (from + way * t - points[i]).sqrMagnitude / length;
            if (miss >= best) continue;
            best = miss;
            along = t;
            found = i;
        }
        return found;
    }

    int TriangleOf(int vertex)
    {
        int[] triangles = model.triangles;
        for (int i = 0; i < triangles.Length; i++)
            if (triangles[i] == vertex) return i / 3 * 3;
        return 0;
    }

    Vector3 NormalOf(int triangle)
    {
        int[] t = model.triangles;
        Vector3 a = points[t[triangle]];
        return skin.transform.TransformDirection(Vector3.Cross(points[t[triangle + 1]] - a, points[t[triangle + 2]] - a)).normalized;
    }

    // ---- 상처 ----
    /// <summary>TryHit로 찾은 자리가 총알에 뚫린다.</summary>
    public void Strike(RaycastHit hit, Vector3 direction) => Open(lastTriangle, hit.point, hit.normal, direction, false);

    /// <summary>from에서 휘두른 칼에 베인다.</summary>
    public void Slash(Vector3 from)
    {
        if (!enabled) return;
        Vector3 middle = skin.bounds.center;
        var ray = new Ray(from, (middle + Vector3.up * 0.08f - from).normalized);
        if (Raycast(ray, 10f, 0f, out RaycastHit hit)) Open(lastTriangle, hit.point, hit.normal, ray.direction, true);
    }

    void Open(int triangle, Vector3 point, Vector3 normal, Vector3 direction, bool slash)
    {
        BakePose();
        int bone = BoneOf(model.triangles[triangle]);
        var wound = new Wound
        {
            part = parts[bone], right = rights[bone], point = point, normal = normal, direction = direction,
            bone = bones[bone], place = bones[bone].InverseTransformPoint(point), outward = bones[bone].InverseTransformDirection(normal),
        };
        bool limb = wound.part == Part.Arm || wound.part == Part.Leg;
        if (slash) Juice.Squirt(Kind, point + normal * 0.02f, (normal + transform.right * 0.5f).normalized, 0.7f, new Vector2(0.7f, 3f), 24);
        else Juice.Burst(Kind, point, normal, Exit(point, direction), direction, limb ? 0.7f : 1f);

        if (patches.Count >= MaxPatches) Remove(0);
        patches.Add(new Patch { wound = wound, view = MakePatch(wound, bone, slash), born = Time.time, nextDrip = Time.time + 0.15f, strength = limb ? 0.75f : 1f });
        Struck?.Invoke(wound);
    }

    // 총알이 몸을 빠져나온 곳
    Vector3 Exit(Vector3 point, Vector3 direction)
    {
        Matrix4x4 toLocal = skin.transform.worldToLocalMatrix;
        const float Through = 1f;                            // 뒤에서 거꾸로 재면 나온 자리가 먼저 맞는다
        Vector3 back = toLocal.MultiplyPoint3x4(point + direction * Through), way = toLocal.MultiplyVector(-direction);
        return Trace(back, way, 0f, out float distance) >= 0 && distance < Through ? point + direction * (Through - distance) : point;
    }

    int BoneOf(int vertex)
    {
        BoneWeight weight = model.weights[vertex];
        return weight.boneIndex0;                            // 가장 큰 무게가 앞에 있다
    }

    // 상처 둘레의 살갗을 떼어 그림을 입힌 얇은 막. 원래 뼈에 묶여 있어 몸과 함께 움직인다
    SkinnedMeshRenderer MakePatch(Wound wound, int woundBone, bool slash)
    {
        Vector3 down = Vector3.down, side = Vector3.Cross(wound.normal, down);
        if (side.sqrMagnitude < 0.05f) side = Vector3.Cross(wound.normal, transform.forward);      // 위나 아래를 보는 면
        side.Normalize();
        if (Mathf.Abs(wound.normal.y) > 0.75f) down = Vector3.Cross(side, wound.normal).normalized;
        if (down.y > 0f) down = -down;
        Vector2 spot = slash ? SlashSpot : HoleSpot;
        float left = slash ? 0.25f : 0f;
        bool limb = wound.part == Part.Arm || wound.part == Part.Leg;

        var index = new Dictionary<int, int>();
        var source = new List<int>();
        var triangles = new List<int>();
        var uvs = new List<Vector2>();
        Transform frame = skin.transform;
        int[] skinned = model.triangles;
        for (int i = 0; i < skinned.Length; i += 3)
        {
            int bone = BoneOf(skinned[i]);
            if (limb ? parts[bone] != wound.part || rights[bone] != wound.right : parts[bone] == Part.Arm || parts[bone] == Part.Leg) continue;
            Vector3 a = frame.TransformPoint(points[skinned[i]]) - wound.point;
            float fall = Vector3.Dot(a, down), across = Vector3.Dot(a, side), depth = Vector3.Dot(a, wound.normal);
            if (fall < -0.16f || fall > PatchHigh || Mathf.Abs(across) > PatchWide * 0.6f || depth > 0.14f || depth < -0.3f) continue;
            if (Vector3.Dot(NormalOf(i), wound.normal) < -0.15f) continue;
            for (int k = 0; k < 3; k++)
            {
                int vertex = skinned[i + k];
                if (!index.TryGetValue(vertex, out int made))
                {
                    index[vertex] = made = source.Count;
                    source.Add(vertex);
                    Vector3 p = frame.TransformPoint(points[vertex]) - wound.point;
                    // 한 칸을 벗어나면 옆 그림이 나오므로 가장자리(비어 있음)에서 멈춘다
                    float u = Mathf.Clamp(spot.x + Vector3.Dot(p, side) / PatchWide, 0.005f, 0.995f), v = Mathf.Clamp(1f - spot.y - Vector3.Dot(p, down) / PatchHigh, 0.003f, 0.997f);
                    uvs.Add(new Vector2(left + u * 0.25f, v));
                }
                triangles.Add(made);
            }
        }
        if (triangles.Count == 0) return null;

        var vertices = new Vector3[source.Count];
        var normals = new Vector3[source.Count];
        var tangents = new Vector4[source.Count];
        var weights = new BoneWeight[source.Count];
        for (int i = 0; i < source.Count; i++)
        {
            int vertex = source[i];
            int bone = BoneOf(vertex);
            normals[i] = model.normals[vertex];
            Vector3 along = (bones[bone].localToWorldMatrix * model.bindposes[bone]).inverse.MultiplyVector(side);
            along = Vector3.ProjectOnPlane(along, normals[i]).normalized;
            tangents[i] = new Vector4(along.x, along.y, along.z, -1f);
            vertices[i] = model.vertices[vertex];
            weights[i] = model.weights[vertex];
        }
        // 살갗에서 띄우는 거리는 모델의 단위로 바꾼다
        float unit = (bones[woundBone].localToWorldMatrix * model.bindposes[woundBone]).MultiplyVector(Vector3.up).magnitude;
        for (int i = 0; i < vertices.Length; i++) vertices[i] += normals[i] * ((Offset + 0.0006f * patches.Count) / Mathf.Max(unit, 1e-5f));

        var mesh = new Mesh { name = "Wound", vertices = vertices, normals = normals, tangents = tangents, uv = uvs.ToArray(), boneWeights = weights, bindposes = model.bindposes, triangles = triangles.ToArray() };
        var moves = new Vector3[source.Count];
        for (int s = 0; s < model.shapeNames.Length; s++)
        {
            for (int i = 0; i < moves.Length; i++) moves[i] = model.shapeMoves[s][source[i]];
            mesh.AddBlendShapeFrame(model.shapeNames[s], 100f, moves, null, null);
        }

        var holder = new GameObject("Wound") { layer = skin.gameObject.layer };
        holder.transform.SetParent(skin.transform, false);
        var view = holder.AddComponent<SkinnedMeshRenderer>();
        view.sharedMesh = mesh;
        view.bones = bones;
        view.rootBone = skin.rootBone;
        view.localBounds = skin.localBounds;
        view.sharedMaterial = Juice.MaterialOf(Kind);
        view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Juice.SetWet(view, block, 0f);
        return view;
    }

    void Remove(int index)
    {
        SkinnedMeshRenderer view = patches[index].view;
        if (view != null)
        {
            Destroy(view.sharedMesh);
            Destroy(view.gameObject);
        }
        patches.RemoveAt(index);
    }

    // ---- 흐르기 ----
    void LateUpdate()
    {
        if (Time.deltaTime <= 0f) return;
        for (int i = patches.Count - 1; i >= 0; i--)
        {
            Patch patch = patches[i];
            float age = Time.time - patch.born;
            if (!Dead && age > FadeAfter + FadeTime)
            {
                Remove(i);
                continue;
            }
            if (patch.view != null)
            {
                // 구멍은 바로 뚫리고 흘러내리는 것은 천천히
                float wet = age < FlowTime ? 0.16f + 0.84f * (1f - Mathf.Pow(1f - age / FlowTime, 2f)) : 1f;
                if (!Dead) wet = Mathf.Min(wet, 1f - Mathf.InverseLerp(FadeAfter, FadeAfter + FadeTime, age));
                Juice.SetWet(patch.view, block, wet);
                for (int s = 0; s < model.shapeNames.Length; s++) patch.view.SetBlendShapeWeight(s, skin.GetBlendShapeWeight(s));
            }
            Bleed(patch, age);
        }
    }

    // 처음에는 맥박처럼 뿜고, 점점 뜸하게 떨어진다
    void Bleed(Patch patch, float age)
    {
        if (age > BleedTime || Time.time < patch.nextDrip || patch.wound.bone == null) return;
        Vector3 point = patch.wound.bone.TransformPoint(patch.wound.place), outward = patch.wound.bone.TransformDirection(patch.wound.outward);
        if (age < SpurtTime)
        {
            float force = (1f - age / SpurtTime) * patch.strength;
            patch.nextDrip = Time.time + 0.3f;
            Juice.Squirt(Kind, point + outward * 0.015f, outward, 0.16f, new Vector2(0.5f, 0.6f + 1.4f * force), 2 + Mathf.RoundToInt(5f * force));
            return;
        }
        float late = Mathf.InverseLerp(SpurtTime, BleedTime, age);
        patch.nextDrip = Time.time + Mathf.Lerp(0.28f, 1.8f, late) / patch.strength * UnityEngine.Random.Range(0.7f, 1.3f);
        Vector3 around = UnityEngine.Random.insideUnitSphere * 0.03f;
        Juice.Drip(Kind, point + outward * 0.02f + new Vector3(around.x, -0.02f, around.z), outward * 0.12f, UnityEngine.Random.Range(0.007f, 0.012f));
    }
}
