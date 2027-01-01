using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>보안관의 사격 연습. 거리에 늘어놓은 술통 위로 병이 솟았다 사라진다. 빨리, 놓치지 않고 맞힐수록 점수가 커진다.</summary>
public class BottleJob : VillageJob
{
    [SerializeField] GameObject bottle, shard, barrel;

    [Tooltip("쏘는 자리")]
    [SerializeField] Vector3 stand = new Vector3(0f, 0f, -4f);

    [Tooltip("술통을 놓는 자리 (월드의 X, Z)")]
    [SerializeField] Vector2[] barrels = new Vector2[0];

    [Tooltip("시간 (초)")]
    [SerializeField, Min(5f)] float seconds = 45f;

    const int Points = 10, SpeedPoints = 10;
    const float Top = 0.83f;                                 // 술통의 높이 (m)
    const float Slow = 3.4f, Fast = 1.7f;                    // 병이 서 있는 시간: 처음과 가장 어려울 때 (초)

    readonly List<GameObject> props = new List<GameObject>();
    readonly List<GlassBottle> standing = new List<GlassBottle>();

    protected override IEnumerator Prepare()
    {
        yield return Bring(stand, crowd: true);
        foreach (Vector2 spot in barrels)
        {
            GameObject prop = Instantiate(barrel, new Vector3(spot.x, 0f, spot.y), Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), transform);
            var body = prop.AddComponent<CapsuleCollider>();
            body.radius = 0.36f;
            body.height = Top;
            body.center = Vector3.up * (Top * 0.5f);
            props.Add(prop);
        }
    }

    protected override IEnumerator Play()
    {
        Revolver.Shot += OnShot;
        TimeLeft = seconds;
        float next = 0f;
        while (TimeLeft > 0f)
        {
            next -= Time.deltaTime;
            float hard = Mathf.Clamp01(1f - TimeLeft / seconds + Stage * 0.12f);
            int most = hard < 0.3f ? 1 : hard < 0.7f ? 2 : 3;
            if (standing.Count == 0) next = Mathf.Min(next, 0.15f);
            if (next <= 0f && standing.Count < most)
            {
                Raise(Mathf.Lerp(Slow, Fast, hard));
                next = Mathf.Lerp(0.9f, 0.45f, hard);
            }
            yield return null;
        }
    }

    void Raise(float life)
    {
        var free = new List<Vector2>(barrels);
        free.RemoveAll(spot => standing.Exists(b => Mathf.Abs(b.Foot.x - spot.x) < 0.1f && Mathf.Abs(b.Foot.z - spot.y) < 0.1f));
        if (free.Count == 0) return;
        Vector2 place = free[Random.Range(0, free.Count)];
        GlassBottle next = GlassBottle.Make(bottle, shard, new Vector3(place.x, Top, place.y), transform);
        next.Broken += (b, left) =>
        {
            standing.Remove(b);
            Hit(Points + Mathf.RoundToInt(SpeedPoints * left), b.Heart);
        };
        next.Missed += b =>
        {
            standing.Remove(b);
            BreakCombo();
        };
        next.Stand(life);
        standing.Add(next);
    }

    void OnShot(Vector3 from, Vector3 to)
    {
        if (Shootable.LastStruck != Time.frameCount) BreakCombo();
    }

    protected override void CleanUp()
    {
        Revolver.Shot -= OnShot;
        foreach (GlassBottle left in standing) if (left != null) Destroy(left.gameObject);
        standing.Clear();
        foreach (GameObject prop in props) Destroy(prop);
        props.Clear();
    }
}
