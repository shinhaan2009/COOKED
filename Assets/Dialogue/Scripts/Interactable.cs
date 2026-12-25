using System.Collections.Generic;
using UnityEngine;

/// <summary>플레이어가 가까이 가서 E 키로 쓰는 것. 안내 표시와 키 입력은 화면(PromptView)이 맡는다.</summary>
public abstract class Interactable : MonoBehaviour
{
    [Tooltip("E 키 옆에 나오는 글")]
    [SerializeField] string prompt = "Talk";

    [Tooltip("이 거리 안에 들어오면 쓸 수 있다 (m)")]
    [SerializeField, Min(0.1f)] float reach = 1.9f;

    [Tooltip("안내가 떠 있는 높이 (m)")]
    [SerializeField] float labelHeight = 1.75f;

    static readonly List<Interactable> all = new List<Interactable>();

    public static IReadOnlyList<Interactable> All => all;
    public string Prompt => prompt;
    public float Reach => reach;
    public Vector3 LabelPoint => transform.position + Vector3.up * labelHeight;
    /// <summary>지금 쓸 수 있는가.</summary>
    public virtual bool Available => true;

    public abstract void Use(Transform player);

    protected virtual void OnEnable()
    {
        all.Add(this);
        _ = StoryScreen.Instance;                           // 안내를 그려 줄 화면을 미리 만든다
    }

    protected virtual void OnDisable() => all.Remove(this);
}
