using UnityEngine;

/// <summary>
/// 시가 연기를 뿜는 파티클. 생김새는 Create에서 정하고, 언제 얼마나 뿜을지는 부르는 쪽에서 Emit으로 정한다.
/// </summary>
public static class SmokePuffs
{
    /// <param name="growth">사라질 때의 크기가 처음의 몇 배인지</param>
    /// <param name="swirl">연기가 흐트러지는 세기 (m/s)</param>
    public static ParticleSystem Create(string name, Transform parent, Material material, float rise, float drag, float growth, float swirl)
    {
        var holder = new GameObject(name);
        holder.transform.SetParent(parent, false);
        var puffs = holder.AddComponent<ParticleSystem>();
        puffs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = puffs.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.gravityModifier = -rise;
        main.maxParticles = 300;
        var emission = puffs.emission;
        emission.enabled = false;
        var shape = puffs.shape;
        shape.enabled = false;

        var slow = puffs.limitVelocityOverLifetime;
        slow.enabled = true;
        slow.limit = 100f;
        slow.drag = drag;
        slow.multiplyDragByParticleSize = false;

        var noise = puffs.noise;
        noise.enabled = true;
        noise.strength = swirl;
        noise.frequency = 1.6f;
        noise.scrollSpeed = 0.35f;
        noise.octaveCount = 2;
        noise.quality = ParticleSystemNoiseQuality.Medium;

        var turn = puffs.rotationOverLifetime;
        turn.enabled = true;
        turn.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);

        var grow = puffs.sizeOverLifetime;
        grow.enabled = true;
        grow.size = new ParticleSystem.MinMaxCurve(growth, new AnimationCurve(new Keyframe(0f, 1f / growth, 0f, 1.6f), new Keyframe(1f, 1f, 0.3f, 0f)));

        var fade = puffs.colorOverLifetime;
        fade.enabled = true;
        var alpha = new Gradient();
        alpha.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0.45f, 0.45f), new GradientAlphaKey(0f, 1f) });
        fade.color = alpha;

        // 연기 그림 네 장 가운데 하나를 골라 쓴다
        var sheet = puffs.textureSheetAnimation;
        sheet.enabled = true;
        sheet.numTilesX = sheet.numTilesY = 2;
        sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);
        sheet.frameOverTime = 0f;

        var view = holder.GetComponent<ParticleSystemRenderer>();
        view.sharedMaterial = material;
        view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        view.receiveShadows = false;
        view.sortMode = ParticleSystemSortMode.Distance;
        view.maxParticleSize = 1f;
        puffs.Play();
        return puffs;
    }

    public static void Emit(ParticleSystem puffs, Vector3 position, Vector3 velocity, float size, float life, Color color)
    {
        puffs.Emit(new ParticleSystem.EmitParams
        {
            position = position,
            velocity = velocity,
            startSize = size * Random.Range(0.75f, 1.25f),
            startLifetime = life * Random.Range(0.8f, 1.2f),
            startColor = color,
            rotation = Random.Range(0f, 360f),
        }, 1);
    }
}
