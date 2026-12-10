using UnityEngine;

/// <summary>
/// 程序化驱动骨骼：按奔跑/待机/跳跃/滑铲/换道侧倾/撞击状态实时计算 Q 版角色姿势。
/// 一律使用世界空间的“角色右/前方向”合成局部旋转，不依赖骨骼局部轴朝向。
/// </summary>
public class PlayerProceduralAnim : MonoBehaviour
{
    [Header("引用（留空会自动找）")]
    public Transform model;
    public Transform hips;
    public Transform spine;
    public Transform head;
    public Transform leftUpLeg, rightUpLeg, leftLeg, rightLeg;
    public Transform leftArm, rightArm, leftForeArm, rightForeArm;

    [Header("走 / 跑 两种形态（速度会在这两个之间平滑过渡）")]
    public float legSwing = 26f;
    public float kneeBend = 34f;
    public float armSwing = 20f;
    public float leanAngle = 4f;
    public float bobHeight = 0.02f;

    [Header("跑步形态（Q 版小碎步 + 弹跳）")]
    public float legSwingRun = 30f;
    public float kneeBendRun = 102f;
    public float armSwingRun = 20f;
    public float leanAngleRun = 9f;
    public float bobHeightRun = 0.11f;
    public float elbowBendWalk = 15f;
    public float elbowBendRun = 78f;
    public float armFlareRun = 13f;
    public float swayRun = 5f;
    public float headNodRun = 6f;

    [Header("其它")]
    public bool debugLog = false;
    public float jumpTuck = 32f;
    public float jiggle = 2.5f;
    public float phasePerMeter = 2.2f;
    public float phasePerMeterRun = 4.2f;

    Rigidbody rb;
    RunnerController runner;

    float phase;
    float squash;
    float airBlend;
    float slideBlend;
    float deadBlend;
    float groundTimer;
    bool wasGrounded = true;

    Quaternion hipsRest, spineRest, headRest;
    Quaternion lUpLegRest, rUpLegRest, lLegRest, rLegRest;
    Quaternion lArmRest, rArmRest, lForeArmRest, rForeArmRest;
    Vector3 hipsRestPos;
    Vector3 modelRestPos;

    void Awake()
    {
        debugLog = false; // 避免在运行时写入外部磁盘日志影响帧率
        rb = GetComponent<Rigidbody>();
        runner = GetComponent<RunnerController>();

        if (model == null) model = transform.Find("CharacterModel");
        if (model == null) { enabled = false; return; }
        modelRestPos = model.localPosition;

        hips = FindDeep(model, "Hips");
        spine = FindDeep(model, "Spine");
        head = FindDeep(model, "Head");
        leftUpLeg = FindDeep(model, "LeftUpLeg");
        rightUpLeg = FindDeep(model, "RightUpLeg");
        leftLeg = FindDeep(model, "LeftLeg");
        rightLeg = FindDeep(model, "RightLeg");
        leftArm = FindDeep(model, "LeftArm");
        rightArm = FindDeep(model, "RightArm");
        leftForeArm = FindDeep(model, "LeftForeArm");
        rightForeArm = FindDeep(model, "RightForeArm");

        var anim = model.GetComponent<Animator>();
        if (anim != null) anim.enabled = false;

        if (hips != null) { hipsRest = hips.localRotation; hipsRestPos = hips.localPosition; }
        if (spine != null) spineRest = spine.localRotation;
        if (head != null) headRest = head.localRotation;
        if (leftUpLeg != null) lUpLegRest = leftUpLeg.localRotation;
        if (rightUpLeg != null) rUpLegRest = rightUpLeg.localRotation;
        if (leftLeg != null) lLegRest = leftLeg.localRotation;
        if (rightLeg != null) rLegRest = rightLeg.localRotation;
        if (leftArm != null) lArmRest = leftArm.localRotation;
        if (rightArm != null) rArmRest = rightArm.localRotation;
        if (leftForeArm != null) lForeArmRest = leftForeArm.localRotation;
        if (rightForeArm != null) rForeArmRest = rightForeArm.localRotation;
    }

    static Transform FindDeep(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    void LateUpdate()
    {
        if (hips == null) return;

        float dt = Time.deltaTime;
        if (dt <= 0.0001f) return;

        bool isReady = runner != null && (runner.State == RunnerController.GameState.Ready || runner.State == RunnerController.GameState.Intro);
        bool isDead = runner != null && runner.State == RunnerController.GameState.Dead;
        bool isSliding = runner != null && runner.IsSliding;
        bool isBoosting = runner != null && runner.IsBoosting;
        float vx = runner != null ? runner.LateralVelocity : (rb != null ? rb.velocity.x : 0f);

        Vector3 v = rb != null ? rb.velocity : Vector3.zero;
        Vector3 flat = new Vector3(v.x, 0f, v.z);
        float speed = flat.magnitude;

        // 1) 死亡跌倒姿态
        deadBlend = Mathf.MoveTowards(deadBlend, isDead ? 1f : 0f, dt * 7f);
        if (isDead)
        {
            ApplyDeadPose(dt);
            return;
        }

        // 2) 待机呼吸姿态（标题画面）
        if (isReady)
        {
            ApplyIdlePose(dt);
            return;
        }

        // 3) 贴地滞回与空中/滑铲混合权重
        bool groundedNow = runner != null ? runner.IsGrounded : CheckGrounded();
        if (v.y > 0.35f) groundedNow = false;
        if (groundedNow) groundTimer = 0.07f;
        else groundTimer -= dt;
        bool grounded = groundTimer > 0f && v.y <= 0.6f;

        airBlend = Mathf.MoveTowards(airBlend, grounded ? 0f : 1f, dt * 14f);
        slideBlend = Mathf.MoveTowards(slideBlend, isSliding ? 1f : 0f, dt * 16f);

        // 跑步形态权重
        float run = Mathf.Clamp01((speed - 1.5f) / 5.0f);
        float boostMult = isBoosting ? 1.25f : 1f;

        float perMeter = Mathf.Lerp(phasePerMeter, phasePerMeterRun, run) * boostMult;
        if (grounded && !isSliding) phase += speed * perMeter * dt;
        if (speed < 0.15f) phase = Mathf.MoveTowards(phase, 0f, dt * 4f);

        if (grounded && !wasGrounded) squash = (runner != null && runner.IsFastFalling) ? 1.35f : 1f;
        wasGrounded = grounded;
        squash = Mathf.MoveTowards(squash, 0f, dt * 6.5f);

        Vector3 right = transform.right;
        Vector3 fwd = transform.forward;

        // 4) 整体前倾 + 冲刺俯冲 + 换道侧倾（Banking）+ 滑铲低趴仰角
        if (model != null)
        {
            float baseLean = Mathf.Lerp(leanAngle, leanAngleRun, run) + (isBoosting ? 10f : 0f);
            float lean = Mathf.Lerp(baseLean, -36f, slideBlend); // 滑铲时身体后仰压低（绕脚底旋转，不插地）
            float sway = Mathf.Sin(phase) * swayRun * run * (1f - airBlend) * (1f - slideBlend);
            float bank = Mathf.Clamp(-vx * 1.45f, -18f, 18f);

            Quaternion targetRot = Quaternion.AngleAxis(lean, right) * Quaternion.AngleAxis(sway + bank, fwd);
            model.localRotation = Quaternion.Slerp(model.localRotation, targetRot, dt * 13f);

            // 滑铲时保持模型脚底略高于地面（+0.05m），彻底避免下半身与腿部穿进甲板
            Vector3 wantPos = modelRestPos + new Vector3(0f, 0.05f * slideBlend, 0.08f * slideBlend);
            model.localPosition = Vector3.Lerp(model.localPosition, wantPos, dt * 16f);

            // 落地弹性缩放（Squash & Stretch）+ 滑铲轻度压矮
            float sy = Mathf.Lerp(1f - squash * 0.15f * (1f - airBlend), 0.86f, slideBlend);
            float sxz = 1f + squash * 0.07f * (1f - airBlend);
            Vector3 targetScale = new Vector3(sxz, sy, sxz);
            model.localScale = Vector3.Lerp(model.localScale, targetScale, dt * 16f);
        }

        // 5) 大腿：地面跑动 ↔ 空中定住 ↔ 滑铲一前一后伸展
        float wobble = Mathf.Sin(Time.time * 7.5f) * jiggle;
        float legAirL = jumpTuck * 0.52f + wobble;
        float legAirR = jumpTuck * 0.30f - wobble * 0.8f;

        float legAmp = Mathf.Lerp(legSwing, legSwingRun, run) * (isBoosting ? 1.15f : 1f);
        float swingGround = Mathf.Sin(phase) * legAmp;
        float legL = Mathf.Lerp(swingGround, legAirL, airBlend);
        float legR = Mathf.Lerp(-swingGround, legAirR, airBlend);
        legL = Mathf.Lerp(legL, 48f, slideBlend);   // 前伸腿略微离地不插板
        legR = Mathf.Lerp(legR, 14f, slideBlend);   // 弯曲支撑腿收拢在地面上方

        SetWorld(leftUpLeg, lUpLegRest, Quaternion.AngleAxis(legL, right));
        SetWorld(rightUpLeg, rUpLegRest, Quaternion.AngleAxis(legR, right));
        SetWorld(hips, hipsRest, Quaternion.identity);

        // 6) 小腿
        float kneeAmp = Mathf.Lerp(kneeBend, kneeBendRun, run);
        float kneeGroundL = Mathf.Pow(Mathf.Max(0f, -Mathf.Sin(phase)), 0.8f) * kneeAmp;
        float kneeGroundR = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(phase)), 0.8f) * kneeAmp;
        float kneeAirL = jumpTuck * 1.05f + wobble * 1.1f;
        float kneeAirR = jumpTuck * 0.80f - wobble * 0.9f;
        float kneeL = Mathf.Lerp(kneeGroundL, kneeAirL, airBlend);
        float kneeR = Mathf.Lerp(kneeGroundR, kneeAirR, airBlend);
        kneeL = Mathf.Lerp(kneeL, 18f, slideBlend);
        kneeR = Mathf.Lerp(kneeR, 76f, slideBlend);

        SetWorld(leftLeg, lLegRest, Quaternion.AngleAxis(-kneeL, right));
        SetWorld(rightLeg, rLegRest, Quaternion.AngleAxis(-kneeR, right));

        // 7) 手臂：与腿反相；滑铲时向两侧平展保持平衡
        float armAmp = Mathf.Lerp(armSwing, armSwingRun, run);
        float armSwingNow = -Mathf.Sin(phase) * armAmp;
        float elbow = Mathf.Lerp(elbowBendWalk, elbowBendRun, run);
        float flare = armFlareRun * run;

        float armL = Mathf.Lerp(armSwingNow, -55f, airBlend);
        float armR = Mathf.Lerp(-armSwingNow, 55f, airBlend);
        armL = Mathf.Lerp(armL, -25f, slideBlend);
        armR = Mathf.Lerp(armR, -25f, slideBlend);

        float flareNow = Mathf.Lerp(flare * (1f - airBlend), 46f, slideBlend);
        float elbowNow = Mathf.Lerp(elbow * (1f - airBlend * 0.5f), 28f, slideBlend);

        SetWorld(leftArm, lArmRest,
            Quaternion.AngleAxis(armL, right) * Quaternion.AngleAxis(-flareNow, fwd));
        SetWorld(rightArm, rArmRest,
            Quaternion.AngleAxis(armR, right) * Quaternion.AngleAxis(flareNow, fwd));
        SetWorld(leftForeArm, lForeArmRest, Quaternion.AngleAxis(-elbowNow, right));
        SetWorld(rightForeArm, rForeArmRest, Quaternion.AngleAxis(-elbowNow, right));

        // 8) 身体弹跳
        float hop = Mathf.Abs(Mathf.Sin(phase * 2f));
        float bob = hop * Mathf.Lerp(bobHeight, bobHeightRun, run) * (1f - airBlend) * (1f - slideBlend);
        hips.localPosition = hipsRestPos + new Vector3(0f, bob - squash * 0.06f, 0f);

        // 9) 头部：冲刺抬头向前看，滑铲抬头保持视线向前
        if (head != null)
        {
            float h = Mathf.Lerp(8f, -10f, run);
            h = Mathf.Lerp(h, 24f, slideBlend);
            float nod = Mathf.Sin(phase * 2f) * headNodRun * run * (1f - airBlend) * (1f - slideBlend);
            SetWorld(head, headRest, Quaternion.AngleAxis(h + nod, right));
        }
    }

    void ApplyIdlePose(float dt)
    {
        float t = Time.time;
        float breath = Mathf.Sin(t * 2.6f);
        Vector3 right = transform.right;
        Vector3 fwd = transform.forward;

        if (model != null)
        {
            model.localPosition = Vector3.Lerp(model.localPosition, modelRestPos, dt * 8f);
            model.localScale = Vector3.Lerp(model.localScale, Vector3.one, dt * 8f);
            Quaternion idleRot = Quaternion.AngleAxis(breath * 1.5f, right);
            model.localRotation = Quaternion.Slerp(model.localRotation, idleRot, dt * 8f);
        }

        hips.localPosition = hipsRestPos + new Vector3(0f, breath * 0.014f, 0f);
        SetWorld(hips, hipsRest, Quaternion.identity);
        SetWorld(leftUpLeg, lUpLegRest, Quaternion.identity);
        SetWorld(rightUpLeg, rUpLegRest, Quaternion.identity);
        SetWorld(leftLeg, lLegRest, Quaternion.identity);
        SetWorld(rightLeg, rLegRest, Quaternion.identity);

        float armBreath = 5f + breath * 3f;
        SetWorld(leftArm, lArmRest, Quaternion.AngleAxis(-armBreath, fwd));
        SetWorld(rightArm, rArmRest, Quaternion.AngleAxis(armBreath, fwd));
        SetWorld(leftForeArm, lForeArmRest, Quaternion.AngleAxis(-14f, right));
        SetWorld(rightForeArm, rForeArmRest, Quaternion.AngleAxis(-14f, right));

        if (head != null)
        {
            float lookYaw = Mathf.Sin(t * 1.1f) * 10f;
            float lookPitch = Mathf.Sin(t * 2.2f) * 3f;
            SetWorld(head, headRest, Quaternion.AngleAxis(lookYaw, Vector3.up) * Quaternion.AngleAxis(lookPitch, right));
        }
    }

    void ApplyDeadPose(float dt)
    {
        Vector3 right = transform.right;
        Vector3 fwd = transform.forward;

        if (model != null)
        {
            Quaternion fallRot = Quaternion.AngleAxis(-55f * deadBlend, right) * Quaternion.AngleAxis(12f * deadBlend, fwd);
            model.localRotation = Quaternion.Slerp(model.localRotation, fallRot, dt * 10f);
            Vector3 fallPos = modelRestPos + new Vector3(0f, -0.22f * deadBlend, -0.18f * deadBlend);
            model.localPosition = Vector3.Lerp(model.localPosition, fallPos, dt * 10f);
            model.localScale = Vector3.Lerp(model.localScale, Vector3.one, dt * 10f);
        }

        SetWorld(leftUpLeg, lUpLegRest, Quaternion.AngleAxis(25f * deadBlend, right));
        SetWorld(rightUpLeg, rUpLegRest, Quaternion.AngleAxis(15f * deadBlend, right));
        SetWorld(leftArm, lArmRest, Quaternion.AngleAxis(-45f * deadBlend, right) * Quaternion.AngleAxis(-30f * deadBlend, fwd));
        SetWorld(rightArm, rArmRest, Quaternion.AngleAxis(-35f * deadBlend, right) * Quaternion.AngleAxis(30f * deadBlend, fwd));
    }

    void SetWorld(Transform bone, Quaternion rest, Quaternion worldDelta)
    {
        if (bone == null) return;
        var parentRot = bone.parent != null ? bone.parent.rotation : Quaternion.identity;
        Quaternion localDelta = Quaternion.Inverse(parentRot) * worldDelta * parentRot;
        bone.localRotation = localDelta * rest;
    }

    bool CheckGrounded()
    {
        Vector3 feet = transform.position + Vector3.down * 0.48f;
        return Physics.Raycast(feet, Vector3.down, 0.12f, ~0, QueryTriggerInteraction.Ignore);
    }
}
