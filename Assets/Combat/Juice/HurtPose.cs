using UnityEngine;

/// <summary>
/// 맞은 부위에 따라 몸의 자세와 걸음을 바꾼다. 애니메이션 위에 겹치므로 요리사와 토마토가 같은 코드를 쓴다.
/// 다리: 그 발을 디디는 동안 몸이 기울며 내려앉고, 얼른 다른 발로 옮기며, 발을 끈다. 두 다리를 다치면 주저앉는다.
/// 몸과 팔: 웅크리고 손으로 상처를 누른다. 이동 속도에는 Pace를 곱하고, 걷는 동작의 빠르기는 Stride로 나눈다.
/// </summary>
[DefaultExecutionOrder(20)]                                 // Villager가 몸을 돌린 뒤, 발자국을 보기 전
public class HurtPose : MonoBehaviour
{
    const float PerHit = 0.7f;                               // 한 발에 다치는 정도 (1이 가장 심하다)
    const float HealStart = 25f, HealTime = 70f;             // 이만큼 지나면 낫기 시작해, 이 시간에 걸쳐 다 낫는다
    const float ClutchTime = 11f;                            // 상처를 누르고 있는 시간
    const float Shorter = 0.35f;                             // 다친 다리로 줄어드는 보폭

    class Limb
    {
        public Transform top, middle, end;
        public Vector3 topPosition;
        public Quaternion topRest, middleRest, endRest;
        public float injury;
        public float side;                                   // 오른쪽이 1

        public void Save()
        {
            topPosition = top.localPosition;
            topRest = top.localRotation;
            middleRest = middle.localRotation;
            endRest = end.localRotation;
        }

        public void Restore()
        {
            top.localPosition = topPosition;
            top.localRotation = topRest;
            middle.localRotation = middleRest;
            end.localRotation = endRest;
        }
    }

    Animator animator;
    Transform hips, chest;
    readonly Limb[] legs = new Limb[2], arms = new Limb[2];  // 왼쪽, 오른쪽
    Vector3 hipsPosition;
    Quaternion hipsRest, chestRest;
    float tall;                                              // 엉덩이 높이 (m)
    float leftStance;                                        // 걷는 동작에서 왼발로 서 있는 가운데 때 (0~1)
    bool rightHandBusy, saved, heals;
    float torso, lastHit = -100f, downUntil = -1f, down, walking, calm, clutch;
    float buckle, buckleLeg;
    Vector3 tilt, tiltSpeed;                                 // 맞은 충격으로 젖혀진 정도 (월드 축 기준, 도)
    ShotBody.Wound wound;
    int clutchArm = -1;

    /// <summary>이동 속도에 곱할 값. 절뚝일 때는 걸음마다 빨라졌다 느려진다.</summary>
    public float Pace { get; private set; } = 1f;
    /// <summary>보폭의 비율.</summary>
    public float Stride { get; private set; } = 1f;
    /// <summary>다쳐서 주저앉아 있는가.</summary>
    public bool IsDown => Time.time < downUntil;
    /// <summary>오른팔을 다친 정도 (0~1).</summary>
    public float RightArm => arms[1] != null ? arms[1].injury : 0f;
    public bool BothLegs => legs[0] != null && legs[0].injury > 0.3f && legs[1].injury > 0.3f;
    /// <summary>온몸을 다친 정도의 합.</summary>
    public float Total => legs[0] == null ? 0f : legs[0].injury + legs[1].injury + arms[0].injury + arms[1].injury + torso;

    /// <summary>leftStance는 Walk 동작에서 왼발로 서 있는 가운데 때(0~1), armed면 오른손은 상처를 누르지 않는다.</summary>
    public static HurtPose Add(GameObject owner, float leftStance, bool armed, bool heals)
    {
        HurtPose made = owner.AddComponent<HurtPose>();
        made.leftStance = leftStance;
        made.rightHandBusy = armed;
        made.heals = heals;
        return made;
    }

    void Awake()
    {
        animator = GetComponent<Animator>();
        Transform Find(string name)
        {
            foreach (Transform bone in GetComponentsInChildren<Transform>())
                if (bone.name == name) return bone;
            return null;
        }
        hips = Find("Hips");
        chest = Find("Body");
        if (chest == null) chest = Find("Spine");
        // 토마토의 팔다리는 여러 마디로 휘므로 가운데 마디를 무릎과 팔꿈치로 쓴다
        bool jointed = Find("Leg4_L") != null;
        for (int i = 0; i < 2; i++)
        {
            string side = i == 0 ? "_L" : "_R";
            legs[i] = new Limb { top = Find("Leg1" + side), middle = Find((jointed ? "Leg4" : "Leg2") + side), end = Find("Foot" + side), side = i == 0 ? -1f : 1f };
            arms[i] = new Limb { top = Find("Arm1" + side), middle = Find((jointed ? "Arm5" : "Arm2") + side), end = Find("Hand" + side), side = i == 0 ? -1f : 1f };
        }
        if (hips == null || chest == null || legs[0].end == null || legs[1].end == null || arms[0].end == null || arms[1].end == null)
        {
            Debug.LogWarning("HurtPose: 뼈를 찾지 못했습니다.", this);
            legs[0] = legs[1] = arms[0] = arms[1] = null;
            enabled = false;
            return;
        }
        tall = hips.position.y - transform.position.y;
    }

    /// <summary>맞은 부위를 다친다. strength는 몸이 흔들리는 정도.</summary>
    public void Hurt(ShotBody.Wound hit, float strength)
    {
        if (!enabled) return;
        wound = hit;
        lastHit = Time.time;
        Vector3 push = Vector3.ProjectOnPlane(hit.direction, Vector3.up).normalized;
        Vector3 back = Vector3.Cross(Vector3.up, push);      // 총알이 가는 쪽으로 넘어지는 축
        int side = hit.right ? 1 : 0;
        clutchArm = -1;
        switch (hit.part)
        {
            case ShotBody.Part.Leg:
                legs[side].injury = Mathf.Min(1f, legs[side].injury + PerHit);
                buckle = 1f;
                buckleLeg = legs[side].side;
                tiltSpeed += (back * 60f - transform.forward * (buckleLeg * 130f)) * strength;
                clutchArm = side;
                break;
            case ShotBody.Part.Arm:
                arms[side].injury = Mathf.Min(1f, arms[side].injury + PerHit);
                tiltSpeed += (back * 70f + Vector3.up * (Vector3.Dot(push, transform.forward) < 0f ? 240f : -240f) * arms[side].side) * strength;
                clutchArm = 1 - side;
                break;
            default:
                torso = Mathf.Min(1f, torso + PerHit * 0.8f);
                tiltSpeed += back * ((hit.part == ShotBody.Part.Head ? 330f : 230f) * strength);
                clutchArm = Vector3.Dot(hit.point - chest.position, transform.right) > 0f ? 1 : 0;
                break;
        }
        if (rightHandBusy && clutchArm == 1) clutchArm = hit.part == ShotBody.Part.Leg ? -1 : 0;
        if (rightHandBusy && hit.part == ShotBody.Part.Arm && hit.right == false) clutchArm = -1;
    }

    /// <summary>seconds 동안 주저앉는다.</summary>
    public void Collapse(float seconds) => downUntil = Mathf.Max(downUntil, Time.time + seconds);

    /// <summary>모두 낫는다.</summary>
    public void Recover()
    {
        if (legs[0] == null) return;
        legs[0].injury = legs[1].injury = arms[0].injury = arms[1].injury = torso = 0f;
        downUntil = -1f;
    }

    void OnDisable() => Restore();

    // 애니메이션에 없는 값은 스스로 돌아오지 않으므로, 지난 프레임에 더한 것을 되돌린다
    void Update()
    {
        Restore();
        if (Time.deltaTime <= 0f) return;
        if (heals && Time.time > lastHit + HealStart)
        {
            float less = Time.deltaTime / HealTime;
            foreach (Limb limb in legs) limb.injury = Mathf.Max(0f, limb.injury - less);
            foreach (Limb limb in arms) limb.injury = Mathf.Max(0f, limb.injury - less);
            torso = Mathf.Max(0f, torso - less);
        }

        AnimatorStateInfo now = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
        bool walk = now.IsName("Walk");
        bool quiet = walk || now.IsName("Idle") || now.IsName("Talk") || now.IsName("Hit");      // 공격하거나 쓰러질 때는 그 동작을 따른다
        walking = Mathf.MoveTowards(walking, walk ? 1f : 0f, Time.deltaTime * 6f);
        calm = Mathf.MoveTowards(calm, quiet ? 1f : 0f, Time.deltaTime * 6f);
        down = Mathf.MoveTowards(down, IsDown ? 1f : 0f, Time.deltaTime * (IsDown ? 3.5f : 1.1f));
        buckle = Mathf.MoveTowards(buckle, 0f, Time.deltaTime * 2.2f);
        bool holding = clutchArm >= 0 && (Time.time < lastHit + ClutchTime || IsDown);
        clutch = Mathf.MoveTowards(clutch, holding ? 1f : 0f, Time.deltaTime * (holding ? 3f : 1.2f));

        // 용수철처럼 흔들리다 멈춘다
        float left = Time.deltaTime;
        while (left > 0f)
        {
            float step = Mathf.Min(left, 0.01f);
            tiltSpeed += (-130f * tilt - 15f * tiltSpeed) * step;
            tilt += tiltSpeed * step;
            left -= step;
        }

        float worse = Mathf.Max(legs[0].injury, legs[1].injury), other = Mathf.Min(legs[0].injury, legs[1].injury);
        float limp = worse - other;
        Stride = 1f - Shorter * worse;
        Pace = Mathf.Lerp(1f, 0.5f, worse) * Mathf.Lerp(1f, 0.6f, other) * Mathf.Lerp(1f, 0.85f, torso);
        if (walk)
        {
            // 아픈 발로는 얼른 지나가고, 성한 발로 오래 버틴다
            Limb bad = legs[0].injury >= legs[1].injury ? legs[0] : legs[1];
            Pace *= 1f + limp * (0.5f * Stance(bad, now.normalizedTime) - 0.3f * Stance(bad == legs[0] ? legs[1] : legs[0], now.normalizedTime));
        }
        if (IsDown || down > 0.4f) Pace = 0f;
    }

    // 그 발 하나로 서 있는 정도 (0~1)
    float Stance(Limb leg, float phase) => Mathf.Max(0f, Mathf.Cos((phase - leftStance - (leg.side > 0f ? 0.5f : 0f)) * 2f * Mathf.PI));

    void Restore()
    {
        if (!saved) return;
        saved = false;
        hips.localPosition = hipsPosition;
        hips.localRotation = hipsRest;
        chest.localRotation = chestRest;
        foreach (Limb limb in legs) limb.Restore();
        foreach (Limb limb in arms) limb.Restore();
    }

    // 애니메이션이 자세를 정한 뒤에 엉덩이와 몸을 기울이고, 발은 땅에, 손은 상처에 맞춘다
    void LateUpdate()
    {
        float shaken = tilt.magnitude + buckle;
        if (calm <= 0f && shaken < 0.05f) return;
        if (Total <= 0.01f && down <= 0f && clutch <= 0f && shaken < 0.05f) return;

        saved = true;
        hips.GetLocalPositionAndRotation(out hipsPosition, out hipsRest);
        chestRest = chest.localRotation;
        foreach (Limb limb in legs) limb.Save();
        foreach (Limb limb in arms) limb.Save();

        AnimatorStateInfo now = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
        Vector3 up = Vector3.up, ahead = transform.forward, right = transform.right;
        float ground = transform.position.y;
        Pose leftFoot = new Pose(legs[0].end.position, legs[0].end.rotation), rightFoot = new Pose(legs[1].end.position, legs[1].end.rotation);
        Vector3 center = hips.position;

        // ---- 엉덩이와 몸 ----
        float drop = 0f, shift = 0f, roll = 0f, pitch = 13f * torso * calm;
        for (int i = 0; i < 2; i++)
        {
            Limb leg = legs[i];
            float hurt = leg.injury * calm, stance = Stance(leg, now.normalizedTime) * walking;
            drop += hurt * (0.075f * stance + 0.02f);
            shift += hurt * leg.side * (0.07f * stance - 0.05f * (1f - walking));       // 걸을 때는 아픈 쪽으로 몸을 던지고, 서면 성한 다리에 기댄다
            roll += hurt * leg.side * (10f * stance - 4f * (1f - walking));
            pitch += hurt * (5f + 4f * stance);
        }
        float fold = Mathf.SmoothStep(0f, 1f, down), sink = Mathf.Sin(Mathf.Clamp01(buckle) * Mathf.PI) * 0.16f * calm;
        drop += 0.42f * fold + sink;
        shift += sink * 0.4f * buckleLeg;
        pitch += 16f * fold + Mathf.Sin(Time.time * 2.6f) * 2f * fold;                 // 주저앉아 가쁘게 숨을 쉰다
        roll += sink * 45f * buckleLeg;
        hips.position += (right * shift - up * drop + ahead * (0.05f * fold)) * tall;
        Quaternion lean = Quaternion.AngleAxis(pitch * 0.4f, right) * Quaternion.AngleAxis(-roll, ahead);
        hips.rotation = lean * hips.rotation;
        Quaternion shake = tilt.sqrMagnitude > 0.0001f ? Quaternion.AngleAxis(tilt.magnitude, tilt.normalized) : Quaternion.identity;
        chest.rotation = shake * Quaternion.AngleAxis(pitch * 0.6f, right) * Quaternion.AngleAxis(roll * 0.35f, ahead) * chest.rotation;

        // ---- 발 ----
        for (int i = 0; i < 2; i++)
        {
            Limb leg = legs[i];
            Pose foot = i == 0 ? leftFoot : rightFoot;
            float hurt = leg.injury * calm;
            Vector3 place = foot.position;
            float forward = Vector3.Dot(place - center, ahead);
            place += ahead * (forward * (Mathf.Lerp(1f, Stride, calm) - 1f) * walking);
            float height = place.y - ground, low = 0.14f * tall;
            if (height > low) place.y -= (height - low) * 0.6f * hurt * walking;       // 발을 높이 들지 못하고 끈다
            place += ahead * (0.12f * tall * hurt * (1f - walking) * (1f - fold));      // 서 있을 때는 아픈 다리를 앞으로 뻗어 무게를 던다
            bool behind = leg.injury > legs[1 - i].injury || (leg.injury == legs[1 - i].injury && i == 1);
            place += ahead * ((behind ? -0.34f : 0.16f) * tall * fold) + right * (0.05f * tall * leg.side * fold);
            Quaternion turn = Quaternion.AngleAxis(leg.side * 14f * hurt, up);
            if (behind) turn = Quaternion.AngleAxis(38f * fold, right) * turn;         // 뒤로 뺀 발은 발끝으로 디딘다
            if (behind) place.y += 0.07f * tall * fold;
            Reach(leg, place, ahead + right * (0.12f * leg.side));
            leg.end.rotation = turn * foot.rotation;
        }

        // ---- 손 ----
        if (clutch * calm > 0.001f && clutchArm >= 0 && wound.bone != null)
        {
            Limb arm = arms[clutchArm];
            Vector3 spot = wound.bone.TransformPoint(wound.place) + wound.bone.TransformDirection(wound.outward) * (0.05f * tall);
            float weight = Mathf.SmoothStep(0f, 1f, clutch * calm);
            Quaternion hand = arm.end.rotation;
            Reach(arm, Vector3.Lerp(arm.end.position, spot, weight), right * arm.side - up * 0.6f - ahead * 0.3f);
            arm.end.rotation = Quaternion.Slerp(hand, arm.end.rotation, 0.6f);
        }
    }

    // 두 마디로 된 팔다리를 굽혀 끝을 goal에 놓는다. bend는 무릎이나 팔꿈치가 나올 쪽
    static void Reach(Limb limb, Vector3 goal, Vector3 bend)
    {
        Vector3 start = limb.top.position;
        float upper = Vector3.Distance(start, limb.middle.position), lower = Vector3.Distance(limb.middle.position, limb.end.position);
        Vector3 way = goal - start;
        float far = Mathf.Clamp(way.magnitude, Mathf.Abs(upper - lower) + 0.001f, (upper + lower) * 0.9995f);
        way.Normalize();
        Vector3 outward = Vector3.ProjectOnPlane(bend, way).normalized;
        float along = (upper * upper - lower * lower + far * far) / (2f * far);
        Vector3 joint = start + way * along + outward * Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
        limb.top.rotation = Quaternion.FromToRotation(limb.middle.position - start, joint - start) * limb.top.rotation;
        limb.middle.rotation = Quaternion.FromToRotation(limb.end.position - limb.middle.position, start + way * far - limb.middle.position) * limb.middle.rotation;
    }
}
