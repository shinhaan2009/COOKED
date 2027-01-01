using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>총알에 맞는 물건. PlayerCombat이 맞힐 때마다 Struck을 부른다.</summary>
public abstract class Shootable : MonoBehaviour
{
    const int Layer = 30;                                    // 총알만 맞는 레이어 (ShotSurfaces). 걷는 데는 걸리지 않는다

    /// <summary>플레이어의 총알이 무언가를 맞힌 마지막 프레임. 빗나갔는지 가리는 데 쓴다.</summary>
    public static int LastStruck { get; private set; } = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear()
    {
        LastStruck = -1;
        for (int other = 0; other < 32; other++) Physics.IgnoreLayerCollision(Layer, other);
    }

    public void Strike(float damage, RaycastHit hit)
    {
        LastStruck = Time.frameCount;
        Struck(damage, hit);
    }

    protected abstract void Struck(float damage, RaycastHit hit);

    /// <summary>맞는 범위를 공으로 정한다. 보이는 것보다 조금 넉넉해야 맞히는 맛이 있다.</summary>
    protected void AddTarget(Vector3 middle, float radius)
    {
        var target = new GameObject("Target") { layer = Layer };
        target.transform.SetParent(transform, false);
        var ball = target.AddComponent<SphereCollider>();
        ball.center = middle;
        ball.radius = radius;
    }
}

/// <summary>부서져 튀는 조각들. 땅에 떨어져 구르다가 사라진다.</summary>
public class Debris : MonoBehaviour
{
    class Piece
    {
        public Transform body;
        public Vector3 velocity, spin;
        public float size;
    }

    const float Life = 2.4f, Shrink = 0.5f, Gravity = 11f;

    readonly List<Piece> pieces = new List<Piece>();
    float ground, age;

    public static Debris At(float ground)
    {
        var debris = new GameObject("Debris").AddComponent<Debris>();
        debris.ground = ground;
        return debris;
    }

    public void Add(GameObject model, Vector3 place, Quaternion turn, Vector3 velocity, float size, bool flipped = false)
    {
        Transform body = Instantiate(model, place, turn, transform).transform;
        body.localScale = new Vector3(flipped ? -size : size, size, size);
        VillageWind.IgnoreShots(body.gameObject);
        pieces.Add(new Piece { body = body, velocity = velocity, spin = UnityEngine.Random.insideUnitSphere * 700f, size = size });
    }

    void Update()
    {
        age += Time.deltaTime;
        if (age > Life)
        {
            Destroy(gameObject);
            return;
        }
        float left = Mathf.InverseLerp(Life, Life - Shrink, age);
        foreach (Piece piece in pieces)
        {
            piece.velocity += Vector3.down * (Gravity * Time.deltaTime);
            Vector3 place = piece.body.position + piece.velocity * Time.deltaTime;
            if (place.y < ground + 0.015f)
            {
                place.y = ground + 0.015f;
                piece.velocity = new Vector3(piece.velocity.x * 0.5f, -piece.velocity.y * 0.3f, piece.velocity.z * 0.5f);
                piece.spin *= 0.4f;
            }
            piece.body.position = place;
            piece.body.Rotate(piece.spin * Time.deltaTime, Space.World);
            Vector3 scale = piece.body.localScale;
            piece.body.localScale = new Vector3(Mathf.Sign(scale.x), 1f, 1f) * (piece.size * Mathf.Max(left, 0.001f));
        }
    }
}
