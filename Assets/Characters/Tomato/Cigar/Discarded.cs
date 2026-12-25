using UnityEngine;

/// <summary>손에서 튕겨 나간 작은 물건. 돌면서 날아가 땅에서 두어 번 튀고, 누워 있다가 사라진다.</summary>
public class Discarded : MonoBehaviour
{
    const float Gravity = 9.8f, Bounce = 0.35f, Slide = 0.55f, ShrinkTime = 0.6f;

    Vector3 velocity;
    Vector3 spinAxis;
    float spin;             // 도/초
    float thickness;        // 땅에 닿는 두께의 절반 (m)
    float restTime;
    Transform owner;
    bool resting;

    /// <param name="restTime">땅에 누운 뒤 사라지기까지의 시간 (초)</param>
    public static void Throw(GameObject thing, Vector3 velocity, float spin, float thickness, float restTime, Transform owner)
    {
        thing.transform.SetParent(null, true);
        var toss = thing.AddComponent<Discarded>();
        toss.velocity = velocity;
        toss.spin = spin;
        toss.spinAxis = Vector3.Cross(Vector3.up, velocity).normalized;
        toss.thickness = thickness;
        toss.restTime = restTime;
        toss.owner = owner;
    }

    void Update()
    {
        if (resting)
        {
            restTime -= Time.deltaTime;
            if (restTime < ShrinkTime) transform.localScale *= Mathf.Clamp01(1f - Time.deltaTime * 5f);
            if (restTime <= 0f) Destroy(gameObject);
            return;
        }

        velocity += Vector3.down * (Gravity * Time.deltaTime);
        Vector3 step = velocity * Time.deltaTime;
        transform.Rotate(spinAxis, spin * Time.deltaTime, Space.World);

        if (Physics.Raycast(transform.position, step.normalized, out RaycastHit hit, step.magnitude + thickness, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && !(owner != null && hit.transform.IsChildOf(owner)))
        {
            transform.position = hit.point + hit.normal * thickness;
            Vector3 into = Vector3.Project(velocity, hit.normal);
            velocity = (velocity - into) * Slide - into * Bounce;
            spin *= 0.5f;
            if (velocity.magnitude < 0.6f && hit.normal.y > 0.6f) LieDown(hit.normal);
        }
        else
        {
            transform.position += step;
            if (transform.position.y < -50f) Destroy(gameObject);
        }
    }

    void LieDown(Vector3 up)
    {
        resting = true;
        Vector3 along = Vector3.ProjectOnPlane(transform.forward, up);
        if (along.sqrMagnitude < 0.0001f) along = Vector3.ProjectOnPlane(transform.up, up);
        transform.rotation = Quaternion.LookRotation(along, up);
    }
}
