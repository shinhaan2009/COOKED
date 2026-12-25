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
    [SerializeField, Min(0f)] float moveSpeed = 0.75f;

    [Tooltip("최고 속도까지 빨라지거나 멈추는 정도 (m/s²)")]
    [SerializeField, Min(0.1f)] float acceleration = 5f;

    [Tooltip("방향을 돌리는 데 걸리는 시간 (초)")]
    [SerializeField, Min(0f)] float turnTime = 0.12f;

    [SerializeField] float gravity = -15f;

    // Walk 동작을 원래 빠르기로 재생할 때 발이 미끄러지지 않는 이동 속도
    const float WalkClipSpeed = 0.513f;

    static readonly int SpeedId = Animator.StringToHash("Speed");
    static readonly int WalkRateId = Animator.StringToHash("WalkRate");

    CharacterController controller;
    Animator animator;
    Camera view;
    Vector3 velocity;       // 수평 속도
    float fallSpeed;
    float turnVelocity;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        animator = GetComponentInChildren<Animator>();
        view = Camera.main;
    }

    void Update()
    {
        Vector3 direction = ToWorldDirection(ReadInput());
        velocity = Vector3.MoveTowards(velocity, direction * moveSpeed, acceleration * Time.deltaTime);

        if (direction != Vector3.zero)
        {
            float target = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            float angle = Mathf.SmoothDampAngle(transform.eulerAngles.y, target, ref turnVelocity, turnTime);
            transform.rotation = Quaternion.Euler(0f, angle, 0f);
        }

        // 땅에 있을 때도 조금 눌러 줘야 isGrounded가 유지된다
        fallSpeed = controller.isGrounded && fallSpeed < 0f ? -1f : fallSpeed + gravity * Time.deltaTime;
        controller.Move((velocity + Vector3.up * fallSpeed) * Time.deltaTime);

        if (animator != null)
        {
            float speed = velocity.magnitude;
            animator.SetFloat(SpeedId, speed);
            animator.SetFloat(WalkRateId, Mathf.Max(speed / WalkClipSpeed, 0.3f));
        }
    }

    static Vector2 ReadInput()
    {
        Keyboard keys = Keyboard.current;
        if (keys == null) return Vector2.zero;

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
