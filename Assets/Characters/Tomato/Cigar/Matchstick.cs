using UnityEngine;

/// <summary>성냥개비. 원점은 손에 쥐는 끝이고 +Z가 머리 쪽이다.</summary>
public class Matchstick : MonoBehaviour
{
    [Header("손에 쥐는 위치 (Hand_L 뼈 기준)")]
    [SerializeField] Vector3 handPosition;
    [SerializeField] Quaternion handRotation = Quaternion.identity;

    [Header("그림")]
    [SerializeField] Material flameMaterial;
    [SerializeField] Material smokeMaterial;

    const float FlameInterval = 0.012f;
    const float FlareTime = 0.28f;                           // 처음에 확 타오르는 시간
    static readonly Color BurntHead = new Color(0.09f, 0.07f, 0.07f);
    static readonly Color SmokeColor = new Color(0.72f, 0.74f, 0.78f, 0.5f);
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    Transform tip;
    Material head;
    Light flameLight;
    ParticleSystem flame, sparks, smoke;
    bool burning;
    float sinceStrike, sinceDouse = 100f;
    float nextFlame, nextSmoke;

    void Awake()
    {
        foreach (Transform part in GetComponentsInChildren<Transform>())
        {
            if (part.name == "MatchTip") tip = part;
            else if (part.name == "Match_Head") head = part.GetComponent<MeshRenderer>().material;
        }

        flame = MakeFire("Flame", rise: 0.22f, stretch: false);
        sparks = MakeFire("Sparks", rise: -0.5f, stretch: true);
        smoke = SmokePuffs.Create("Smoke", transform, smokeMaterial, rise: 0.04f, drag: 1f, growth: 4f, swirl: 0.12f);

        var shine = new GameObject("FlameLight", typeof(Light));
        shine.transform.SetParent(tip, false);
        shine.transform.localPosition = new Vector3(0f, 0f, 0.02f);
        flameLight = shine.GetComponent<Light>();
        flameLight.type = LightType.Point;
        flameLight.color = new Color(1f, 0.62f, 0.26f);
        flameLight.range = 1.4f;
        flameLight.intensity = 0f;
    }

    void OnDestroy() => Destroy(head);

    public void HoldIn(Transform hand)
    {
        transform.SetParent(hand, false);
        transform.SetLocalPositionAndRotation(handPosition, handRotation);
    }

    public void Strike(Vector3 direction)
    {
        burning = true;
        sinceStrike = 0f;
        float scale = transform.lossyScale.x;
        for (int i = 0; i < 16; i++)
            SmokePuffs.Emit(sparks, tip.position, (direction * Random.Range(0.3f, 1.6f) + Random.insideUnitSphere * 0.7f) * scale, 0.012f * scale, 0.28f, Color.white);
        for (int i = 0; i < 5; i++)
            SmokePuffs.Emit(smoke, tip.position, (Vector3.up * 0.25f + Random.insideUnitSphere * 0.18f) * scale, 0.05f * scale, 1f, SmokeColor);
    }

    public void Douse()
    {
        if (!burning) return;
        burning = false;
        sinceDouse = 0f;
        flameLight.intensity = 0f;
        head.SetColor(BaseColorId, BurntHead);
    }

    public void Drop(Vector3 velocity, Transform owner)
    {
        Douse();
        Discarded.Throw(gameObject, velocity, spin: 1100f, thickness: 0.004f * transform.lossyScale.x, restTime: 4f, owner);
    }

    void LateUpdate()
    {
        float scale = transform.lossyScale.x;
        if (burning)
        {
            sinceStrike += Time.deltaTime;
            float flare = Mathf.Clamp01(1f - sinceStrike / FlareTime);
            flameLight.intensity = (1.5f + 3f * flare) * (0.8f + 0.4f * Mathf.PerlinNoise(Time.time * 11f, 0.7f));
            head.SetColor(BaseColorId, Color.Lerp(Color.white, BurntHead, sinceStrike / 0.6f));

            for (nextFlame += Time.deltaTime; nextFlame > FlameInterval; nextFlame -= FlameInterval)
                SmokePuffs.Emit(flame, tip.position + Random.insideUnitSphere * (0.003f * scale), Vector3.up * ((0.10f + 0.25f * flare) * scale),
                    size: (0.050f + 0.045f * flare) * scale, life: 0.20f, Color.white);
        }

        // 끈 뒤 한동안 연기가 난다
        sinceDouse += Time.deltaTime;
        nextSmoke -= Time.deltaTime;
        if (sinceDouse < 1.4f && nextSmoke <= 0f)
        {
            nextSmoke = 0.05f;
            SmokePuffs.Emit(smoke, tip.position, (Vector3.up * 0.16f + Random.insideUnitSphere * 0.03f) * scale, 0.026f * scale, 1.1f, SmokeColor);
        }
    }

    ParticleSystem MakeFire(string fireName, float rise, bool stretch)
    {
        var holder = new GameObject(fireName);
        holder.transform.SetParent(transform, false);
        var fire = holder.AddComponent<ParticleSystem>();
        fire.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = fire.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.gravityModifier = -rise;
        main.maxParticles = 80;
        var emission = fire.emission;
        emission.enabled = false;
        var shape = fire.shape;
        shape.enabled = false;

        var shrink = fire.sizeOverLifetime;
        shrink.enabled = true;
        shrink.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.15f)));
        var fade = fire.colorOverLifetime;
        fade.enabled = true;
        var tint = new Gradient();
        tint.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.95f, 0.85f), 0f), new GradientColorKey(new Color(1f, 0.45f, 0.18f), 1f) },
            new[] { new GradientAlphaKey(0.55f, 0f), new GradientAlphaKey(0.5f, 0.5f), new GradientAlphaKey(0f, 1f) });
        fade.color = tint;

        var view = holder.GetComponent<ParticleSystemRenderer>();
        view.sharedMaterial = flameMaterial;
        view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        view.receiveShadows = false;
        if (stretch)
        {
            view.renderMode = ParticleSystemRenderMode.Stretch;
            view.velocityScale = 0.03f;
            view.lengthScale = 1.5f;
        }
        else
        {
            // 불꽃 그림은 위아래가 있으므로 돌리지 않는다
            view.alignment = ParticleSystemRenderSpace.View;
        }
        fire.Play();
        return fire;
    }
}
