using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 총에 맞은 곳에 남는 자국. 흙바닥에는 팬 자국, 그 밖의 면에는 구멍이 남는다.
/// 자국은 사라지지 않고, MaxMarks를 넘으면 가장 오래된 것부터 새 자리로 옮긴다.
/// </summary>
public class BulletMarks : MonoBehaviour
{
    const int MaxMarks = 100;
    const float HoleSize = 0.38f, PitSize = 0.28f;           // 자국 그림 한 변의 길이 (m). 그림 가운데의 부서진 부분은 그 3분의 1쯤
    const float Lift = 0.004f;                               // 표면과 겹쳐 깜빡이지 않게 띄우는 거리 (m)
    static readonly string[] SoftMaterials = { "V_Street", "V_Ground", "V_Farm", "V_Soil" };

    struct Mark
    {
        public GameObject view;
        public MeshFilter shape;
        public Renderer surface;     // 자국이 난 물체
    }

    static BulletMarks instance;

    readonly List<Mark> marks = new List<Mark>();
    readonly Mesh[] shapes = new Mesh[4];
    int next;

    /// <summary>hit 자리에 자국을 남긴다. 자국을 붙일 만큼 넓지 않은 곳이나 움직이는 물체에는 남기지 않는다.</summary>
    public static void Add(RaycastHit hit, Material material)
    {
        if (hit.rigidbody != null || hit.collider is CharacterController || hit.collider.GetComponentInParent<Animator>() != null
            || hit.collider.GetComponentInParent<Shootable>() != null) return;
        if (instance == null) instance = new GameObject("Bullet marks").AddComponent<BulletMarks>();
        instance.Place(hit, material);
    }

    void Awake()
    {
        for (int i = 0; i < shapes.Length; i++) shapes[i] = MakeShape(i);
    }

    void OnDestroy()
    {
        foreach (Mesh shape in shapes) Destroy(shape);
    }

    void Place(RaycastHit hit, Material material)
    {
        bool soft = IsSoft(ShotSurfaces.MaterialAt(hit));
        float size = (soft ? PitSize : HoleSize) * Random.Range(0.85f, 1.15f);
        if (!Fit(hit, size, out Pose pose) && !Fit(hit, size *= 0.6f, out pose) && !Fit(hit, size *= 0.6f, out pose)) return;    // 기둥처럼 좁은 곳은 작게

        Mark mark;
        if (marks.Count < MaxMarks)
        {
            mark = new Mark { view = new GameObject("Mark", typeof(MeshFilter), typeof(MeshRenderer)) };
            mark.view.transform.SetParent(transform, false);
            mark.shape = mark.view.GetComponent<MeshFilter>();
            var renderer = mark.view.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            marks.Add(mark);
        }
        else
        {
            mark = marks[next];
        }
        mark.surface = ShotSurfaces.ViewOf(hit.collider);
        mark.shape.sharedMesh = shapes[(soft ? 2 : 0) + Random.Range(0, 2)];
        mark.view.transform.SetPositionAndRotation(pose.position, pose.rotation);
        mark.view.transform.localScale = Vector3.one * size;
        mark.view.SetActive(true);
        marks[next] = mark;
        next = (next + 1) % MaxMarks;
    }

    // 자국의 네 귀퉁이가 모두 같은 표면에 닿는지 보고, 울퉁불퉁한 땅에서는 그 기울기에 맞춘다
    public static bool Fit(RaycastHit hit, float size, out Pose pose)
    {
        Quaternion turn = Quaternion.LookRotation(hit.normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        float reach = size * 0.35f, depth = size * 0.35f;
        Vector3 x = turn * Vector3.right * reach, y = turn * Vector3.up * reach;
        pose = default;
        if (!Touch(hit, x, depth, out Vector3 right) || !Touch(hit, -x, depth, out Vector3 left)
            || !Touch(hit, y, depth, out Vector3 top) || !Touch(hit, -y, depth, out Vector3 bottom)) return false;

        Vector3 normal = Vector3.Cross(top - bottom, left - right).normalized;
        if (Vector3.Dot(normal, hit.normal) < 0f) normal = -normal;
        // 가장 튀어나온 곳에 맞춰 띄워, 자국의 일부가 표면에 묻히지 않게 한다
        float rise = 0f;
        foreach (Vector3 point in new[] { right, left, top, bottom }) rise = Mathf.Max(rise, Vector3.Dot(point - hit.point, normal));
        pose = new Pose(hit.point + normal * (rise + Lift), Quaternion.LookRotation(normal, turn * Vector3.up));
        return true;
    }

    static bool Touch(RaycastHit hit, Vector3 offset, float depth, out Vector3 point)
    {
        bool touched = hit.collider.Raycast(new Ray(hit.point + offset + hit.normal * depth, -hit.normal), out RaycastHit side, depth * 2f);
        point = side.point;
        return touched;
    }

    static bool IsSoft(Material material)
    {
        if (material == null) return false;
        foreach (string name in SoftMaterials)
            if (material.name.StartsWith(name)) return true;
        return false;
    }

    // 물체가 화면에서 숨으면(집의 지붕과 앞벽) 자국도 숨기고, 물체가 없어지면 자국도 없앤다
    void LateUpdate()
    {
        foreach (Mark mark in marks)
        {
            bool visible = mark.surface != null && mark.surface.enabled && mark.surface.gameObject.activeInHierarchy;
            if (mark.view.activeSelf != visible) mark.view.SetActive(visible);
        }
    }

    // 앞(+Z)을 보는 한 변 1m의 판. 그림은 2x2칸이고 0, 1은 구멍(위), 2, 3은 팬 자국(아래)
    static Mesh MakeShape(int index)
    {
        float u = index % 2 * 0.5f, v = index < 2 ? 0.5f : 0f;
        var shape = new Mesh
        {
            name = "Bullet mark",
            vertices = new[] { new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) },
            uv = new[] { new Vector2(u, v), new Vector2(u + 0.5f, v), new Vector2(u + 0.5f, v + 0.5f), new Vector2(u, v + 0.5f) },
            normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward },
            triangles = new[] { 0, 2, 1, 0, 3, 2 },
        };
        shape.RecalculateTangents();
        shape.RecalculateBounds();
        return shape;
    }
}
