using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 키보드(WASD, 방향키)로 토마토를 움직인다. 방향은 카메라가 보는 쪽 기준이다.
/// Animator의 Speed와 WalkRate를 함께 바꿔, 이동 속도가 달라져도 발이 미끄러지지 않게 한다.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class TomatoMovement : MonoBehaviour
{
    [Tooltip("이동 속도 (m/s)")]
    [SerializeField, Min(0f)] float moveSpeed = 2.4f;

    [Tooltip("최고 속도까지 빨라지거나 멈추는 정도 (m/s²)")]
    [SerializeField, Min(0.1f)] float acceleration = 10f;

    [Tooltip("방향을 돌리는 데 걸리는 시간 (초)")]
    [SerializeField, Min(0f)] float turnTime = 0.12f;

    [Tooltip("조준하는 동안의 이동 속도 비율")]
    [SerializeField, Range(0.1f, 1f)] float facingSpeed = 0.42f;

    [SerializeField] float gravity = -15f;

    [Tooltip("조준하며 방향을 돌리는 데 걸리는 시간 (초)")]
    [SerializeField, Min(0f)] float facingTurnTime = 0.17f;

    // 동작 한 주기에 나아가는 거리(m)와 걸리는 시간(초). 이 비율대로 재생해야 발이 미끄러지지 않는다
    const float WalkStride = 0.778f, WalkCycle = 28f / 30f;
    const float RunStride = 1.278f, RunCycle = 16f / 30f;
    // 이 속도(m/s) 사이에서 걷기와 달리기를 섞는다. Tomato.controller의 블렌드 트리에 있는 값과 같아야 한다
    const float WalkBelow = 1.1f, RunAbove = 1.9f;
    const float FacingTurnSpeed = 420f;     // 조준하며 도는 가장 빠른 속도 (도/초)

    static readonly int SpeedId = Animator.StringToHash("Speed");
    static readonly int WalkRateId = Animator.StringToHash("WalkRate");

    CharacterController controller;
    Animator animator;
    Camera view;
    Vector3 velocity;       // 수평 속도
    float fallSpeed;
    float turnVelocity;
    Vector3? stepTo;        // 조작이 잠긴 동안 걸어갈 곳
    float? faceYaw;         // 값이 있으면 이동 방향과 상관없이 이쪽을 바라본다

    /// <summary>이동 속도의 배율.</summary>
    public float Pace { get; set; } = 1f;
    /// <summary>수평 속도 (m/s).</summary>
    public Vector3 Velocity => velocity;
    /// <summary>이동 방향과 상관없이 정해진 쪽을 바라보는 중인가.</summary>
    public bool Facing => faceYaw.HasValue;
    /// <summary>바라보는 쪽의 반대로 걷는 중인가.</summary>
    public bool Backwards { get; private set; }

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        animator = GetComponentInChildren<Animator>();
        view = Camera.main;
        if (!TryGetComponent(out TomatoFeet _)) gameObject.AddComponent<TomatoFeet>();
    }

    /// <summary>StopFacing을 부를 때까지 yaw(도) 쪽을 바라보며 천천히 움직인다. 뒤나 옆으로도 걸을 수 있다.</summary>
    public void Face(float yaw) => faceYaw = yaw;

    public void StopFacing() => faceYaw = null;

    /// <summary>조작이 잠긴 동안 point로 곧게 걸어간다. 도착하면 멈춘다.</summary>
    public void StepTo(Vector3 point) => stepTo = point;

    public void StopStepping() => stepTo = null;

    void Update()
    {
        if (Time.deltaTime <= 0f) return;      // 멈춘 시간에 SmoothDampAngle을 부르면 속도가 NaN이 된다
        Vector3 direction = PlayerControl.Locked ? StepDirection() : ToWorldDirection(ReadInput());
        velocity = Vector3.MoveTowards(velocity, direction * (moveSpeed * Pace * (faceYaw.HasValue ? facingSpeed : 1f)), acceleration * Time.deltaTime);

        if (faceYaw.HasValue || direction != Vector3.zero)
        {
            float target = faceYaw ?? Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            float angle = Mathf.SmoothDampAngle(transform.eulerAngles.y, target, ref turnVelocity,
                faceYaw.HasValue ? facingTurnTime : turnTime, faceYaw.HasValue ? FacingTurnSpeed : Mathf.Infinity);
            transform.rotation = Quaternion.Euler(0f, angle, 0f);
        }

        // 땅에 있을 때도 조금 눌러 줘야 isGrounded가 유지된다
        fallSpeed = controller.isGrounded && fallSpeed < 0f ? -1f : fallSpeed + gravity * Time.deltaTime;
        controller.Move((velocity + Vector3.up * fallSpeed) * Time.deltaTime);

        if (animator != null)
        {
            float speed = velocity.magnitude;
            animator.SetFloat(SpeedId, speed);
            // 바라보는 쪽의 반대로 움직이면 걷기를 거꾸로 재생한다. 옆걸음에서 앞뒤가 자꾸 바뀌지 않게 여유를 둔다
            Backwards = faceYaw.HasValue && Vector3.Dot(velocity, transform.forward) < (Backwards ? 0f : -0.35f) * speed;
            float way = Backwards ? -1f : 1f;
            animator.SetFloat(WalkRateId, way * Mathf.Max(speed / ClipSpeed(speed), 0.3f));
        }
    }

    // 지금 섞인 동작을 원래 빠르기로 재생할 때의 이동 속도
    static float ClipSpeed(float speed)
    {
        float run = Mathf.InverseLerp(WalkBelow, RunAbove, speed);
        return Mathf.Lerp(WalkStride, RunStride, run) / Mathf.Lerp(WalkCycle, RunCycle, run);
    }

    Vector3 StepDirection()
    {
        if (!stepTo.HasValue) return Vector3.zero;
        Vector3 way = stepTo.Value - transform.position;
        way.y = 0f;
        if (way.magnitude < 0.06f)
        {
            stepTo = null;
            return Vector3.zero;
        }
        return Vector3.ClampMagnitude(way * 4f, 1f);       // 가까워지면 느려진다
    }

    static Vector2 ReadInput()
    {
        Keyboard keys = Keyboard.current;
        if (keys == null || PlayerControl.Locked) return Vector2.zero;

        Vector2 input = Vector2.zero;
        if (keys.wKey.isPressed || keys.upArrowKey.isPressed) input.y += 1f;
        if (keys.sKey.isPressed || keys.downArrowKey.isPressed) input.y -= 1f;
        if (keys.dKey.isPressed || keys.rightArrowKey.isPressed) input.x += 1f;
        if (keys.aKey.isPressed || keys.leftArrowKey.isPressed) input.x -= 1f;
        return Vector2.ClampMagnitude(input, 1f);      // 대각선이 더 빠르지 않게
    }

    Vector3 ToWorldDirection(Vector2 input)
    {
        if (view == null) return new Vector3(input.x, 0f, input.y);
        Quaternion heading = Quaternion.Euler(0f, view.transform.eulerAngles.y, 0f);
        return heading * new Vector3(input.x, 0f, input.y);
    }
}
