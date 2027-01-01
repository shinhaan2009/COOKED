using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 주인공과 주민이 디딘 자리에 흙먼지를 일으키고, 흙길에는 부츠 자국을 남긴다. 자국은 바람에 쓸리듯 천천히 사라진다.
/// 걸음은 발 뼈가 땅에서 멈추는 순간으로 알아내므로, 걷는 동작이나 속도가 바뀌어도 그대로 맞는다.
/// </summary>
[DefaultExecutionOrder(50)]                                 // 발의 자세가 모두 정해진 뒤에 본다
public class StepMarks : MonoBehaviour
{
    [SerializeField] Material printMaterial, puffMaterial;
    [SerializeField, Min(8)] int maxPrints = 260;

    [Tooltip("발자국이 사라지는 데 걸리는 시간 (초)")]
    [SerializeField, Min(1f)] float printTime = 45f;

    [SerializeField] Vector2 printSize = new Vector2(0.16f, 0.31f);
    [SerializeField] Color dustColor = new Color(0.86f, 0.69f, 0.47f, 0.32f);

    static readonly string[] SoftGround = { "V_Street", "V_Ground", "V_Farm", "V_Soil" };
    const float Slowest = 0.15f;                            // 이보다 느리면 걷는 것으로 보지 않는다 (m/s)
    const float Lift = 0.012f;
    const int Steps = 8;                                    // 발자국 그림은 옆으로 8칸이고, 오른쪽 칸일수록 흐리다

    /// <summary>발을 디뎠을 때: 디딘 사람, 흙인지(아니면 마루나 돌), 걷는 속도(m/s). 소리를 내는 쪽이 듣는다.</summary>
    public static event System.Action<Transform, bool, float> Stepped;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear()
    {
        Stepped = null;
        instance = null;
    }

    static StepMarks instance;

    /// <summary>땅에서 흙먼지를 일으킨다. 흙에서 벌레가 솟을 때 쓴다.</summary>
    public static void Kick(Vector3 place, int puffs)
    {
        if (instance == null) return;
        for (int i = 0; i < puffs; i++)
        {
            Vector2 around = Random.insideUnitCircle * 0.9f;
            Color color = instance.dustColor;
            color.a *= 1.6f;
            SmokePuffs.Emit(instance.dust, place + new Vector3(around.x * 0.15f, 0.05f, around.y * 0.15f), new Vector3(around.x, Random.Range(0.4f, 1f), around.y), 0.34f, 0.9f, color);
        }
    }

    class Foot
    {
        public Transform body, bone, toe;
        public bool right, swinging;
        public Vector3 lastBone, lastBody;
        public float pace;
    }

    struct Print { public float born, faint; public bool right; public int step; }

    readonly List<Foot> feet = new List<Foot>();
    Print[] prints;
    Vector3[] corners, normals;
    Vector4[] tangents;
    Vector2[] uvs;
    Mesh shape;
    ParticleSystem dust;
    int next;
    bool moved;
    float nextFade;

    void Awake()
    {
        instance = this;
        prints = new Print[maxPrints];
        corners = new Vector3[maxPrints * 4];
        normals = new Vector3[maxPrints * 4];
        tangents = new Vector4[maxPrints * 4];
        uvs = new Vector2[maxPrints * 4];
        var triangles = new int[maxPrints * 6];
        for (int i = 0; i < maxPrints; i++)
        {
            int v = i * 4, t = i * 6;
            triangles[t] = v; triangles[t + 1] = v + 1; triangles[t + 2] = v + 2;
            triangles[t + 3] = v; triangles[t + 4] = v + 2; triangles[t + 5] = v + 3;
            prints[i].born = -1000f;
        }
        shape = new Mesh { name = "Footprints", vertices = corners, normals = normals, tangents = tangents, uv = uvs, triangles = triangles };
        shape.MarkDynamic();
        shape.bounds = new Bounds(Vector3.zero, Vector3.one * 500f);

        var view = new GameObject("Footprints", typeof(MeshFilter), typeof(MeshRenderer));
        view.transform.SetParent(transform, false);
        view.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        view.GetComponent<MeshFilter>().sharedMesh = shape;
        var renderer = view.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = printMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        VillageWind.IgnoreShots(view);

        dust = SmokePuffs.Create("Step dust", transform, puffMaterial, rise: 0.004f, drag: 2.2f, growth: 2.6f, swirl: 0.12f);
    }

    void OnDestroy() => Destroy(shape);

    void Start()
    {
        var movement = FindAnyObjectByType<TomatoMovement>();
        if (movement != null) Watch(movement.transform);
        foreach (Villager villager in Villager.All) Watch(villager.transform);
    }

    void Watch(Transform body)
    {
        var bones = new Dictionary<string, Transform>();
        foreach (Transform bone in body.GetComponentsInChildren<Transform>()) bones[bone.name] = bone;
        foreach (string side in new[] { "L", "R" })
            if (bones.TryGetValue("Foot_" + side, out Transform foot) && bones.TryGetValue("Toe_" + side, out Transform toe))
                feet.Add(new Foot { body = body, bone = foot, toe = toe, right = side == "R", lastBone = foot.position, lastBody = body.position });
    }

    void LateUpdate()
    {
        if (Time.deltaTime <= 0f) return;
        foreach (Foot foot in feet) Follow(foot);

        if (Time.time > nextFade)
        {
            nextFade = Time.time + 0.25f;
            bool faded = false;
            for (int i = 0; i < maxPrints; i++) faded |= Fade(i);
            if (faded) shape.uv = uvs;
        }
        if (!moved) return;
        moved = false;
        shape.vertices = corners;
        shape.normals = normals;
        shape.tangents = tangents;
        shape.uv = uvs;
    }

    // 든 발은 몸보다 빨리 나아가고, 디딘 발은 땅에 멈춰 있다
    void Follow(Foot foot)
    {
        Vector3 step = foot.bone.position - foot.lastBone, walk = foot.body.position - foot.lastBody;
        foot.lastBone = foot.bone.position;
        foot.lastBody = foot.body.position;
        step.y = walk.y = 0f;
        float speed = walk.magnitude / Time.deltaTime;
        foot.pace = Mathf.Lerp(foot.pace, step.magnitude / Time.deltaTime, 1f - Mathf.Exp(-Time.deltaTime * 40f));
        if (speed < Slowest || speed > 8f) return;
        if (foot.pace > speed * 1.25f) foot.swinging = true;
        else if (foot.swinging && foot.pace < speed * 0.6f)
        {
            foot.swinging = false;
            Plant(foot, speed);
        }
    }

    void Plant(Foot foot, float speed)
    {
        Vector3 along = foot.toe.position - foot.bone.position;
        along.y = 0f;
        if (along.sqrMagnitude < 0.0001f) along = foot.body.forward;
        along.Normalize();
        Vector3 sole = foot.bone.position + along * (printSize.y * 0.28f);
        if (!TryGround(foot.body, sole, out RaycastHit ground)) return;

        bool soft = IsSoft(ShotSurfaces.MaterialAt(ground));
        Stepped?.Invoke(foot.body, soft, speed);
        int puffs = Mathf.RoundToInt((soft ? 2f : 1f) + speed * 1.5f);
        for (int i = 0; i < puffs; i++)
        {
            Color color = dustColor;
            color.a *= (soft ? 1f : 0.4f) * Mathf.Lerp(0.7f, 1.5f, speed / 2f);
            Vector2 around = Random.insideUnitCircle * 0.35f;
            SmokePuffs.Emit(dust, ground.point + Vector3.up * 0.04f, new Vector3(around.x, Random.Range(0.1f, 0.35f), around.y) - along * (0.2f * speed) + VillageWind.Direction * (VillageWind.Strength * 0.7f),
                0.3f, 0.9f, color);
        }
        if (soft) Leave(ground, along, foot.right);
    }

    static bool TryGround(Transform body, Vector3 sole, out RaycastHit ground)
    {
        ground = default;
        bool found = false;
        foreach (RaycastHit hit in Physics.RaycastAll(sole + Vector3.up * 0.4f, Vector3.down, 0.8f, Physics.DefaultRaycastLayers & ~(1 << 30), QueryTriggerInteraction.Ignore))
        {
            if (hit.transform.IsChildOf(body) || (found && hit.distance > ground.distance)) continue;
            ground = hit;
            found = true;
        }
        return found && ground.normal.y > 0.7f;
    }

    static bool IsSoft(Material material)
    {
        if (material == null) return false;
        foreach (string name in SoftGround)
            if (material.name.StartsWith(name)) return true;
        return false;
    }

    void Leave(RaycastHit ground, Vector3 along, bool right)
    {
        Vector3 up = Vector3.ProjectOnPlane(along, ground.normal).normalized * (printSize.y * 0.5f);
        Vector3 side = Vector3.Cross(ground.normal, along).normalized * (printSize.x * 0.5f);
        Vector3 middle = ground.point + ground.normal * Lift;
        int v = next * 4;
        corners[v] = middle - side - up;
        corners[v + 1] = middle - side + up;
        corners[v + 2] = middle + side + up;
        corners[v + 3] = middle + side - up;
        Vector4 tangent = side.normalized * (right ? 1f : -1f);         // 왼발은 그림을 좌우로 뒤집는다
        tangent.w = right ? -1f : 1f;
        for (int i = 0; i < 4; i++) { normals[v + i] = ground.normal; tangents[v + i] = tangent; }
        prints[next] = new Print { born = Time.time, faint = Random.Range(0f, 2f), right = right, step = -1 };
        Fade(next);
        next = (next + 1) % maxPrints;
        moved = true;
    }

    // 오래된 자국일수록 흐린 칸의 그림을 쓰고, 다 사라지면 판을 접는다. 바뀐 것이 있으면 true
    bool Fade(int index)
    {
        Print print = prints[index];
        float age = Mathf.InverseLerp(0.3f, 1f, (Time.time - print.born) / printTime);
        int step = Mathf.Min(Steps, Mathf.FloorToInt(print.faint + age * Steps));
        if (step == print.step) return false;
        prints[index].step = step;
        int v = index * 4;
        if (step == Steps)
        {
            for (int i = 1; i < 4; i++) corners[v + i] = corners[v];
            moved = true;
        }
        else
        {
            float left = (float)step / Steps, edge = (step + 1f) / Steps;
            if (!print.right) (left, edge) = (edge, left);
            uvs[v] = new Vector2(left, 0f); uvs[v + 1] = new Vector2(left, 1f); uvs[v + 2] = new Vector2(edge, 1f); uvs[v + 3] = new Vector2(edge, 0f);
        }
        return true;
    }
}
