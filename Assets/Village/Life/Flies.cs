using UnityEngine;

/// <summary>한곳을 맴도는 파리 떼. 방향을 갑자기 바꾸며 날고, 바람이 세면 낮게 모인다.</summary>
public class Flies : MonoBehaviour
{
    [SerializeField] Material material;
    [SerializeField, Range(1, 40)] int count = 9;
    [SerializeField] Vector3 room = new Vector3(0.7f, 0.45f, 0.6f);

    ParticleSystem flies;
    ParticleSystem.Particle[] all;
    Vector3[] goals;

    void Start()
    {
        flies = new GameObject("Flies").AddComponent<ParticleSystem>();
        flies.transform.SetParent(transform, false);
        flies.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = flies.main;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles = count;
        var emission = flies.emission;
        emission.enabled = false;
        var sheet = flies.textureSheetAnimation;             // 연기 그림 한 칸을 작게 줄여 까만 점으로 쓴다
        sheet.enabled = true;
        sheet.numTilesX = sheet.numTilesY = 2;
        sheet.frameOverTime = 0f;
        var view = flies.GetComponent<ParticleSystemRenderer>();
        view.sharedMaterial = material;
        view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        all = new ParticleSystem.Particle[count];
        goals = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            goals[i] = Somewhere();
            all[i] = new ParticleSystem.Particle
            {
                position = Somewhere(),
                startSize = Random.Range(0.045f, 0.07f),
                startColor = new Color(0.05f, 0.045f, 0.04f, 1f),
                startLifetime = 1e6f,
                remainingLifetime = 1e6f,
            };
        }
        flies.Play();
    }

    Vector3 Somewhere() => new Vector3(Random.Range(-room.x, room.x), Random.Range(0f, room.y) * (1.3f - VillageWind.Strength), Random.Range(-room.z, room.z));

    void Update()
    {
        for (int i = 0; i < count; i++)
        {
            if ((all[i].position - goals[i]).sqrMagnitude < 0.004f || Random.value < Time.deltaTime * 1.5f) goals[i] = Somewhere();
            Vector3 jitter = Random.insideUnitSphere * (0.9f * Time.deltaTime);
            all[i].position = Vector3.MoveTowards(all[i].position, goals[i], (0.6f + i % 4 * 0.25f) * Time.deltaTime) + jitter;
        }
        flies.SetParticles(all, count);
    }
}
