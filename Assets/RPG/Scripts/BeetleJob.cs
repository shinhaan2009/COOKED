using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 비료 장수의 해충 잡기. 길 양옆의 당근밭과 양배추밭에서 플레이어 가까이로 잎벌레가 줄지어 솟는다. 고랑을 달리며 밟아 잡는다.
/// 두면 작물을 먹고 뚱뚱해져 덤비는데, 총으로 뒤집은 뒤에 밟으면 점수가 크다. 총소리는 작은 벌레를 숨게 하므로 멀리서 쏘기만 해서는 벌지 못한다.
/// </summary>
public class BeetleJob : VillageJob
{
    [SerializeField] GameObject body, wing, leg;

    [Tooltip("시작하는 자리")]
    [SerializeField] Vector3 stand = new Vector3(0f, 0f, 33f);

    [Tooltip("첫 고랑의 가운데에서의 거리, 고랑의 간격 (m), 쓰는 고랑의 수")]
    [SerializeField] float firstFurrow = 4.95f, furrowGap = 0.9f;
    [SerializeField, Min(1)] int furrows = 7;

    [Tooltip("벌레가 솟는 고랑의 Z 범위 (m)")]
    [SerializeField] Vector2 field = new Vector2(31.6f, 37f);

    const float Seconds = 60f;
    const int Crops = 10, Points = 10, FatPoints = 40, ShotPoints = 5, CropPoints = 15;
    const float Spacing = 0.95f;                             // 한 줄로 솟는 벌레의 간격 (m)
    const float Near = 2.2f, Far = 10f;                       // 솟는 자리와 플레이어의 거리 (m)
    const float OtherSide = 0.4f;                            // 길 건너 밭에서 솟을 확률
    const float Earshot = 14f, ShoveSpeed = 6f, ShoveTime = 0.22f;
    const float HintGap = 1.5f;                              // 겹쳐 뜨지 않게 알림 사이에 두는 시간 (초)
    const int Most = 14;                                     // 한꺼번에 있을 수 있는 벌레의 수
    const int Hints = 2;                                     // 뚱뚱한 벌레를 잡는 법을 알려 주는 횟수

    readonly List<Beetle> beetles = new List<Beetle>();
    int crops, fatHints, flipHints;
    float lastWarning;
    bool listening;

    protected override IEnumerator Prepare()
    {
        yield return Bring(stand, 2.5f);
    }

    protected override IEnumerator Play()
    {
        crops = Crops;
        fatHints = flipHints = 0;
        TimeLeft = Seconds;
        listening = true;
        Revolver.Shot += OnShot;
        ShowCrops();
        float wait = 0f;
        while (TimeLeft > 0f && crops > 0)
        {
            wait -= Time.deltaTime;
            if ((wait <= 0f && beetles.Count < Most) || beetles.Count == 0)
            {
                float late = 1f - TimeLeft / Seconds;
                Release(Mathf.Min(5, 2 + Mathf.FloorToInt(late * 2.5f + Random.value) + Stage / 3));
                wait = Mathf.Lerp(3.4f, 1.9f, late) * Mathf.Pow(0.95f, Stage);
            }
            yield return null;
        }
        Add(crops * CropPoints);
        for (float t = 0f; t < 0.8f; t += Time.deltaTime) yield return null;
    }

    // 한 고랑에 줄지어 솟는다. 고랑을 따라 달리면 한 번에 밟을 수 있다
    void Release(int count)
    {
        Vector3 at = Player.position;
        float x = 0f, z = 0f, length = (count - 1) * Spacing;
        for (int tries = 0; tries < 12; tries++)
        {
            float side = at.x < 0f ? -1f : 1f;
            if (Mathf.Abs(at.x) < 2f ? Random.value < 0.5f : Random.value < OtherSide) side = -side;
            x = side * (firstFurrow + furrowGap * Random.Range(0, furrows));
            z = Random.Range(field.x, field.y - length);
            float apart = new Vector2(x - at.x, z + length * 0.5f - at.z).magnitude;
            if (apart > Near && apart < Far) break;
        }
        float eatTime = Mathf.Max(4.5f, 7f - Stage * 0.35f), speed = Mathf.Min(2.1f, 1.6f + Stage * 0.07f);
        for (int i = 0; i < count; i++)
        {
            Beetle next = Beetle.Make(body, wing, leg, new Vector3(x, at.y, z + i * Spacing), field, eatTime * Random.Range(0.9f, 1.15f), speed, Player, transform);
            next.Stomped += OnStomped;
            next.Shot += OnShotDead;
            next.Fattened += OnFattened;
            next.Flipped += OnFlipped;
            next.Rammed += OnRammed;
            beetles.Add(next);
        }
    }

    void OnStomped(Beetle beetle)
    {
        beetles.Remove(beetle);
        CameraKick.Add(Camera.main, beetle.Fat ? 0.9f : 0.35f);
        Hit(beetle.Fat ? FatPoints : Points, beetle.Heart);
    }

    void OnShotDead(Beetle beetle)
    {
        beetles.Remove(beetle);
        Add(ShotPoints);
        Screen.Pop(beetle.Heart, "+" + ShotPoints);
    }

    void OnFattened(Beetle beetle)
    {
        crops = Mathf.Max(0, crops - 1);
        BreakCombo();
        ShowCrops();
        if (Time.time < lastWarning + HintGap) return;
        lastWarning = Time.time;
        Screen.Pop(beetle.Heart, Language.Of(fatHints++ < Hints ? "Too fat to stomp! Shoot it" : "Crop eaten"), true);
    }

    void OnFlipped(Beetle beetle)
    {
        if (flipHints++ < Hints) Screen.Pop(beetle.Heart, Language.Of("Now stomp it!"));
    }

    void OnRammed(Beetle beetle)
    {
        BreakCombo();
        CameraKick.Add(Camera.main, 1.2f);
        Vector3 way = Player.position - beetle.transform.position;
        way.y = 0f;
        StartCoroutine(Shove(way.normalized));
    }

    IEnumerator Shove(Vector3 way)
    {
        var controller = Player.GetComponent<CharacterController>();
        for (float t = 0f; t < ShoveTime; t += Time.deltaTime)
        {
            controller.Move(way * (ShoveSpeed * (1f - t / ShoveTime) * Time.deltaTime));
            yield return null;
        }
    }

    void OnShot(Vector3 muzzle, Vector3 end)
    {
        foreach (Beetle beetle in beetles)
            if (Vector3.Distance(beetle.transform.position, muzzle) < Earshot) beetle.Duck();
    }

    void ShowCrops() => Objectives.Set(string.Format(Language.Of("Stomp the beetles: {0} crops left"), crops));

    protected override void CleanUp()
    {
        if (listening) Revolver.Shot -= OnShot;
        listening = false;
        foreach (Beetle left in beetles) if (left != null) Destroy(left.gameObject);
        beetles.Clear();
        Objectives.Clear();
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        if (listening) Revolver.Shot -= OnShot;
        listening = false;
    }
}
