using UnityEngine;

/// <summary>
/// 총을 쏠 때 화면이 위로 튀었다가 돌아오게 한다.
/// 그리기 직전에만 카메라를 움직이고 다음 프레임이 시작되면 되돌려서, 카메라 이동이나 커서 조준에는 영향이 없다.
/// </summary>
[DefaultExecutionOrder(-100)]
public class CameraKick : MonoBehaviour
{
    const float Peak = 0.05f;                                // 가장 크게 튀는 때 (초)
    const float ShakeRate = 13f, ShakeFade = 0.1f;           // 떨림의 빠르기 (회/초), 잦아드는 시간 (초)
    const float Length = 0.6f;
    const float PushPerDegree = 0.045f;                      // 1도에 뒤로 밀리는 거리 (m)

    float strength;                                          // 튀는 각도
    float side = 1f;                                         // 이번에 기우는 쪽
    float age = Length;
    bool applied;
    Vector3 restPosition;
    Quaternion restRotation;

    /// <summary>view를 degrees만큼 위로 튀게 한다.</summary>
    public static void Add(Camera view, float degrees)
    {
        if (view == null) return;
        if (!view.TryGetComponent(out CameraKick kick)) kick = view.gameObject.AddComponent<CameraKick>();
        kick.strength = degrees;
        kick.side = Random.value < 0.5f ? -1f : 1f;
        kick.age = 0f;
    }

    void OnEnable() => Application.onBeforeRender += Apply;

    void OnDisable()
    {
        Application.onBeforeRender -= Apply;
        Restore();
    }

    void Update()
    {
        Restore();
        age += Time.deltaTime;
    }

    void Apply()
    {
        if (applied || age >= Length) return;
        applied = true;
        transform.GetPositionAndRotation(out restPosition, out restRotation);

        float jump = age / Peak * Mathf.Exp(1f - age / Peak);
        float shake = Mathf.Sin(age * ShakeRate * 2f * Mathf.PI) * Mathf.Exp(-age / ShakeFade);
        Quaternion turn = Quaternion.Euler(-strength * (jump + 0.25f * shake), strength * 0.3f * side * shake, strength * 0.6f * side * (jump + shake) * 0.5f);
        transform.SetPositionAndRotation(restPosition - restRotation * Vector3.forward * (strength * PushPerDegree * jump), restRotation * turn);
    }

    void Restore()
    {
        if (!applied) return;
        applied = false;
        transform.SetPositionAndRotation(restPosition, restRotation);
    }
}
