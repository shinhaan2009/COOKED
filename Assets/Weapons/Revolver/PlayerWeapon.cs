using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 플레이어가 든 무기. 오른손에 총을 쥐여 주고, 마우스 왼쪽 버튼을 누르면 커서가 가리키는 쪽으로 돌아서 쏜다.
/// </summary>
public class PlayerWeapon : MonoBehaviour
{
    [Tooltip("시작할 때 드는 무기. 비워 두면 맨손이다")]
    [SerializeField] Revolver startingWeapon;

    [Tooltip("쏜 뒤 그쪽을 계속 바라보는 시간 (초)")]
    [SerializeField, Min(0f)] float faceTime = 0.4f;

    const string HandBone = "Hand_R";
    const string WeaponLayer = "Weapon";                     // Tomato.controller의 오른팔 전용 레이어
    const float AimRange = 80f;
    static readonly int FireState = Animator.StringToHash("Fire");

    Animator animator;
    Transform hand;
    Camera view;
    Revolver weapon;
    int layer;
    float facing;                // 바라보는 방향 (도)
    float faceUntil = -1f;
    bool firePressed;

    public Revolver Weapon => weapon;

    void Awake()
    {
        animator = GetComponentInChildren<Animator>();
        layer = animator.GetLayerIndex(WeaponLayer);
        view = Camera.main;
        foreach (Transform bone in GetComponentsInChildren<Transform>())
            if (bone.name == HandBone) hand = bone;
    }

    void Start()
    {
        if (startingWeapon != null) Equip(startingWeapon);
    }

    /// <summary>무기 프리팹을 손에 든다. null이면 맨손이 된다.</summary>
    public void Equip(Revolver prefab)
    {
        if (weapon != null) Destroy(weapon.gameObject);
        weapon = prefab != null ? Instantiate(prefab) : null;
        if (weapon != null) weapon.AttachTo(hand);

        animator.SetLayerWeight(layer, weapon != null ? 1f : 0f);
        if (TryGetComponent(out PlayerStats stats)) stats.EquipWeapon(weapon != null ? weapon.Icon : null);
    }

    void Update()
    {
        // 다음 발이 준비되기 직전에 누른 것도 놓치지 않는다
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) firePressed = true;
    }

    // 이동과 애니메이션이 끝난 뒤의 자세에서 쏜다
    void LateUpdate()
    {
        if (weapon != null && firePressed && weapon.Ready)
        {
            firePressed = false;
            Shoot();
        }
        if (Time.time < faceUntil) transform.rotation = Quaternion.Euler(0f, facing, 0f);
    }

    void Shoot()
    {
        Vector3 target = AimPoint();
        Vector3 flat = Vector3.ProjectOnPlane(target - transform.position, Vector3.up);
        float side = transform.InverseTransformPoint(weapon.transform.position).x;

        // 총이 몸 오른쪽에 있으므로, 총구가 목표를 향하도록 그만큼 더 돌아선다
        if (flat.magnitude > side * 1.5f)
        {
            facing = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg - Mathf.Asin(side / flat.magnitude) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, facing, 0f);
        }
        else
        {
            facing = transform.eulerAngles.y;
            target = weapon.transform.position + transform.forward;
        }
        faceUntil = Time.time + faceTime;

        weapon.Fire((target - weapon.transform.position).normalized, transform);
        animator.Play(FireState, layer, 0f);
    }

    Vector3 AimPoint()
    {
        if (view == null || Mouse.current == null) return transform.position + transform.forward * AimRange;

        Ray ray = view.ScreenPointToRay(Mouse.current.position.ReadValue());
        // 카메라와 토마토 사이에 있는 것(지붕, 처마)은 가리킨 것으로 치지 않는다
        float near = Vector3.Dot(transform.position - ray.origin, ray.direction) - 0.5f;
        return Revolver.TryHit(ray, AimRange, Physics.DefaultRaycastLayers, transform, near, out RaycastHit hit)
            ? hit.point
            : ray.GetPoint(AimRange);
    }
}
