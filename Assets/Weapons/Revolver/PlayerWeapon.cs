using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 플레이어가 든 무기. 평소에는 총을 내려 들고, Ctrl 키를 누르는 동안 커서 쪽으로 팔을 뻗어 조준한다.
/// 조준한 상태에서 마우스 왼쪽 버튼을 누르면 쏜다.
/// </summary>
[RequireComponent(typeof(TomatoMovement))]
public class PlayerWeapon : MonoBehaviour
{
    [Tooltip("시작할 때 드는 무기. 비워 두면 맨손이다")]
    [SerializeField] Revolver startingWeapon;

    [Tooltip("총을 들어 올리는 시간 (초)")]
    [SerializeField, Min(0.01f)] float raiseTime = 0.22f;

    [Tooltip("총을 내리는 시간 (초)")]
    [SerializeField, Min(0.01f)] float lowerTime = 0.35f;

    // Tomato.controller의 레이어. Weapon은 총을 내려 든 오른팔, Aim은 그 위에 겹치는 조준과 반동
    const string CarryLayer = "Weapon", AimLayer = "Aim";
    const string HandBone = "Hand_R", ShoulderBone = "Arm1_R", BodyBone = "Body";
    static readonly int FireState = Animator.StringToHash("Fire");

    const float AimRange = 80f;
    const float GunSide = 0.55f, GunRise = 0.14f;            // 조준 자세에서 총열이 몸 가운데의 오른쪽, 어깨의 위로 떨어진 거리 (m)
    const float LowHeight = 1f;
    const float MarkHeight = 0.7f;                           // Mark를 겨누는 높이 (m)
    const float MaxDown = -40f, MaxUp = 45f;                 // 팔이 위아래로 겨눌 수 있는 각도
    const float SteadyAngle = 6f;                            // 몸이 이만큼 안쪽으로 돌아와야 쏜다 (도)
    const float LeadLeft = 18f, LeadRight = 30f;             // 몸이 돌아오기 전에 팔이 먼저 커서를 따라가는 각도
    const float LeadSpeed = 260f;                            // 팔이 따라가는 빠르기 (도/초)
    const float AimLean = 3f;                                // 조준할 때 앞으로 기울이는 각도
    const float RecoilPeak = 0.09f;                         // 쏜 뒤 몸이 가장 크게 밀리는 때 (초)
    const float RecoilLean = 15f, RecoilTwist = 9f, RecoilPush = 0.06f;      // 뒤로 젖히고 오른쪽으로 트는 각도, 밀리는 거리 (m)
    const float ViewKick = 1.1f;                             // 화면이 튀는 각도

    Animator animator;
    TomatoMovement movement;
    Transform hand, shoulder, body;
    Camera view;
    Revolver weapon;
    int carryLayer, aimLayer;
    Vector3 target;              // 커서가 가리키는 곳
    float targetYaw;
    Vector3 bodyRestPosition;    // 코드로 기울이기 전의 자세
    Quaternion bodyRest, shoulderRest;
    bool posed;
    float lead;                  // 팔이 몸보다 먼저 돌아간 각도
    float raised;                // 0이면 내린 상태, 1이면 다 겨눈 상태
    float sinceShot = 100f;
    bool firePressed;
    float haste = 1f;

    public Revolver Weapon => weapon;
    /// <summary>쏘는 빠르기의 배율. 무기를 바꿔 들어도 이어진다.</summary>
    public float Haste
    {
        get => haste;
        set
        {
            haste = value;
            if (weapon != null) weapon.Haste = value;
        }
    }
    public bool Aiming { get; private set; }
    /// <summary>값이 있으면 커서 대신 이 인물의 몸을 겨눈다. 카메라가 다른 곳을 비추는 대치 장면에서 쓴다.</summary>
    public Transform Mark { get; set; }

    void Awake()
    {
        animator = GetComponentInChildren<Animator>();
        movement = GetComponent<TomatoMovement>();
        carryLayer = animator.GetLayerIndex(CarryLayer);
        aimLayer = animator.GetLayerIndex(AimLayer);
        view = Camera.main;
        foreach (Transform bone in GetComponentsInChildren<Transform>())
        {
            if (bone.name == HandBone) hand = bone;
            else if (bone.name == ShoulderBone) shoulder = bone;
            else if (bone.name == BodyBone) body = bone;
        }
    }

    void Start()
    {
        ShotSurfaces.Prepare(gameObject.scene);
        if (startingWeapon != null) Equip(startingWeapon);
    }

    /// <summary>무기 프리팹을 손에 든다. null이면 맨손이 된다.</summary>
    public void Equip(Revolver prefab)
    {
        if (weapon != null) Destroy(weapon.gameObject);
        weapon = prefab != null ? Instantiate(prefab) : null;
        if (weapon != null)
        {
            weapon.AttachTo(hand);
            weapon.Haste = haste;
        }

        animator.SetLayerWeight(carryLayer, weapon != null ? 1f : 0f);
        if (TryGetComponent(out PlayerStats stats)) stats.EquipWeapon(weapon != null ? weapon.Icon : null);
    }

    void Update()
    {
        Restore();
        Aiming = weapon != null && !PlayerControl.Locked && Keyboard.current != null && Keyboard.current.ctrlKey.isPressed;
        if (Aiming)
        {
            target = Mark != null ? Mark.position + Vector3.up * (MarkHeight * Mark.lossyScale.y) : CursorPoint();
            targetYaw = YawTo(target);
            movement.Face(targetYaw);
            // 총을 올리는 중이거나 다음 발이 준비되기 전에 누른 것도 놓치지 않는다
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) firePressed = true;
        }
        else
        {
            if (!PlayerControl.Locked) movement.StopFacing();      // 대화나 연출이 정한 방향은 그대로 둔다
            firePressed = false;
        }

        raised = Mathf.MoveTowards(raised, Aiming ? 1f : 0f, Time.deltaTime / (Aiming ? raiseTime : lowerTime));
        animator.SetLayerWeight(aimLayer, Mathf.SmoothStep(0f, 1f, raised));
        sinceShot += Time.deltaTime;
    }

    // 애니메이션에 없는 값은 스스로 돌아오지 않으므로, 지난 프레임에 더한 것을 되돌린다
    void Restore()
    {
        if (!posed) return;
        posed = false;
        body.SetLocalPositionAndRotation(bodyRestPosition, bodyRest);
        shoulder.localRotation = shoulderRest;
    }

    // 애니메이션이 자세를 정한 뒤에 몸의 기울기와 팔의 높낮이를 더한다
    void LateUpdate()
    {
        if (raised <= 0f) return;

        posed = true;
        body.GetLocalPositionAndRotation(out bodyRestPosition, out bodyRest);
        shoulderRest = shoulder.localRotation;

        float weight = Mathf.SmoothStep(0f, 1f, raised);
        float recoil = sinceShot / RecoilPeak * Mathf.Exp(1f - sinceShot / RecoilPeak);
        body.rotation = Quaternion.AngleAxis(RecoilTwist * recoil * weight, Vector3.up)
            * Quaternion.AngleAxis((AimLean - RecoilLean * recoil) * weight, transform.right) * body.rotation;
        body.position -= transform.forward * (RecoilPush * transform.lossyScale.z * recoil * weight);
        float turnLeft = Mathf.DeltaAngle(transform.eulerAngles.y, targetYaw);
        lead = Mathf.MoveTowards(lead, Aiming ? Mathf.Clamp(turnLeft, -LeadLeft, LeadRight) : 0f, LeadSpeed * Time.deltaTime);
        shoulder.rotation = Quaternion.AngleAxis(lead * weight, Vector3.up) * Quaternion.AngleAxis(-(PitchTo(target) + AimLean) * weight, transform.right) * shoulder.rotation;

        bool steady = raised >= 1f && Mathf.Abs(turnLeft - lead) < SteadyAngle;
        if (firePressed && steady && weapon.Ready)
        {
            firePressed = false;
            sinceShot = 0f;
            weapon.Fire(ShotDirection(), transform);
            animator.Play(FireState, aimLayer, 0f);
            CameraKick.Add(view, ViewKick);
        }
    }

    // 총이 몸 오른쪽에 있으므로, 총구가 목표를 향하도록 그만큼 덜 돌아선다
    float YawTo(Vector3 point)
    {
        Vector3 flat = Vector3.ProjectOnPlane(point - transform.position, Vector3.up);
        float side = GunSide * transform.lossyScale.x;
        if (flat.magnitude < side * 1.5f) return transform.eulerAngles.y;      // 발밑을 가리키면 돌지 않는다
        return (Mathf.Atan2(flat.x, flat.z) - Mathf.Asin(side / flat.magnitude)) * Mathf.Rad2Deg;
    }

    float PitchTo(Vector3 point)
    {
        Vector3 to = point - shoulder.position;
        float rise = GunRise * transform.lossyScale.y;
        float distance = Mathf.Max(to.magnitude, rise * 2f);
        float pitch = (Mathf.Asin(Mathf.Clamp(to.y / distance, -1f, 1f)) - Mathf.Asin(rise / distance)) * Mathf.Rad2Deg;
        return Mathf.Clamp(pitch, MaxDown, MaxUp);
    }

    // 총이 겨눌 수 없는 곳(발밑)을 가리키면 총구가 향한 쪽으로 쏜다
    Vector3 ShotDirection()
    {
        Vector3 to = (target - weapon.transform.position).normalized;
        return Vector3.Angle(to, weapon.transform.forward) < 20f ? to : weapon.transform.forward;
    }

    Vector3 CursorPoint()
    {
        if (view == null || Mouse.current == null) return transform.position + transform.forward * AimRange;

        Ray ray = view.ScreenPointToRay(Mouse.current.position.ReadValue());
        LayerMask layers = Physics.DefaultRaycastLayers;
        float feet = transform.position.y;
        // 카메라와 토마토 사이에서는 낮은 것(땅, 술통)만 가리킨 것으로 친다. 지붕과 처마는 지나친다
        if (ShotSurfaces.TryHit(ray, AimRange, layers, transform, 0f, out RaycastHit first) && first.point.y < feet + LowHeight) return first.point;
        float near = Vector3.Dot(transform.position - ray.origin, ray.direction) - 0.5f;
        if (ShotSurfaces.TryHit(ray, AimRange, layers, transform, near, out RaycastHit beyond)) return beyond.point;

        // 아무것도 없으면 발 높이의 평면이나 먼 하늘
        return new Plane(Vector3.up, new Vector3(0f, feet, 0f)).Raycast(ray, out float ground) && ground < AimRange
            ? ray.GetPoint(ground)
            : ray.GetPoint(AimRange);
    }
}
