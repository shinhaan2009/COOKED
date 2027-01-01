using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// 이발사의 등급 스티커 찾기. 출하할 때 붙이는 등급 스티커가 마을과 농장 곳곳에 숨어 있다.
/// 의뢰를 받지 않아도 주울 수 있고, 주운 것은 다시 나오지 않는다. 이발사는 남은 스티커가 있는 곳을 하나씩 알려 준다.
/// </summary>
public class StickerHunt : VillageJob
{
    [Serializable]
    public class Spot
    {
        [Tooltip("저장하는 이름이자 이발사가 알려 주는 말 (영어. 한국어는 Korean.txt)")]
        public string hint;
        public Vector3 place;
    }

    [SerializeField] GameObject sticker;
    [SerializeField] Spot[] spots = new Spot[0];

    [Tooltip("하나를 주웠을 때, 모두 모았을 때의 경험치와 돈")]
    [SerializeField] Vector2Int each = new Vector2Int(12, 4), all = new Vector2Int(60, 30);

    const float Reach = 0.9f, Spin = 70f, Float = 0.05f;

    Transform[] shown;
    Transform player;

    int FoundCount => Array.FindAll(spots, s => Growth.Found(s.hint)).Length;
    protected override bool Finished => FoundCount == spots.Length;
    protected override string Accept => "Ask for a hint";

    protected override string Facts() => string.Format(Language.Of("Found {0} of {1}"), FoundCount, spots.Length);

    void Start()
    {
        player = FindAnyObjectByType<TomatoMovement>().transform;
        shown = new Transform[spots.Length];
        for (int i = 0; i < spots.Length; i++)
        {
            if (Growth.Found(spots[i].hint)) continue;
            shown[i] = Instantiate(sticker, spots[i].place, Quaternion.identity, transform).transform;
            VillageWind.IgnoreShots(shown[i].gameObject);
        }
    }

    void Update()
    {
        for (int i = 0; i < shown.Length; i++)
        {
            if (shown[i] == null) continue;
            shown[i].SetPositionAndRotation(spots[i].place + Vector3.up * (Float * Mathf.Sin(Time.time * 2f + i)), Quaternion.Euler(0f, Time.time * Spin, 0f));
            Vector3 way = player.position - spots[i].place;
            way.y = 0f;
            if (way.sqrMagnitude < Reach * Reach) Take(i);
        }
    }

    void Take(int i)
    {
        Destroy(shown[i].gameObject);
        shown[i] = null;
        Growth.Find(spots[i].hint);
        JobSounds.Play(JobSounds.Kind.Pickup, spots[i].place);
        Screen.Pop(spots[i].place + Vector3.up * 0.3f, string.Format(Language.Of("Grade sticker {0}/{1}"), FoundCount, spots.Length));
        Growth.Earn(each.x, each.y);
        if (Finished) Growth.Earn(all.x, all.y);
    }

    protected override IEnumerator Work()
    {
        Spot[] left = Array.FindAll(spots, s => !Growth.Found(s.hint));
        yield return Screen.Tell(Language.Of("A hint"), Language.Of(left[UnityEngine.Random.Range(0, left.Length)].hint));
    }

    protected override IEnumerator Play() { yield break; }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        foreach (Spot spot in spots) Gizmos.DrawWireSphere(spot.place, 0.3f);
    }
}
