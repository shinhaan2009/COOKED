using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 맞은 몸에서 나오는 과즙(토마토)과 피(사람). 방울이 날아가 떨어진 자리에 자국을 남기고, 상처에서는 아래로 흘러내린다.
/// 그림의 알파에 젖는 순서가 들어 있어, 재질의 _Cutoff를 1에서 Wet으로 내리면 천천히 퍼진다.
/// </summary>
public class Juice : MonoBehaviour
{
    /// <summary>색. 재질은 Resources/Juice에 같은 순서로 있다.</summary>
    public enum Kind { Red, Gold, Green, Blood }

    /// <summary>다 퍼진 상태의 _Cutoff. 재질에 적힌 값과 같다.</summary>
    public const float Wet = 0.12f;

    static readonly string[] Materials = { "Juice_Red", "Juice_Gold", "Juice_Green", "Blood" };
    static readonly Color[] MistColors =
    {
        new Color(0.5f, 0.06f, 0.03f, 0.5f), new Color(0.72f, 0.44f, 0.07f, 0.5f), new Color(0.42f, 0.47f, 0.1f, 0.5f), new Color(0.36f, 0.02f, 0.03f, 0.6f),
    };
    // 그림의 칸. 튄 자국 둘(A, C)과 고인 자국 둘(B, D). 방울과 씨는 A와 B의 한가운데 색을 쓴다
    static readonly Rect[] Splats = { new Rect(0.5f, 0.5f, 0.25f, 0.5f), new Rect(0.75f, 0.5f, 0.25f, 0.5f) };
    static readonly Rect[] Pools = { new Rect(0.5f, 0f, 0.25f, 0.5f), new Rect(0.75f, 0f, 0.25f, 0.5f) };

    const int MaxStains = 220, MaxFalling = 400;
    const float FlightStep = 0.07f, MaxFlight = 1.8f;

    static readonly int CutoffId = Shader.PropertyToID("_Cutoff");
    static Juice instance;

    struct Falling { public float time, size; public Kind kind; public RaycastHit hit; }

    class Stain
    {
        public GameObject view;
        public MeshFilter shape;
        public MeshRenderer renderer;
        public Renderer surface;                             // 자국이 묻은 물체
        public float born, growth;                           // growth가 0이면 다 퍼졌다
    }

    readonly Material[] materials = new Material[Materials.Length];
    readonly ParticleSystem[] drops = new ParticleSystem[Materials.Length], seeds = new ParticleSystem[Materials.Length];
    readonly List<Falling> falling = new List<Falling>();
    readonly List<Stain> stains = new List<Stain>();
    readonly Mesh[] shapes = new Mesh[4];
    Mesh dropShape, seedShape;
    MaterialPropertyBlock block;
    int next;
    float nextCheck;

    static Juice Instance => instance != null ? instance : instance = new GameObject("Juice").AddComponent<Juice>();

    public static Material MaterialOf(Kind kind) => Instance.materials[(int)kind];
    public static Color MistOf(Kind kind) => MistColors[(int)kind];

    void Awake()
    {
        block = new MaterialPropertyBlock();
        for (int i = 0; i < 2; i++)
        {
            shapes[i] = MakeStain(Splats[i]);
            shapes[i + 2] = MakeStain(Pools[i]);
        }
        dropShape = MakeDrop(Pools[0].center, 1.55f, 0.55f);
        seedShape = MakeDrop(Splats[0].center, 1.5f, 0.45f);
        for (int i = 0; i < materials.Length; i++)
        {
            materials[i] = Resources.Load<Material>("Juice/" + Materials[i]);
            drops[i] = MakeParticles(Materials[i] + " drops", dropShape, materials[i], ParticleSystemRenderSpace.Velocity);
            if ((Kind)i != Kind.Blood) seeds[i] = MakeParticles(Materials[i] + " seeds", seedShape, materials[i], ParticleSystemRenderSpace.World);
        }
    }

    void OnDestroy()
    {
        foreach (Mesh shape in shapes) Destroy(shape);
        Destroy(dropShape);
        Destroy(seedShape);
    }

    // ---- 튀기 ----
    /// <summary>총알이 뚫은 자리에서 튄다. 들어간 쪽으로 조금, 총알이 나아간 쪽으로 많이 튄다. exit은 총알이 빠져나온 곳.</summary>
    public static void Burst(Kind kind, Vector3 point, Vector3 normal, Vector3 exit, Vector3 direction, float amount)
    {
        Instance.Spray(kind, point + normal * 0.02f, normal, 0.75f, new Vector2(0.8f, 3.2f), Mathf.RoundToInt(34 * amount));
        Instance.Spray(kind, exit + direction * 0.02f, direction, 0.42f, new Vector2(1.6f, 5.5f), Mathf.RoundToInt(56 * amount));
    }

    /// <summary>direction 쪽으로 방울을 뿜는다. spread가 클수록 넓게 퍼진다.</summary>
    public static void Squirt(Kind kind, Vector3 point, Vector3 direction, float spread, Vector2 speed, int count) =>
        Instance.Spray(kind, point, direction, spread, speed, count);

    /// <summary>한 방울이 떨어진다.</summary>
    public static void Drip(Kind kind, Vector3 point, Vector3 velocity, float size) => Instance.Throw(kind, point, velocity, size, true, false);

    void Spray(Kind kind, Vector3 point, Vector3 direction, float spread, Vector2 speed, int count)
    {
        for (int i = 0; i < count; i++)
        {
            float far = Random.value;
            // 대부분은 잘고 몇 방울만 굵다. 빠른 방울일수록 작다
            Vector3 velocity = (direction + Random.insideUnitSphere * spread).normalized * Mathf.Lerp(speed.x, speed.y, far) + Vector3.up * Random.Range(0f, 0.9f);
            float size = Mathf.Lerp(0.004f, 0.021f, Mathf.Pow(Random.value, 2.8f)) * Mathf.Lerp(1.15f, 0.75f, far);
            bool seed = kind != Kind.Blood && Random.value < 0.09f;
            Throw(kind, point, velocity, seed ? 0.0095f : size, !seed && Random.value < 0.8f, seed);
        }
    }

    // 날아갈 길을 미리 재어, 닿는 순간에 방울이 사라지고 자국이 생기게 한다
    void Throw(Kind kind, Vector3 point, Vector3 velocity, float size, bool stain, bool seed)
    {
        Vector3 from = point, speed = velocity;
        float time = 0f;
        bool landed = false;
        RaycastHit hit = default;
        while (time < MaxFlight && !landed)
        {
            Vector3 step = speed * FlightStep + Physics.gravity * (0.5f * FlightStep * FlightStep);
            float length = step.magnitude;
            landed = ShotSurfaces.TryHitWorld(new Ray(from, step / length), length, out hit);
            time += landed ? FlightStep * hit.distance / length : FlightStep;
            from += step;
            speed += Physics.gravity * FlightStep;
        }
        (seed ? seeds : drops)[(int)kind].Emit(new ParticleSystem.EmitParams
        {
            position = point,
            velocity = velocity,
            startSize = size * 2f,
            startLifetime = seed && landed ? time + 6f : Mathf.Max(time, 0.02f),
            rotation3D = seed ? Random.insideUnitSphere * 180f : Vector3.zero,
        }, 1);
        if (landed && stain && falling.Count < MaxFalling)
            falling.Add(new Falling { time = Time.time + time, size = size * Random.Range(9f, 17f), kind = kind, hit = hit });
    }

    // ---- 자국 ----
    /// <summary>point 아래의 바닥에 고여 천천히 퍼진다.</summary>
    public static void Pool(Kind kind, Vector3 point, float size, float seconds)
    {
        if (ShotSurfaces.TryHitWorld(new Ray(point + Vector3.up * 0.3f, Vector3.down), 2.5f, out RaycastHit ground))
            Instance.Place(kind, ground, size, seconds, true);
    }

    void Place(Kind kind, RaycastHit hit, float size, float growth, bool pool)
    {
        if (hit.collider == null) return;                    // 그 사이에 없어진 물체
        if (!BulletMarks.Fit(hit, size, out Pose pose) && !BulletMarks.Fit(hit, size *= 0.55f, out pose) && !BulletMarks.Fit(hit, size *= 0.5f, out pose)) return;

        Stain stain;
        if (stains.Count < MaxStains)
        {
            stain = new Stain { view = new GameObject("Stain", typeof(MeshFilter), typeof(MeshRenderer)) };
            stain.view.transform.SetParent(transform, false);
            stain.shape = stain.view.GetComponent<MeshFilter>();
            stain.renderer = stain.view.GetComponent<MeshRenderer>();
            stain.renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            stains.Add(stain);
        }
        else
        {
            stain = stains[next];
            next = (next + 1) % MaxStains;
        }
        stain.surface = ShotSurfaces.ViewOf(hit.collider);
        stain.shape.sharedMesh = shapes[(pool ? 2 : 0) + Random.Range(0, 2)];
        stain.renderer.sharedMaterial = materials[(int)kind];
        // 겹친 자국끼리 깜빡이지 않게 높이를 조금씩 다르게 한다
        stain.view.transform.SetPositionAndRotation(pose.position + hit.normal * Random.Range(0.002f, 0.008f), pose.rotation);
        stain.view.transform.localScale = new Vector3(size, size * Random.Range(0.8f, 1.2f), size);
        stain.view.SetActive(true);
        stain.born = Time.time;
        stain.growth = growth;
        Spread(stain);
    }

    void Spread(Stain stain)
    {
        float t = Mathf.Clamp01((Time.time - stain.born) / stain.growth);
        if (t >= 1f)
        {
            stain.growth = 0f;
            stain.renderer.SetPropertyBlock(null);
            return;
        }
        SetWet(stain.renderer, block, Mathf.Sqrt(t));
    }

    /// <summary>그림이 젖은 정도 (0이면 안 보이고, 1이면 다 퍼졌다).</summary>
    public static void SetWet(Renderer renderer, MaterialPropertyBlock block, float amount)
    {
        block.SetFloat(CutoffId, Mathf.Lerp(1.01f, Wet, amount));
        renderer.SetPropertyBlock(block);
    }

    void Update()
    {
        for (int i = falling.Count - 1; i >= 0; i--)
        {
            if (Time.time < falling[i].time) continue;
            Falling drop = falling[i];
            falling[i] = falling[falling.Count - 1];
            falling.RemoveAt(falling.Count - 1);
            Place(drop.kind, drop.hit, drop.size, 0.12f, false);
        }
        foreach (Stain stain in stains)
            if (stain.growth > 0f) Spread(stain);

        // 벽이 화면에서 숨으면 묻은 자국도 숨긴다
        if (Time.time < nextCheck) return;
        nextCheck = Time.time + 0.1f;
        foreach (Stain stain in stains)
        {
            bool visible = stain.surface != null && stain.surface.enabled && stain.surface.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly && stain.surface.gameObject.activeInHierarchy;
            if (stain.view.activeSelf != visible) stain.view.SetActive(visible);
        }
    }

    // ---- 모양 ----
    ParticleSystem MakeParticles(string title, Mesh shape, Material material, ParticleSystemRenderSpace alignment)
    {
        var holder = new GameObject(title);
        holder.transform.SetParent(transform, false);
        var particles = holder.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 1f;
        main.maxParticles = 900;
        main.startRotation3D = true;
        var emission = particles.emission;
        emission.enabled = false;                            // 필요할 때 직접 뿜는다
        var form = particles.shape;
        form.enabled = false;
        if (alignment == ParticleSystemRenderSpace.World)
        {
            // 씨는 땅에 떨어져 잠시 남는다
            var bounce = particles.collision;
            bounce.enabled = true;
            bounce.type = ParticleSystemCollisionType.World;
            bounce.bounce = 0.15f;
            bounce.dampen = 0.7f;
            bounce.collidesWith = Physics.DefaultRaycastLayers & ~(1 << 30);
        }
        var view = holder.GetComponent<ParticleSystemRenderer>();
        view.renderMode = ParticleSystemRenderMode.Mesh;
        view.mesh = shape;
        view.alignment = alignment;
        view.enableGPUInstancing = false;
        view.sharedMaterial = material;
        return particles;
    }

    static Mesh MakeStain(Rect cell)
    {
        var shape = new Mesh
        {
            name = "Juice stain",
            vertices = new[] { new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) },
            uv = new[] { new Vector2(cell.xMin, cell.yMin), new Vector2(cell.xMax, cell.yMin), new Vector2(cell.xMax, cell.yMax), new Vector2(cell.xMin, cell.yMax) },
            normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward },
            triangles = new[] { 0, 2, 1, 0, 3, 2 },
        };
        shape.RecalculateTangents();
        shape.RecalculateBounds();
        return shape;
    }

    // 앞(+Z)이 둥글고 뒤가 가는 지름 1의 방울. 색은 그림의 한 점에서 가져온다
    static Mesh MakeDrop(Vector2 color, float length, float tail)
    {
        const int Rings = 7, Sides = 8;
        var points = new List<Vector3>();
        var triangles = new List<int>();
        for (int r = 0; r <= Rings; r++)
        {
            float a = Mathf.PI * r / Rings, z = Mathf.Cos(a) * 0.5f, wide = Mathf.Sin(a) * 0.5f * (z < 0f ? Mathf.Lerp(1f, tail, -z * 2f) : 1f);
            for (int s = 0; s < Sides; s++)
            {
                float b = 2f * Mathf.PI * s / Sides;
                points.Add(new Vector3(Mathf.Cos(b) * wide, Mathf.Sin(b) * wide, z * length));
                if (r == Rings) continue;
                int p = r * Sides + s, q = r * Sides + (s + 1) % Sides;
                triangles.AddRange(new[] { p, p + Sides, q, q, p + Sides, q + Sides });
            }
        }
        var uvs = new Vector2[points.Count];
        var normals = new Vector3[points.Count];
        var tangents = new Vector4[points.Count];
        for (int i = 0; i < uvs.Length; i++)
        {
            uvs[i] = color;
            normals[i] = new Vector3(points[i].x, points[i].y, points[i].z / (length * length)).normalized;
            Vector3 across = Vector3.Cross(normals[i], Mathf.Abs(normals[i].z) > 0.9f ? Vector3.right : Vector3.forward).normalized;
            tangents[i] = new Vector4(across.x, across.y, across.z, 1f);
        }
        var shape = new Mesh { name = "Juice drop", vertices = points.ToArray(), uv = uvs, normals = normals, tangents = tangents, triangles = triangles.ToArray() };
        shape.RecalculateBounds();
        return shape;
    }
}
