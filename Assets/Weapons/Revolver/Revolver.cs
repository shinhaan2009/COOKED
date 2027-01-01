using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 싱글 액션 리볼버. Fire를 부르면 총알이 바로 닿는 방식(레이캐스트)으로 쏘고,
/// 공이치기, 방아쇠, 실린더를 움직이며 불꽃, 연기, 소리, 흙먼지를 내고 맞은 곳에 자국을 남긴다.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class Revolver : MonoBehaviour
{
    [Header("쏘기")]
    [Tooltip("다음 발까지 걸리는 시간 (초)")]
    [SerializeField, Min(0.1f)] float cooldown = 0.6f;
    [SerializeField, Min(1f)] float range = 60f;
    [SerializeField] LayerMask hitLayers = Physics.DefaultRaycastLayers;

    [Header("손에 쥐는 위치 (Hand_R 뼈 기준)")]
    [SerializeField] Vector3 gripPosition;
    [SerializeField] Quaternion gripRotation = Quaternion.identity;

    [Header("그림과 소리")]
    [Tooltip("스탯 바의 무기 슬롯에 나오는 그림")]
    [SerializeField] Sprite icon;
    [SerializeField] Material flashMaterial;
    [SerializeField] Material puffMaterial;
    [Tooltip("맞은 곳에 남는 자국")]
    [SerializeField] Material markMaterial;
    [SerializeField] AudioClip shotSound;

    const float FlashTime = 0.05f;
    const float HammerDown = 0.03f;                          // 공이치기가 떨어지는 시간
    const float CockStart = 0.26f, CockEnd = 0.48f;          // 엄지로 다시 젖히는 구간
    const float HammerAngle = -38f, TriggerAngle = 16f, ChamberAngle = -60f;

    Transform cylinder, hammer, trigger, muzzle;
    GameObject flash;
    Light flashLight;
    ParticleSystem smoke, dust;
    Mesh flashMesh;
    AudioSource audioSource;
    float sinceShot = 100f;
    int chamber;

    /// <summary>무언가를 맞혔을 때. 적의 체력을 깎는 코드는 여기에 연결한다.</summary>
    public event Action<RaycastHit> Hit;

    /// <summary>누군가 총을 쏠 때마다: 총구의 위치와 총알이 날아가 멈춘 곳. 총소리에 놀라는 것들이 듣는다.</summary>
    public static event Action<Vector3, Vector3> Shot;

    /// <summary>쏘고 다시 젖히는 빠르기의 배율.</summary>
    public float Haste { get; set; } = 1f;
    public Sprite Icon => icon;
    public bool Ready => sinceShot >= cooldown;

    void Awake()
    {
        var parts = new Dictionary<string, Transform>();
        foreach (Transform part in GetComponentsInChildren<Transform>()) parts[part.name] = part;
        cylinder = parts["Cylinder"];
        hammer = parts["Hammer"];
        trigger = parts["Trigger"];
        muzzle = parts["Muzzle"];

        audioSource = GetComponent<AudioSource>();
        MakeFlash();
        smoke = MakePuffs("Smoke", new Color(0.97f, 0.93f, 0.86f, 0.9f), gravity: -0.03f, drag: 2.5f);
        dust = MakePuffs("Dust", new Color(0.95f, 0.8f, 0.58f, 1f), gravity: 0.12f, drag: 2f);
    }

    void OnDestroy() => Destroy(flashMesh);

    /// <summary>손 뼈에 붙인다.</summary>
    public void AttachTo(Transform hand)
    {
        transform.SetParent(hand, false);
        transform.SetLocalPositionAndRotation(gripPosition, gripRotation);
    }

    /// <summary>direction 쪽으로 한 발 쏜다. owner(쏘는 사람)는 맞지 않는다.</summary>
    public void Fire(Vector3 direction, Transform owner)
    {
        if (!Ready) return;
        sinceShot = 0f;
        chamber = (chamber + 1) % 6;

        flash.transform.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
        flash.transform.localScale = Vector3.one * UnityEngine.Random.Range(0.85f, 1.2f);
        flash.SetActive(true);

        audioSource.pitch = UnityEngine.Random.Range(0.95f, 1.05f);
        audioSource.PlayOneShot(shotSound);

        Vector3 tip = muzzle.position;
        for (int i = 0; i < 14; i++)
            Puff(smoke, tip, direction * UnityEngine.Random.Range(0.2f, 2.2f) + UnityEngine.Random.insideUnitSphere * 0.35f,
                size: UnityEngine.Random.Range(0.12f, 0.3f), life: UnityEngine.Random.Range(0.5f, 1.2f));

        // 총구가 벽 속에 있어도 벽을 맞히도록 손 위치에서부터 잰다
        if (ShotSurfaces.TryHit(new Ray(transform.position, direction), range, hitLayers, owner, 0f, out RaycastHit hit))
        {
            ShotBody flesh = ShotBody.Of(hit.collider);
            if (flesh != null)
            {
                // 몸에 맞으면 흙먼지 대신 과즙이 안개처럼 잠깐 흩어진다
                for (int i = 0; i < 14; i++)
                    Puff(dust, hit.point + hit.normal * 0.03f, hit.normal * UnityEngine.Random.Range(0.2f, 1.3f) + UnityEngine.Random.insideUnitSphere * 0.5f,
                        size: UnityEngine.Random.Range(0.12f, 0.42f), life: UnityEngine.Random.Range(0.2f, 0.55f), Juice.MistOf(flesh.Kind));
                flesh.Strike(hit, direction);
            }
            else
            {
                for (int i = 0; i < 18; i++)
                    Puff(dust, hit.point + hit.normal * 0.03f, hit.normal * UnityEngine.Random.Range(0.3f, 2f) + UnityEngine.Random.insideUnitSphere * 0.6f,
                        size: UnityEngine.Random.Range(0.12f, 0.36f), life: UnityEngine.Random.Range(0.35f, 0.9f));
                BulletMarks.Add(hit, markMaterial);
            }
            Hit?.Invoke(hit);
        }
        Shot?.Invoke(tip, hit.collider != null ? hit.point : tip + direction * range);
    }

    void Update()
    {
        sinceShot += Time.deltaTime * Haste;

        flashLight.intensity = Mathf.Lerp(FlashBrightness, 0f, sinceShot / FlashTime);
        if (sinceShot > FlashTime) flash.SetActive(false);

        // 쏘면 공이치기가 떨어지고, 다시 젖힐 때 실린더가 한 칸 돈다
        float cock = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(CockStart, CockEnd, sinceShot));
        float fall = Mathf.Clamp01(sinceShot / HammerDown);
        hammer.localRotation = Quaternion.Euler(HammerAngle * Mathf.Max(1f - fall, cock), 0f, 0f);
        trigger.localRotation = Quaternion.Euler(TriggerAngle * (1f - Mathf.InverseLerp(0.08f, 0.16f, sinceShot)), 0f, 0f);
        cylinder.localRotation = Quaternion.Euler(0f, 0f, ChamberAngle * (chamber - 1f + cock));
    }

    const float FlashBrightness = 12f;

    void MakeFlash()
    {
        flash = new GameObject("Flash", typeof(MeshFilter), typeof(MeshRenderer), typeof(Light));
        flash.transform.SetParent(muzzle, false);

        // 앞으로 뻗는 불꽃 두 장을 십자로 겹치고, 총구를 덮는 별 모양 한 장을 더한다
        const float length = 0.42f, half = 0.11f, star = 0.15f;
        flashMesh = new Mesh
        {
            name = "Flash",
            vertices = new[]
            {
                new Vector3(-half, 0f, 0f), new Vector3(half, 0f, 0f), new Vector3(half, 0f, length), new Vector3(-half, 0f, length),
                new Vector3(0f, -half, 0f), new Vector3(0f, half, 0f), new Vector3(0f, half, length), new Vector3(0f, -half, length),
                new Vector3(-star, -star, 0.02f), new Vector3(star, -star, 0.02f), new Vector3(star, star, 0.02f), new Vector3(-star, star, 0.02f),
            },
            uv = new[]
            {
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0f),
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            },
            triangles = new[] { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7, 8, 9, 10, 8, 10, 11 },
        };
        flash.GetComponent<MeshFilter>().sharedMesh = flashMesh;
        var view = flash.GetComponent<MeshRenderer>();
        view.sharedMaterial = flashMaterial;
        view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        flashLight = flash.GetComponent<Light>();
        flashLight.type = LightType.Point;
        flashLight.color = new Color(1f, 0.72f, 0.36f);
        flashLight.range = 4f;
        flash.SetActive(false);
    }

    ParticleSystem MakePuffs(string puffName, Color color, float gravity, float drag)
    {
        var holder = new GameObject(puffName);
        holder.transform.SetParent(transform, false);
        var puffs = holder.AddComponent<ParticleSystem>();
        puffs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = puffs.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startColor = color;
        main.gravityModifier = gravity;
        main.maxParticles = 120;
        var emission = puffs.emission;
        emission.enabled = false;                            // Fire에서 직접 뿜는다
        var shape = puffs.shape;
        shape.enabled = false;

        var slow = puffs.limitVelocityOverLifetime;
        slow.enabled = true;
        slow.limit = 100f;
        slow.drag = drag;

        var grow = puffs.sizeOverLifetime;
        grow.enabled = true;
        grow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.35f, 0f, 2.5f), new Keyframe(1f, 1f, 0f, 0f)));

        var fade = puffs.colorOverLifetime;
        fade.enabled = true;
        var alpha = new Gradient();
        alpha.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.6f, 0.35f), new GradientAlphaKey(0f, 1f) });
        fade.color = alpha;

        holder.GetComponent<ParticleSystemRenderer>().sharedMaterial = puffMaterial;
        return puffs;
    }

    static void Puff(ParticleSystem puffs, Vector3 position, Vector3 velocity, float size, float life, Color? color = null)
    {
        puffs.Emit(new ParticleSystem.EmitParams
        {
            startColor = color ?? puffs.main.startColor.color,
            position = position,
            velocity = velocity,
            startSize = size,
            startLifetime = life,
            rotation = UnityEngine.Random.Range(0f, 360f),
        }, 1);
    }
}
