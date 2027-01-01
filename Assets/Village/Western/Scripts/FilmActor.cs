using UnityEngine;

/// <summary>영화의 구도가 비추는 인물. 눈, 손, 발의 자리와 얼굴이 향한 쪽을 뼈에서 읽는다. 주인공과 주민의 뼈 이름이 같다.</summary>
public class FilmActor
{
    const float EyesBelowBrows = 0.105f;                     // 눈썹 뼈에서 눈까지 내려오는 거리 (키 1배 기준, m)

    const float Girth = 0.72f;                               // 토마토의 몸이 차지하는 반지름 (키 1배 기준, m)

    public readonly Transform Root;
    public readonly Villager Villager;
    readonly Transform body, browL, browR, hand, footL, footR;

    public FilmActor(Transform root)
    {
        Root = root;
        Villager = root.GetComponent<Villager>();
        foreach (Transform bone in root.GetComponentsInChildren<Transform>())
            switch (bone.name)
            {
                case "Body": body = bone; break;
                case "Brow_L": browL = bone; break;
                case "Brow_R": browR = bone; break;
                case "Hand_R": hand = bone; break;
                case "Foot_L": footL = bone; break;
                case "Foot_R": footR = bone; break;
            }
    }

    /// <summary>구도에 필요한 뼈를 모두 찾았는가.</summary>
    public bool Whole => Root != null && body != null && browL != null && browR != null && hand != null && footL != null && footR != null;

    float Scale => Root.lossyScale.y;
    Vector3 Brows => (browL.position + browR.position) * 0.5f;

    public Vector3 Eyes => Brows + Vector3.down * (EyesBelowBrows * Scale);
    public Vector3 Hand => hand.position;
    public Vector3 Middle => body.position + Vector3.up * (0.1f * Scale);
    public Vector3 Boots => (footL.position + footR.position) * 0.5f;
    /// <summary>얼굴이 향한 쪽 (수평, 길이 1).</summary>
    public Vector3 Forward
    {
        get
        {
            // 두 눈썹을 잇는 선에 수직인 쪽. 몸이 앞뒤로 기울어도 흔들리지 않는다
            Vector3 way = Vector3.Cross(browR.position - browL.position, Vector3.up);
            if (way.sqrMagnitude < 0.0001f) return Root.forward;
            return (Vector3.Dot(way, Root.forward) < 0f ? -way : way).normalized;
        }
    }

    /// <summary>eye에서 이 인물이 가려지지 않고 보이는가. other에 가린 것은 치지 않는다.</summary>
    public bool SeenFrom(Vector3 eye, Transform other = null) => InView(eye, Eyes, Root, other) && Clear(eye, Middle, Root, other);

    static readonly RaycastHit[] hits = new RaycastHit[32];

    /// <summary>두 점 사이에 벽이나 물건이 없고, eye가 벽 속에 있지 않은가.</summary>
    public static bool Clear(Vector3 eye, Vector3 to, Transform ignored, Transform alsoIgnored = null)
    {
        Vector3 way = to - eye;
        float length = way.magnitude;
        if (length < 0.05f) return true;
        int count = Physics.RaycastNonAlloc(eye, way / length, hits, length, Physics.AllLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (!Belongs(hits[i].transform, ignored) && !Belongs(hits[i].transform, alsoIgnored)) return false;
        foreach (Collider wall in Physics.OverlapSphere(eye, 0.12f, Physics.AllLayers, QueryTriggerInteraction.Ignore))
            if (!Belongs(wall.transform, ignored) && !Belongs(wall.transform, alsoIgnored)) return false;
        return true;
    }

    /// <summary>벽뿐 아니라 다른 인물의 몸에도 가리지 않는가. 카메라의 자리를 고를 때 쓴다.</summary>
    public static bool InView(Vector3 eye, Vector3 to, Transform ignored, Transform alsoIgnored = null)
    {
        if (!Clear(eye, to, ignored, alsoIgnored)) return false;
        foreach (Villager who in Villager.All)
            if (Blocks(who.transform, eye, to, ignored, alsoIgnored)) return false;
        FilmActor hero = WesternFilm.Now != null ? WesternFilm.Now.Player : null;
        return hero == null || !Blocks(hero.Root, eye, to, ignored, alsoIgnored);
    }

    static bool Blocks(Transform who, Vector3 eye, Vector3 to, Transform ignored, Transform alsoIgnored)
    {
        if (who == ignored || who == alsoIgnored) return false;
        Vector2 from = Flat(eye), way = Flat(to) - from, him = Flat(who.position);
        float along = way.sqrMagnitude > 0.0001f ? Mathf.Clamp01(Vector2.Dot(him - from, way) / way.sqrMagnitude) : 0f;
        return (from + way * along - him).magnitude < Girth * who.lossyScale.y;
    }

    static Vector2 Flat(Vector3 point) => new Vector2(point.x, point.z);

    static bool Belongs(Transform part, Transform owner) => owner != null && part.IsChildOf(owner);
}
