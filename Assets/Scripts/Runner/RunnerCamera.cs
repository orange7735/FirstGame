using UnityEngine;

/// <summary>
/// 跑酷动态相机：待机展示视角 → 平滑切入第三人称跟跑视角 + 横向柔性缓冲 +
/// 速度/冲刺动态 FOV + 换道微倾（Dutch Roll）+ 撞击/破盾震屏。
/// </summary>
public class RunnerCamera : MonoBehaviour
{
    public static RunnerCamera Instance { get; private set; }

    public Vector3 offset = new Vector3(0f, 4.1f, -8.2f);
    public float smooth = 8f;

    Camera cam;
    Transform target;
    RunnerController runner;

    float baseFov = 60f;
    float currentRoll;
    float targetRoll;
    float shakeTimer;
    float shakeMagnitude;
    float currentCamY;

    void Awake()
    {
        Instance = this;
        cam = GetComponent<Camera>();
        if (cam != null)
        {
            baseFov = cam.fieldOfView;
            cam.farClipPlane = 240f;
        }
    }

    void Start()
    {
        runner = RunnerController.Instance;
        if (runner != null)
        {
            target = runner.transform;
            currentCamY = target.position.y + offset.y;
        }
    }

    public void Shake(float duration, float magnitude)
    {
        shakeTimer = Mathf.Max(shakeTimer, duration);
        shakeMagnitude = Mathf.Max(shakeMagnitude, magnitude);
    }

    public void NudgeRoll(float degrees)
    {
        targetRoll = Mathf.Clamp(targetRoll + degrees, -4.5f, 4.5f);
    }

    void LateUpdate()
    {
        if (target == null)
        {
            if (RunnerController.Instance != null)
            {
                runner = RunnerController.Instance;
                target = runner.transform;
                currentCamY = target.position.y + offset.y;
            }
            else return;
        }

        float dt = Time.deltaTime;
        if (dt <= 0.0001f) dt = Time.unscaledDeltaTime;

        bool isIntro = runner != null && runner.State == RunnerController.GameState.Intro;
        bool isReady = runner != null && runner.State == RunnerController.GameState.Ready;

        // 标准游戏开始/跟跑的精确落位，确保运镜结尾与正式开跑零跳变衔接
        float playStartY = target.position.y * 0.48f + offset.y;
        Vector3 playStartPos = new Vector3(target.position.x * 0.58f + offset.x, playStartY, target.position.z + offset.z);
        Vector3 playStartLook = new Vector3(target.position.x * 0.42f, target.position.y * 0.35f + 1.15f, target.position.z + 9.5f);

        if (isIntro)
        {
            float p = runner.IntroProgress; // 0 -> 1 (约 2.0 秒)

            // 平滑 360° 环绕：0°(正背后) -> 180°(正前方特写，略微放慢停留) -> 360°(回到正背后)
            float eased = p * p * (3f - 2f * p); // SmoothStep
            float frontPause = eased - 0.055f * Mathf.Sin(eased * Mathf.PI * 2f);
            float rad = frontPause * Mathf.PI * 2f;

            // 半径与高度：背后(5.4m, 2.3m) -> 前方近景特写(3.1m, 1.45m) -> 背后游戏开始机位(8.2m, 4.1m)
            float frontFactor = Mathf.Sin(p * Mathf.PI); // 0 -> 1(正前) -> 0
            float endBlend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.0f, p));

            float baseRadius = Mathf.Lerp(5.4f, Mathf.Abs(offset.z), endBlend);
            float radius = Mathf.Lerp(baseRadius, 3.1f, frontFactor * 0.85f);

            float baseHeight = Mathf.Lerp(2.3f, playStartY - target.position.y, endBlend);
            float height = Mathf.Lerp(baseHeight, 1.45f, frontFactor * 0.85f);

            Vector3 orbitPos = target.position + new Vector3(Mathf.Sin(rad) * radius, height, -Mathf.Cos(rad) * radius);
            // 尾段 0.82 -> 1.0 精确吸附到游戏开始的最终机位
            float snapEnd = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.80f, 1.0f, p));
            transform.position = Vector3.Lerp(orbitPos, playStartPos, snapEnd);

            // 注视点：前半段聚焦主角脸/上半身，后半段平滑抬向前方海滨赛道
            Vector3 charFocus = target.position + new Vector3(0f, 0.72f, 0f);
            Vector3 introLook = Vector3.Lerp(charFocus, playStartLook, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 1.0f, p)));
            transform.rotation = Quaternion.LookRotation((introLook - transform.position).normalized, Vector3.up);

            if (cam != null)
            {
                float introFov = Mathf.Lerp(baseFov, 49f, frontFactor * (1f - endBlend * 0.5f));
                cam.fieldOfView = Mathf.Lerp(introFov, baseFov, snapEnd);
            }
            currentCamY = transform.position.y;
            return;
        }

        Vector3 wantPos;
        Vector3 lookPoint;
        float wantFov = baseFov;

        if (isReady)
        {
            // 运镜完成后稳稳停在“游戏开始的样子”（标准背后视角 + 极轻柔呼吸感）
            float breath = Mathf.Sin(Time.time * 1.4f) * 0.08f;
            wantPos = playStartPos + new Vector3(0f, breath, 0f);
            lookPoint = playStartLook;
            wantFov = baseFov;
        }
        else
        {
            // 跑酷中：横向柔跟 58%，保持三车道始终在画面中央；滑铲轻微压低机位
            float slideDrop = (runner != null && runner.IsSliding) ? -0.38f : 0f;
            float boostBack = (runner != null && runner.IsBoosting) ? -0.9f : 0f;

            float wantY = target.position.y * 0.48f + offset.y + slideDrop;
            currentCamY = Mathf.Lerp(currentCamY, wantY, dt * 6.5f);

            float wantX = target.position.x * 0.58f + offset.x;
            float wantZ = target.position.z + offset.z + boostBack;
            wantPos = new Vector3(wantX, currentCamY, wantZ);

            lookPoint = new Vector3(target.position.x * 0.42f, target.position.y * 0.35f + 1.15f, target.position.z + 9.5f);

            if (runner != null)
            {
                wantFov = baseFov + runner.SpeedRatio * 7.5f + (runner.IsBoosting ? 7.5f : 0f);
            }
        }

        // 震屏偏移
        Vector3 shakeOffset = Vector3.zero;
        if (shakeTimer > 0f)
        {
            shakeTimer = Mathf.Max(0f, shakeTimer - Time.unscaledDeltaTime);
            float falloff = Mathf.Clamp01(shakeTimer * 4f);
            shakeOffset = new Vector3(
                (Random.value * 2f - 1f) * shakeMagnitude * falloff,
                (Random.value * 2f - 1f) * shakeMagnitude * falloff,
                0f
            );
            if (shakeTimer <= 0f) shakeMagnitude = 0f;
        }

        float posLerp = isReady ? 4.5f : smooth;
        transform.position = Vector3.Lerp(transform.position, wantPos, Mathf.Clamp01(posLerp * dt)) + shakeOffset;

        // 动态 FOV 平滑过渡
        if (cam != null)
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, wantFov, Mathf.Clamp01(dt * 5.5f));

        // 注视点 + 换道微倾 Roll
        Quaternion lookRot = Quaternion.LookRotation((lookPoint - transform.position).normalized, Vector3.up);
        targetRoll = Mathf.Lerp(targetRoll, 0f, Mathf.Clamp01(dt * 6f));
        float bankRoll = (runner != null && !isReady) ? Mathf.Clamp(-runner.LateralVelocity * 0.16f, -2.5f, 2.5f) : 0f;
        currentRoll = Mathf.Lerp(currentRoll, targetRoll + bankRoll, Mathf.Clamp01(dt * 8f));
        transform.rotation = lookRot * Quaternion.Euler(0f, 0f, currentRoll);
    }
}
