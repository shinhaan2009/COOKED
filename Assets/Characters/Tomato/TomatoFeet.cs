using UnityEngine;

/// <summary>
/// 제자리에서 몸을 돌릴 때 발이 땅에서 미끄러지지 않게 한다. 디딘 발은 그 자리에 두고, 몸이 어느 정도 돌아가면
/// 한 발씩 들어 옮겨 딛는다. 조준하며 걸을 때는 상체가 조준한 쪽을 보는 채로 다리만 걷는 방향을 향하게 한다.
/// TomatoMovement가 자동으로 붙인다.
/// </summary>
[DefaultExecutionOrder(-10)]                               // PlayerWeapon이 몸과 팔을 움직이기 전에 자세를 정한다
public class TomatoFeet : MonoBehaviour
{
    const float MovingSpeed = 0.08f;                         // 이보다 빠르면 걷는 중이다 (m/s)
    const float StepAngle = 28f;                             // 몸이 발보다 이만큼 더 돌면 발을 옮긴다 (도)
    const float SettleAngle = 7f, SettleTime = 0.25f;        // 다 돈 뒤 이 시간이 지나면 남은 만큼도 맞춘다
    const float MaxTwist = 60f;                              // 디딘 발과 몸이 벌어질 수 있는 각도
    const float SlowStep = 0.26f, FastStep = 0.15f;          // 한 걸음의 시간 (초). 많이 돌수록 빠르다
    const float LeadTime = 0.12f, MaxLead = 22f;             // 돌고 있는 쪽으로 미리 내딛는 정도
    const float Lift = 0.06f, KneeSwing = 10f;               // 발을 드는 높이 (m), 앞으로 내미는 각도
    const float BobUp = 0.014f, BobSide = 0.02f;             // 발을 옮길 때 몸이 솟고, 디딘 발 쪽으로 쏠리는 거리 (m)
    const float WalkTurnTime = 0.1f;

    class Leg
    {
        public Transform bone;
        public float yaw, yawVelocity;                       // 발이 향하는 쪽 (월드 기준, 도)
        public Vector3 restPosition;
        public Quaternion restRotation;
    }

    TomatoMovement movement;
    Transform hips;
    Leg left, right, stepping, lastStep;
    Vector3 hipsRest;
    bool applied;
    float stepStart, stepTime, stepLength;
    float bodyYaw, turnRate, stillTime;

    void Awake()
    {
        movement = GetComponent<TomatoMovement>();
        foreach (Transform bone in GetComponentsInChildren<Transform>())
        {
            if (bone.name == "Hips") hips = bone;
            else if (bone.name == "Leg1_L") left = new Leg { bone = bone };
            else if (bone.name == "Leg1_R") right = new Leg { bone = bone };
        }
        if (hips == null || left == null || right == null)
        {
            Debug.LogWarning("TomatoFeet: Hips, Leg1_L, Leg1_R 뼈를 찾지 못했습니다.", this);
            enabled = false;
        }
    }

    void OnEnable() => bodyYaw = left.yaw = right.yaw = transform.eulerAngles.y;

    void OnDisable() => Restore();

    // 애니메이션에 없는 값은 스스로 돌아오지 않으므로, 애니메이션이 자세를 정하기 전에 지난 프레임에 더한 것을 되돌린다
    void Update() => Restore();

    void Restore()
    {
        if (!applied) return;
        applied = false;
        hips.localPosition = hipsRest;
        left.bone.SetLocalPositionAndRotation(left.restPosition, left.restRotation);
        right.bone.SetLocalPositionAndRotation(right.restPosition, right.restRotation);
    }

    void LateUpdate()
    {
        float yaw = transform.eulerAngles.y;
        if (Time.deltaTime > 0f)
        {
            turnRate = Mathf.Lerp(turnRate, Mathf.DeltaAngle(bodyYaw, yaw) / Time.deltaTime, 1f - Mathf.Exp(-Time.deltaTime / 0.05f));
            bodyYaw = yaw;
            if (movement.Velocity.magnitude > MovingSpeed) Walk(yaw);
            else Stand(yaw);
        }
        Apply(yaw);
    }

    // 조준 중에는 다리가 걷는 방향을 본다. 뒷걸음이면 그 반대쪽을 본다
    void Walk(float yaw)
    {
        stepping = null;
        float goal = yaw;
        if (movement.Facing)
        {
            Vector3 way = movement.Backwards ? -movement.Velocity : movement.Velocity;
            goal = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
        }
        left.yaw = Mathf.SmoothDampAngle(left.yaw, goal, ref left.yawVelocity, WalkTurnTime);
        right.yaw = Mathf.SmoothDampAngle(right.yaw, goal, ref right.yawVelocity, WalkTurnTime);
    }

    void Stand(float yaw)
    {
        left.yawVelocity = right.yawVelocity = 0f;
        stillTime = Mathf.Abs(turnRate) < 20f ? stillTime + Time.deltaTime : 0f;

        if (stepping != null)
        {
            stepTime += Time.deltaTime;
            float landing = yaw + Mathf.Clamp(turnRate * LeadTime, -MaxLead, MaxLead);
            float t = Mathf.Clamp01(stepTime / stepLength);
            stepping.yaw = stepStart + Mathf.DeltaAngle(stepStart, landing) * Mathf.SmoothStep(0f, 1f, t);
            if (t >= 1f)
            {
                lastStep = stepping;
                stepping = null;
            }
        }
        if (stepping == null)
        {
            float leftTwist = Mathf.DeltaAngle(left.yaw, yaw), rightTwist = Mathf.DeltaAngle(right.yaw, yaw);
            float most = Mathf.Max(Mathf.Abs(leftTwist), Mathf.Abs(rightTwist));
            if (most > (stillTime > SettleTime ? SettleAngle : StepAngle))
            {
                // 더 많이 뒤처진 발부터. 비슷하면 번갈아 딛고, 처음에는 도는 쪽 발부터 내딛는다
                if (Mathf.Abs(Mathf.Abs(leftTwist) - Mathf.Abs(rightTwist)) > 5f)
                    stepping = Mathf.Abs(leftTwist) > Mathf.Abs(rightTwist) ? left : right;
                else if (stillTime < SettleTime && lastStep != null) stepping = lastStep == left ? right : left;
                else stepping = leftTwist > 0f ? right : left;
                stepStart = stepping.yaw;
                stepTime = 0f;
                stepLength = Mathf.Lerp(SlowStep, FastStep, most / 70f);
            }
            else if (stillTime > SettleTime) lastStep = null;
        }
        Limit(left, yaw);
        Limit(right, yaw);
    }

    // 몸을 아주 빨리 돌리면 디딘 발도 조금 끌려 온다
    static void Limit(Leg leg, float yaw)
    {
        float twist = Mathf.DeltaAngle(leg.yaw, yaw);
        if (Mathf.Abs(twist) > MaxTwist) leg.yaw = yaw - Mathf.Sign(twist) * MaxTwist;
    }

    void Apply(float yaw)
    {
        hipsRest = hips.localPosition;
        applied = true;
        float lift = stepping != null ? Mathf.Sin(Mathf.Clamp01(stepTime / stepLength) * Mathf.PI) : 0f;
        float scale = transform.lossyScale.y;

        Pose leftPose = Turn(left, yaw, lift, scale), rightPose = Turn(right, yaw, lift, scale);
        if (lift > 0f)
            hips.position += (Vector3.up * BobUp + transform.right * (stepping == left ? BobSide : -BobSide)) * (lift * scale);
        // 엉덩이를 옮긴 뒤에 놓아야 디딘 발이 흔들리지 않는다
        left.bone.SetPositionAndRotation(leftPose.position, leftPose.rotation);
        right.bone.SetPositionAndRotation(rightPose.position, rightPose.rotation);
    }

    // 다리 전체를 몸의 가운데를 축으로 돌린다. 다리 위쪽은 몸속에 있어 보이지 않는다
    Pose Turn(Leg leg, float yaw, float lift, float scale)
    {
        leg.bone.GetLocalPositionAndRotation(out leg.restPosition, out leg.restRotation);
        Quaternion turn = Quaternion.AngleAxis(Mathf.DeltaAngle(yaw, leg.yaw), Vector3.up);
        Vector3 position = transform.position + turn * (leg.bone.position - transform.position);
        Quaternion rotation = turn * leg.bone.rotation;
        if (leg == stepping)
        {
            position += Vector3.up * (Lift * scale * lift);
            Vector3 side = Quaternion.Euler(0f, leg.yaw, 0f) * Vector3.right;
            rotation = Quaternion.AngleAxis(-KneeSwing * lift, side) * rotation;
        }
        return new Pose(position, rotation);
    }
}
