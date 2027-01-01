using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>사진사의 묘기 사진. 하늘로 던진 병을 떨어지기 전에 쏜다. 세 번 놓치면 끝나고, 갈수록 빨리, 여럿이 날아온다.</summary>
public class TossJob : VillageJob
{
    [SerializeField] GameObject bottle, shard;

    [Tooltip("쏘는 자리")]
    [SerializeField] Vector3 stand = new Vector3(0f, 0f, -8f);

    [Tooltip("병이 나오는 곳까지의 거리 (m)")]
    [SerializeField] Vector2 distance = new Vector2(4.5f, 7.5f);

    const int Points = 10, Lives = 3;
    const float Side = 2.6f;

    readonly List<GlassBottle> flying = new List<GlassBottle>();
    int lost;

    protected override IEnumerator Prepare()
    {
        yield return Bring(stand, crowd: true);
    }

    protected override IEnumerator Play()
    {
        lost = 0;
        for (int round = 0; lost < Lives; round++)
        {
            int hard = round + Stage * 3;
            int count = hard < 5 ? 1 : hard < 14 ? Random.Range(1, 3) : Random.Range(2, 4);
            for (int i = 0; i < count && lost < Lives; i++)
            {
                Throw();
                for (float t = 0f; t < 0.4f; t += Time.deltaTime) yield return null;
            }
            // 모두 깨지거나 떨어진 뒤에 다음 병을 던진다. 어려워지면 겹쳐서 던진다
            float rest = Mathf.Lerp(0.8f, 0.25f, hard / 25f);
            while (flying.Count > (hard > 18 ? 1 : 0) && lost < Lives) yield return null;
            for (float t = 0f; t < rest; t += Time.deltaTime) yield return null;
        }
    }

    void Throw()
    {
        float side = Random.value < 0.5f ? -1f : 1f, away = Random.Range(distance.x, distance.y);
        var from = new Vector3(side * Random.Range(Side * 0.6f, Side), 0.3f, Player.position.z + away);
        GlassBottle next = GlassBottle.Make(bottle, shard, from, transform);
        next.Broken += (b, left) =>
        {
            flying.Remove(b);
            Hit(Points, b.Heart);
        };
        next.Missed += b =>
        {
            flying.Remove(b);
            lost++;
            BreakCombo();
            Screen.Pop(b.Heart, string.Format(Language.Of("Miss {0}/{1}"), lost, Lives), true);
        };
        next.Toss(new Vector3(-side * Random.Range(0.6f, 1.7f), Random.Range(4.6f, 5.6f), Random.Range(-0.3f, 0.3f)), 0f);
        flying.Add(next);
    }

    protected override void CleanUp()
    {
        foreach (GlassBottle left in flying) if (left != null) Destroy(left.gameObject);
        flying.Clear();
    }
}
