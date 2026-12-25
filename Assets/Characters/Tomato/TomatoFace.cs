using UnityEngine;

/// <summary>
/// 토마토의 표정. Tomato.fbx의 블렌드셰이프(정점의 다른 위치)를 섞어 부드럽게 바꾼다.
/// 다른 스크립트에서는 Show(표정, 유지 시간)을 부른다. 시가를 피우는 동안에는 PlayerCigar의 단계에 맞는 표정이 앞선다.
/// </summary>
public class TomatoFace : MonoBehaviour
{
    public enum Expression { Neutral, Smile, Smirk, Angry, Surprised, Sad, Pain }

    [Tooltip("평소 표정. 플레이 중에 바꾸면 바로 보인다")]
    [SerializeField] Expression expression = Expression.Neutral;

    [Tooltip("표정이 바뀌는 데 걸리는 시간 (초)")]
    [SerializeField, Min(0.01f)] float changeTime = 0.16f;

    [Tooltip("눈을 깜박이는 간격 (초). 이 사이에서 무작위로 정한다")]
    [SerializeField] Vector2 blinkInterval = new Vector2(2.5f, 6f);

    // 블렌드셰이프 이름과, 그 표정에서 눈을 마저 감는 데 필요한 깜박임의 세기 (0이면 깜박이지 않는다)
    static readonly (string name, float blink)[] Shapes =
    {
        ("Smile", 0.80f), ("Smirk", 0.75f), ("Angry", 0.80f), ("Surprised", 0f), ("Sad", 0.80f), ("Pain", 0f),
        ("CigarHold", 0.50f), ("CigarInhale", 0.35f), ("CigarExhale", 0.20f), ("CigarBlow", 0.20f),
    };
    const int FirstSmoke = 6;                                // CigarHold의 순서
    const float BlinkClose = 0.07f, BlinkHold = 0.04f, BlinkOpen = 0.11f;

    SkinnedMeshRenderer face;
    PlayerCigar cigar;
    readonly int[] ids = new int[Shapes.Length];
    readonly float[] weights = new float[Shapes.Length];
    int blinkId;
    Expression shown;
    float shownUntil = -1f;
    float nextBlink;

    /// <summary>평소 표정을 바꾼다.</summary>
    public Expression Resting { get => expression; set => expression = value; }

    /// <summary>표정을 잠시 짓고 평소 표정으로 돌아온다.</summary>
    public void Show(Expression what, float seconds)
    {
        shown = what;
        shownUntil = Time.time + seconds;
    }

    void Awake()
    {
        cigar = GetComponent<PlayerCigar>();
        foreach (var skin in GetComponentsInChildren<SkinnedMeshRenderer>())
            if (skin.sharedMesh.blendShapeCount > 0) face = skin;
        if (face == null)
        {
            Debug.LogWarning("표정 블렌드셰이프가 있는 메시를 찾지 못했습니다.", this);
            enabled = false;
            return;
        }
        for (int i = 0; i < ids.Length; i++) ids[i] = Find(Shapes[i].name);
        blinkId = Find("Blink");
        nextBlink = Time.time + Random.Range(blinkInterval.x, blinkInterval.y);
    }

    int Find(string shape)
    {
        Mesh mesh = face.sharedMesh;
        for (int i = 0; i < mesh.blendShapeCount; i++)
        {
            string name = mesh.GetBlendShapeName(i);
            if (name == shape || name.EndsWith("." + shape)) return i;
        }
        Debug.LogWarning($"블렌드셰이프 {shape}이(가) 없습니다.", this);
        return -1;
    }

    void LateUpdate()
    {
        int target = Target();
        float room = 1f;
        for (int i = 0; i < weights.Length; i++)
        {
            weights[i] = Mathf.MoveTowards(weights[i], i == target ? 1f : 0f, Time.deltaTime / changeTime);
            Set(ids[i], weights[i]);
            room -= weights[i] * (1f - Shapes[i].blink);
        }
        Set(blinkId, Blink() * Mathf.Clamp01(room));
    }

    // 지금 지을 표정의 순서. 기본 표정이면 -1
    int Target()
    {
        if (cigar != null && cigar.Phase != PlayerCigar.SmokePhase.None) return FirstSmoke + (int)cigar.Phase - 1;
        return (int)(Time.time < shownUntil ? shown : expression) - 1;
    }

    // 감은 정도 (0~1)
    float Blink()
    {
        float time = Time.time - nextBlink;
        if (time < 0f) return 0f;
        if (time < BlinkClose) return time / BlinkClose;
        time -= BlinkClose + BlinkHold;
        if (time < 0f) return 1f;
        if (time < BlinkOpen) return 1f - time / BlinkOpen;
        nextBlink = Time.time + Random.Range(blinkInterval.x, blinkInterval.y);
        return 0f;
    }

    void Set(int id, float weight)
    {
        if (id >= 0) face.SetBlendShapeWeight(id, weight * 100f);
    }
}
