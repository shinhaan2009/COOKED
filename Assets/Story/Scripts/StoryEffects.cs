using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>요리 장면의 김, 튀는 소스, 화면을 덮는 김, 사진기 불빛. 이 물체의 자리가 팬의 바닥 가운데다.</summary>
public class StoryEffects : MonoBehaviour
{
    [SerializeField] Material smoke, sauce;
    [SerializeField] SauceBoil boil;
    [Tooltip("팬 아래의 화덕 불빛")]
    [SerializeField] Light glow;
    [SerializeField] Color steamColor = new Color(1f, 0.94f, 0.88f, 0.10f);

    const float PanHeight = 0.3f, PanRadius = 0.55f;

    ParticleSystem steam, drops;
    Image veil;
    float glowPower;

    void Awake()
    {
        steam = Make("Steam", smoke, 240);
        var renderer = steam.GetComponent<ParticleSystemRenderer>();
        renderer.sortMode = ParticleSystemSortMode.Distance;
        var grow = steam.sizeOverLifetime;
        grow.enabled = true;
        grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.4f, 1f, 1.8f));
        var fade = steam.colorOverLifetime;
        fade.enabled = true;
        var alpha = new Gradient();
        alpha.SetKeys(new[] { new GradientColorKey(Color.white, 0f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
        fade.color = alpha;
        var spin = steam.rotationOverLifetime;
        spin.enabled = true;
        spin.z = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);

        drops = Make("Sauce drops", sauce, 300);
        renderer = drops.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
        var main = drops.main;
        main.gravityModifier = 1f;
        var shrink = drops.sizeOverLifetime;
        shrink.enabled = true;
        shrink.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0.6f, 1f, 1f, 0.1f));
        if (glow != null) glowPower = glow.intensity;
        if (boil != null) boil.Popped += OnPopped;
    }

    ParticleSystem Make(string label, Material material, int most)
    {
        var made = new GameObject(label).AddComponent<ParticleSystem>();
        made.transform.SetParent(transform, false);
        var main = made.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = most;
        main.playOnAwake = false;
        var emission = made.emission;
        emission.enabled = false;
        var shape = made.shape;
        shape.enabled = false;
        made.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
        return made;
    }

    float nextSteam;
    void Update()
    {
        if (boil == null || !boil.gameObject.activeInHierarchy) return;
        if (glow != null) glow.intensity = glowPower * (0.85f + 0.3f * Mathf.PerlinNoise(Time.time * 5f, 2f)) * Mathf.Lerp(1f, boil.Fury, 0.3f);
        for (nextSteam -= Time.deltaTime * boil.Fury; nextSteam < 0f; nextSteam += 0.07f)
        {
            float turn = Random.value * 2f * Mathf.PI;
            Puff(transform.position + new Vector3(Mathf.Cos(turn) * PanRadius, PanHeight, Mathf.Sin(turn) * PanRadius), new Vector3(0f, Random.Range(0.35f, 0.7f), 0f), Random.Range(0.25f, 0.5f), 1f);
        }
    }

    void OnPopped(Vector3 at, float size)
    {
        if (size > 0.45f) Splash(at, 0.9f, 3, 0.35f);
    }

    void Puff(Vector3 at, Vector3 way, float size, float thick)
    {
        Color color = steamColor;
        color.a *= thick;
        steam.Emit(new ParticleSystem.EmitParams { position = at, velocity = way, startSize = size, startLifetime = Random.Range(1.1f, 2f), startColor = color, rotation = Random.Range(0f, 360f) }, 1);
    }

    /// <summary>한꺼번에 뿜는 김.</summary>
    public void Steam(Vector3 at, int count, float speed, float size, float thick = 2f)
    {
        for (int i = 0; i < count; i++)
        {
            Vector3 way = Random.onUnitSphere;
            way.y = Mathf.Abs(way.y) + 0.5f;
            Puff(at + Random.insideUnitSphere * 0.25f, way.normalized * (speed * Random.Range(0.5f, 1f)), size * Random.Range(0.7f, 1.3f), thick);
        }
    }

    /// <summary>at에서 사방으로 튀는 소스 방울. size 1이면 지름 3 cm 안팎이다.</summary>
    public void Splash(Vector3 at, float speed, int count, float size = 1f)
    {
        for (int i = 0; i < count; i++)
        {
            Vector3 way = Random.insideUnitSphere;
            way.y = Mathf.Abs(way.y) + 0.45f;
            drops.Emit(new ParticleSystem.EmitParams { position = at + Random.insideUnitSphere * 0.05f, velocity = way * speed, startSize = Random.Range(0.012f, 0.045f) * size, startLifetime = Random.Range(0.35f, 0.75f), startColor = Color.white }, 1);
        }
    }

    /// <summary>화면을 color로 덮는다. full까지 짙어진 뒤 change를 부르고 다시 걷힌다.</summary>
    public IEnumerator Cover(Color color, float rise, float hold, float fall, System.Action change = null)
    {
        if (veil == null) MakeVeil();
        veil.enabled = true;
        for (float t = 0f; t < 1f && rise > 0f; t += Time.deltaTime / rise) { Paint(color, Mathf.SmoothStep(0f, 1f, t)); yield return null; }
        Paint(color, 1f);
        change?.Invoke();
        yield return new WaitForSeconds(hold);
        for (float t = 0f; t < 1f; t += Time.deltaTime / fall) { Paint(color, 1f - Mathf.SmoothStep(0f, 1f, t)); yield return null; }
        veil.enabled = false;
    }

    void Paint(Color color, float alpha) => veil.color = new Color(color.r, color.g, color.b, color.a * alpha);

    void MakeVeil()
    {
        var canvas = new GameObject("Steam veil", typeof(Canvas)).GetComponent<Canvas>();
        canvas.transform.SetParent(transform, false);
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 24;                            // 영화 띠(25)와 대화창(30)보다 아래
        veil = StoryScreen.AddImage("Veil", canvas.transform, null, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
        veil.rectTransform.anchorMax = Vector2.one;
    }
}
