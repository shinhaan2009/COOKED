using UnityEngine;

/// <summary>팬에서 끓는 소스의 표면. 물결이 일고 거품이 부풀었다 터진다. 거품이 터지는 자리는 Popped로 알린다.</summary>
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class SauceBoil : MonoBehaviour
{
    const int Rings = 30, Sides = 72;

    [SerializeField, Min(0.1f)] float radius = 0.69f;
    [SerializeField, Range(4, 60)] int bubbles = 34;
    [Tooltip("큰 거품의 반지름 (m)")]
    [SerializeField] float largest = 0.075f;

    struct Bubble { public Vector2 At; public float Size, Age, Life; }

    /// <summary>끓는 세기. 1이 보통이고, 누르거나 떨어뜨리면 잠깐 커진다.</summary>
    public float Fury { get; set; } = 1f;
    public event System.Action<Vector3, float> Popped;

    Mesh mesh;
    Vector3[] points;
    Bubble[] all;

    void Awake()
    {
        points = new Vector3[Rings * Sides + 1];
        var faces = new int[(Rings - 1) * Sides * 6 + Sides * 3];
        int f = 0;
        for (int s = 0; s < Sides; s++)
        {
            int n = (s + 1) % Sides;
            faces[f++] = 0; faces[f++] = 1 + n; faces[f++] = 1 + s;
            for (int r = 0; r < Rings - 1; r++)
            {
                int a = 1 + r * Sides + s, b = 1 + r * Sides + n;
                faces[f++] = a; faces[f++] = b; faces[f++] = a + Sides;
                faces[f++] = b; faces[f++] = b + Sides; faces[f++] = a + Sides;
            }
        }
        for (int r = 0; r < Rings; r++)
            for (int s = 0; s < Sides; s++)
            {
                float turn = 2f * Mathf.PI * s / Sides, far = radius * (r + 1) / Rings;
                points[1 + r * Sides + s] = new Vector3(Mathf.Cos(turn) * far, 0f, Mathf.Sin(turn) * far);
            }
        mesh = new Mesh { name = "Boiling sauce" };
        mesh.MarkDynamic();
        mesh.vertices = points;
        mesh.triangles = faces;
        mesh.RecalculateNormals();
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(2f * radius, 0.4f, 2f * radius));
        GetComponent<MeshFilter>().sharedMesh = mesh;
        all = new Bubble[bubbles];
        for (int i = 0; i < all.Length; i++)
        {
            all[i] = Fresh();
            all[i].Age = Random.value * all[i].Life;
        }
    }

    void OnDestroy() => Destroy(mesh);

    // 형은 가운데에 있으므로 거품은 가장자리 쪽에 더 많다
    Bubble Fresh()
    {
        float far = radius * Mathf.Sqrt(Random.Range(0.12f, 0.9f)), turn = Random.value * 2f * Mathf.PI;
        return new Bubble { At = new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * far, Size = largest * Random.Range(0.3f, 1f), Life = Random.Range(0.35f, 0.95f) };
    }

    void Update()
    {
        if (Time.deltaTime <= 0f) return;
        Fury = Mathf.MoveTowards(Fury, 1f, Time.deltaTime * 1.2f);
        for (int i = 0; i < all.Length; i++)
        {
            all[i].Age += Time.deltaTime * Fury;
            if (all[i].Age < all[i].Life) continue;
            Popped?.Invoke(transform.TransformPoint(new Vector3(all[i].At.x, all[i].Size, all[i].At.y)), all[i].Size / largest);
            all[i] = Fresh();
        }
        float time = Time.time;
        for (int p = 0; p < points.Length; p++)
        {
            float x = points[p].x, z = points[p].z, y = 0.006f * Fury * (Mathf.Sin(x * 17f + time * 6f) * Mathf.Cos(z * 14f - time * 5f) + Mathf.Sin((x + z) * 9f - time * 7f));
            for (int i = 0; i < all.Length; i++)
            {
                float dx = x - all[i].At.x, dz = z - all[i].At.y, size = all[i].Size * Mathf.Sqrt(all[i].Age / all[i].Life), in2 = size * size - dx * dx - dz * dz;
                if (in2 > 0f) y = Mathf.Max(y, Mathf.Sqrt(in2) * 0.85f);
            }
            points[p].y = y;
        }
        mesh.vertices = points;
        mesh.RecalculateNormals();
    }
}
