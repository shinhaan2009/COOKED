using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

/// <summary>
/// 플레이어의 신선도를 체력으로 쓴다. 맞으면 신선도가 줄고, 0이 되면 쓰러져 R 키로 다시 시작한다.
/// 다시 시작하면 씬이 처음 상태로 돌아가고, Checkpoint를 지났으면 그 자리에서 시작한다.
/// </summary>
[RequireComponent(typeof(PlayerStats), typeof(CharacterController))]
[DefaultExecutionOrder(-50)]                                // 카메라가 대상의 위치를 읽기 전에 시작 위치로 옮긴다
public class PlayerHealth : MonoBehaviour
{
    [Tooltip("한 번 맞은 뒤 다시 맞지 않는 시간 (초)")]
    [SerializeField, Min(0f)] float safeTime = 0.7f;

    [Tooltip("맞았을 때 밀려나는 속도 (m/s)")]
    [SerializeField, Min(0f)] float knockback = 2.6f;

    const float KnockbackDrag = 7f, HurtKick = 2.2f;
    const float FallTime = 0.55f, FallAngle = -86f, LieHeight = 0.36f;
    const float RetryDelay = 1.2f;                          // 쓰러진 직후에 누른 키로 바로 넘어가지 않게

    static Vector3? restartPosition;
    static string restartScene;                             // 다른 씬으로 넘어가면 앞 씬의 자리는 쓰지 않는다
    static float restartYaw;

    PlayerStats stats;
    CharacterController controller;
    TomatoFace face;
    ShotBody flesh;
    Vector3 push;
    float safeUntil = -1f, diedAt;
    bool restarting;

    /// <summary>맞았을 때: 받은 피해.</summary>
    public event Action<float> Hurt;
    public event Action Died;

    public bool IsDead { get; private set; }
    /// <summary>쓰러진 뒤 다시 시작할 수 있는가.</summary>
    public bool CanRestart => IsDead && Time.unscaledTime > diedAt + RetryDelay;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear() => restartPosition = null;

    /// <summary>정해 둔 자리를 잊는다. 새 게임을 시작할 때 부른다.</summary>
    public static void ForgetRestart() => restartPosition = null;

    /// <summary>쓰러졌을 때 다시 시작할 자리를 정한다. 이 씬에서만 쓰인다.</summary>
    public void SetRestart(Vector3 position, float yaw)
    {
        restartScene = gameObject.scene.path;
        restartPosition = position;
        restartYaw = yaw;
    }

    void Awake()
    {
        stats = GetComponent<PlayerStats>();
        controller = GetComponent<CharacterController>();
        face = GetComponentInChildren<TomatoFace>();
        flesh = ShotBody.Add(gameObject, Juice.Kind.Red);
        if (restartPosition is not Vector3 place || restartScene != gameObject.scene.path) return;
        controller.enabled = false;                         // 켜져 있으면 옮긴 자리를 되돌린다
        transform.SetPositionAndRotation(place, Quaternion.Euler(0f, restartYaw, 0f));
        controller.enabled = true;
    }

    /// <summary>from에 있는 적에게 맞는다.</summary>
    public void TakeHit(float damage, Vector3 from)
    {
        if (IsDead || Time.time < safeUntil) return;
        safeUntil = Time.time + safeTime;
        stats.AddStat(PlayerStats.Freshness, -damage);
        Vector3 away = transform.position - from;
        away.y = 0f;
        push = away.normalized * knockback;
        if (Camera.main != null) CameraKick.Add(Camera.main, HurtKick);
        if (face != null) face.Show(TomatoFace.Expression.Pain, 0.6f);
        flesh.Slash(from + Vector3.up * 0.95f);
        Hurt?.Invoke(damage);
        if (stats.Get(PlayerStats.Freshness) <= 0f) Die();
    }

    void Update()
    {
        if (IsDead)
        {
            if (CanRestart && Time.timeScale > 0f && Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame) Restart();
            return;
        }
        if (push.sqrMagnitude < 0.01f) return;
        controller.Move(push * Time.deltaTime);
        push *= Mathf.Exp(-KnockbackDrag * Time.deltaTime);
    }

    void Die()
    {
        IsDead = true;
        diedAt = Time.unscaledTime;
        flesh.Dead = true;
        Juice.Pool(Juice.Kind.Red, transform.position - transform.forward * 0.35f, 1.1f, 9f);
        // 조작을 멈춘다. 발을 땅에 고정하는 코드도 꺼야 다리까지 함께 넘어간다
        Stop<PlayerCigar>();
        Stop<PlayerWeapon>();
        Stop<TomatoMovement>();
        Stop<TomatoFeet>();
        controller.enabled = false;
        Animator animator = GetComponentInChildren<Animator>();
        if (animator != null) animator.speed = 0f;
        if (face != null) face.Show(TomatoFace.Expression.Pain, 1000f);
        StartCoroutine(Fall());
        Died?.Invoke();
    }

    void Stop<T>() where T : MonoBehaviour
    {
        if (TryGetComponent(out T part)) part.enabled = false;
    }

    // 뒤로 넘어가 등으로 떨어지고 한 번 살짝 튄다
    IEnumerator Fall()
    {
        Vector3 start = transform.position;
        Quaternion standing = transform.rotation;
        for (float t = 0f; t < 1f; t += Time.deltaTime / FallTime)
        {
            Lie(start, standing, t * t);
            yield return null;
        }
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.28f)
        {
            Lie(start, standing, 1f - 0.09f * Mathf.Sin(t * Mathf.PI));
            yield return null;
        }
        Lie(start, standing, 1f);
    }

    void Lie(Vector3 start, Quaternion standing, float amount) =>
        transform.SetPositionAndRotation(start + Vector3.up * (LieHeight * amount), standing * Quaternion.Euler(FallAngle * amount, 0f, 0f));

    void Restart()
    {
        if (restarting) return;
        restarting = true;
        Scene scene = gameObject.scene;
#if UNITY_EDITOR
        // 에디터에서는 빌드 목록에 없는 씬도 다시 열 수 있어야 한다
        EditorSceneManager.LoadSceneInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
        SceneManager.LoadScene(scene.buildIndex);
#endif
    }
}
