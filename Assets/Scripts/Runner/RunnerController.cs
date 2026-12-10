using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

/// <summary>
/// 跑酷核心控制器：完整状态机（待机/奔跑/暂停/结束）+ 丝滑三车道换道 + 干脆跳跃（土狼时间+输入缓冲）
/// + 滑铲与空中速降 + 护盾/磁铁/冲刺带 + 连击与高分纪录。
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class RunnerController : MonoBehaviour
{
    public enum GameState
    {
        Intro,
        Ready,
        Playing,
        Paused,
        Dead
    }

    public static RunnerController Instance { get; private set; }

    [Header("前进速度")]
    public float startSpeed = 8.5f;
    public float maxSpeed = 19.5f;
    public float accelPerSecond = 0.28f;
    public float speed = 8.5f;

    [Header("车道与换道")]
    public int lane = 1;                  // 0=左 1=中 2=右
    public float laneWidth = 3f;
    public float laneFollow = 14f;        // 保留旧字段，内部使用丝滑高速切换

    [Header("跳跃与滑铲")]
    public float jumpSpeed = 11.2f;       // 干脆高跳初速
    public float extraGravity = 20f;      // 额外重力，消除“飘”的感觉
    public float fastFallSpeed = 19f;     // 空中按 S 快速下坠速度
    public float slideDuration = 0.68f;   // 滑铲持续时间

    [Header("开场运镜")]
    public float introDuration = 2.0f;

    [Header("状态")]
    public bool dead;

    public GameState State { get; private set; } = GameState.Intro;
    public float IntroProgress => introDuration > 0.01f ? Mathf.Clamp01(introElapsed / introDuration) : 1f;
    public bool IsGrounded { get; private set; } = true;
    public bool IsSliding => slideTimer > 0f;
    public bool IsFastFalling => fastFalling;
    public bool HasShield => shieldTimer > 0f;
    public bool HasMagnet => magnetTimer > 0f;
    public bool IsBoosting => boostTimer > 0f;
    public bool IsInvincible => invulnTimer > 0f || boostTimer > 0f;

    public float ShieldRemaining => Mathf.Max(0f, shieldTimer);
    public float ShieldDurationMax => shieldMaxDuration;
    public float MagnetRemaining => Mathf.Max(0f, magnetTimer);
    public float MagnetDurationMax => magnetMaxDuration;
    public float BoostRemaining => Mathf.Max(0f, boostTimer);
    public float BoostDurationMax => boostMaxDuration;

    public float SpeedRatio => Mathf.InverseLerp(baseStartSpeed, baseMaxSpeed, speed);
    public float LateralVelocity => currentVelX;
    public float Distance => Mathf.Max(0f, transform.position.z - startZ);

    public int Coins { get; private set; }
    public int Combo { get; private set; }
    public int MaxCombo { get; private set; }
    public int Multiplier => 1 + Mathf.Min(4, Combo / 5);
    public int TotalScore => Mathf.FloorToInt(Distance * 2f) + bonusScore;
    public bool IsNewBest { get; private set; }
    public int BestScore { get; private set; }
    public int BestDistance { get; private set; }

    Rigidbody rb;
    BoxCollider box;
    RunnerVFX vfx;
    Renderer[] playerRenderers;

    float startZ;
    float introElapsed;
    float baseStartSpeed;
    float baseMaxSpeed;
    float currentVelX;

    float coyoteTimer;
    float jumpBufferTimer;
    float jumpGraceTimer;
    float slideTimer;
    bool fastFalling;
    bool queueSlideOnLand;
    bool wasGrounded = true;

    float shieldTimer, shieldMaxDuration = 14f;
    float magnetTimer, magnetMaxDuration = 9f;
    float boostTimer, boostMaxDuration = 2.4f;
    float invulnTimer;

    float comboTimer;
    int bonusScore;
    int nextMilestone = 150;
    float deadElapsed;

    // 手机触屏滑动手势状态
    Vector2 touchStartPos;
    bool touchTracking;
    bool touchConsumed;

    public static bool IsMobilePlatform
    {
        get
        {
#if UNITY_ANDROID || UNITY_IOS
            return true;
#else
            return Application.isMobilePlatform;
#endif
        }
    }

    readonly Vector3 standColSize = new Vector3(0.68f, 0.96f, 0.68f);
    readonly Vector3 standColCenter = new Vector3(0f, -0.02f, 0f);
    readonly Vector3 slideColSize = new Vector3(0.68f, 0.44f, 0.72f);
    readonly Vector3 slideColCenter = new Vector3(0f, -0.28f, 0f);

    void Awake()
    {
        Instance = this;
        Time.timeScale = 1f;
        if (IsMobilePlatform)
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
        }

        rb = GetComponent<Rigidbody>();
        box = GetComponent<BoxCollider>();
        rb.isKinematic = false;
        rb.useGravity = true;
        rb.constraints = RigidbodyConstraints.FreezeRotation;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

        // 零摩擦物理材质，防止角色在地面高速奔跑/滑铲时产生任何卡滞
        if (box != null)
        {
            var zeroFric = new PhysicMaterial("RunnerZeroFriction")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                bounciness = 0f,
                frictionCombine = PhysicMaterialCombine.Minimum,
                bounceCombine = PhysicMaterialCombine.Minimum
            };
            box.material = zeroFric;
        }

        // 自动升级场景中保存的旧参数，让手感直接变得干脆爽快
        if (jumpSpeed < 9.5f) jumpSpeed = 11.2f;
        if (startSpeed < 8.0f) startSpeed = 8.8f;
        if (maxSpeed < 18.0f) maxSpeed = 20f;
        if (laneFollow < 12f) laneFollow = 14.5f;
        baseStartSpeed = startSpeed;
        baseMaxSpeed = maxSpeed;
        speed = 0f;

        if (box != null)
        {
            box.size = standColSize;
            box.center = standColCenter;
        }

        // 关闭旧版无用的 PlayerAnimator，避免警告或干扰
        var oldAnim = GetComponent<PlayerAnimator>();
        if (oldAnim != null) oldAnim.enabled = false;

        BestScore = PlayerPrefs.GetInt("Runner_BestScore", 0);
        BestDistance = PlayerPrefs.GetInt("Runner_BestDist", 0);

        playerRenderers = GetComponentsInChildren<Renderer>(true);
    }

    void Start()
    {
        startZ = transform.position.z;
        RunnerAudio.EnsureInstance();
        RunnerVoice.EnsureInstance();
        vfx = RunnerVFX.AttachTo(this);
        RunnerEnvironment.EnsureInstance();
    }

    void Update()
    {
        // PC 端支持 Alt + Enter 随时切换全屏/窗口
        if (!IsMobilePlatform && (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt)) && Input.GetKeyDown(KeyCode.Return))
        {
            Screen.fullScreen = !Screen.fullScreen;
        }

        // 开场 2 秒运镜：从角色背后绕到前面再转回游戏开始视角（按键或轻触屏幕可提前跳过直接开跑）
        if (State == GameState.Intro)
        {
            introElapsed += Time.deltaTime;
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow) || CheckScreenTap())
            {
                introElapsed = introDuration;
                State = GameState.Ready;
                StartRun();
                return;
            }
            if (introElapsed >= introDuration)
            {
                introElapsed = introDuration;
                State = GameState.Ready;
            }
            return;
        }

        // 待机状态：等待玩家点击或按空格/W/上箭头（或手机轻触屏幕）开跑
        if (State == GameState.Ready)
        {
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow) || CheckScreenTap())
            {
                StartRun();
            }
            return;
        }

        // 暂停切换（手机端支持系统返回键 Escape 呼出暂停）
        if (State == GameState.Playing || State == GameState.Paused)
        {
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P))
            {
                TogglePause();
                return;
            }
        }

        if (State == GameState.Paused)
        {
            if (Input.GetKeyDown(KeyCode.R)) RestartRun();
            return;
        }

        if (State == GameState.Dead)
        {
            deadElapsed += Time.unscaledDeltaTime;
            if (deadElapsed > 0.35f && (Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.Space)))
            {
                RestartRun();
            }
            return;
        }

        float dt = Time.deltaTime;

        // 1) 输入读取：手机触屏滑动手势 + 电脑键盘操作
        ProcessTouchSwipeInput();

        if (!IsMobilePlatform)
        {
            if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) ChangeLane(-1);
            if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) ChangeLane(1);

            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow))
            {
                jumpBufferTimer = 0.14f;
            }

            if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow))
            {
                TriggerSlideOrFastFall();
            }
        }

        // 2) 贴地检测、土狼时间与落地反馈
        if (jumpGraceTimer > 0f)
        {
            jumpGraceTimer -= dt;
            IsGrounded = false;
        }
        else
        {
            IsGrounded = CheckGrounded();
        }

        if (IsGrounded && rb.velocity.y <= 0.5f)
        {
            coyoteTimer = 0.10f;
            if (!wasGrounded)
            {
                OnLanded();
            }
        }
        else
        {
            coyoteTimer = Mathf.Max(0f, coyoteTimer - dt);
        }
        wasGrounded = IsGrounded;

        // 3) 跳跃缓冲消费
        if (jumpBufferTimer > 0f)
        {
            jumpBufferTimer -= dt;
            if (coyoteTimer > 0f)
            {
                ExecuteJump();
                jumpBufferTimer = 0f;
                coyoteTimer = 0f;
            }
        }

        // 4) 滑铲计时与碰撞盒恢复
        if (slideTimer > 0f)
        {
            slideTimer -= dt;
            if (slideTimer <= 0f) EndSlide();
        }

        // 5) 速度曲线与加速带
        speed = Mathf.MoveTowards(speed, baseMaxSpeed, accelPerSecond * dt);

        // 6) 增益与连击计时
        if (shieldTimer > 0f) shieldTimer = Mathf.Max(0f, shieldTimer - dt);
        if (magnetTimer > 0f) magnetTimer = Mathf.Max(0f, magnetTimer - dt);
        if (boostTimer > 0f) boostTimer = Mathf.Max(0f, boostTimer - dt);

        if (invulnTimer > 0f)
        {
            invulnTimer = Mathf.Max(0f, invulnTimer - dt);
            SetVisualBlink(invulnTimer > 0f && Mathf.FloorToInt(Time.time * 18f) % 2 == 0);
            if (invulnTimer <= 0f) SetVisualBlink(false);
        }

        if (comboTimer > 0f)
        {
            comboTimer -= dt;
            if (comboTimer <= 0f) Combo = 0;
        }

        // 7) 里程碑检查
        if (Distance >= nextMilestone)
        {
            RunnerHUD.ShowBanner("★ 突破 " + nextMilestone + " 米！海风加速！");
            if (RunnerAudio.Instance != null) RunnerAudio.Instance.PlayMilestone();
            if (RunnerVoice.Instance != null) RunnerVoice.Instance.PlayMilestone();
            nextMilestone += 150;
        }

        // 掉出赛道保底处理
        if (transform.position.y < -4f) Die();
    }

    void FixedUpdate()
    {
        if (State == GameState.Intro || State == GameState.Ready)
        {
            if (!rb.isKinematic) rb.velocity = new Vector3(0f, rb.velocity.y, 0f);
            currentVelX = 0f;
            return;
        }

        if (State != GameState.Playing)
        {
            if (!rb.isKinematic) rb.velocity = Vector3.zero;
            currentVelX = 0f;
            return;
        }

        float targetX = (lane - 1) * laneWidth;
        float diff = targetX - rb.position.x;
        float desiredVx = Mathf.Clamp(diff * laneFollow, -20f, 20f);
        currentVelX = desiredVx;

        Vector3 v = rb.velocity;
        v.x = desiredVx;
        v.z = speed + (IsBoosting ? 6.0f : 0f);

        // 加重重力，让跳跃曲线脆爽利落
        if (!IsGrounded || v.y > 0.1f)
        {
            float grav = v.y > 0f ? extraGravity * 0.92f : extraGravity * 1.25f;
            v.y -= grav * Time.fixedDeltaTime;
        }

        if (fastFalling)
        {
            v.y = Mathf.Min(v.y, -fastFallSpeed);
        }

        rb.velocity = v;
    }

    // ---------- 状态流转 ----------

    public void StartRun()
    {
        if (State != GameState.Ready) return;
        State = GameState.Playing;
        speed = baseStartSpeed;
        if (RunnerAudio.Instance != null) RunnerAudio.Instance.PlayLaneSwitch();
        if (RunnerVoice.Instance != null) RunnerVoice.Instance.PlayStart();
        RunnerHUD.ShowToast(
            IsMobilePlatform
                ? "左右滑动换道 · 上滑跳跃 · 下滑滑铲/速降"
                : "A / D 换道 · 空格跳跃 · S 滑铲/速降",
            3.2f);
    }

    // ---------- 手机触屏手势识别 ----------

    bool CheckScreenTap()
    {
        if (Input.touchCount <= 0) return false;
        Touch t = Input.GetTouch(0);
        if (t.phase != TouchPhase.Began) return false;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(t.fingerId)) return false;
        return true;
    }

    void ProcessTouchSwipeInput()
    {
        if (Input.touchCount <= 0)
        {
            touchTracking = false;
            touchConsumed = false;
            return;
        }

        Touch t = Input.GetTouch(0);
        if (t.phase == TouchPhase.Began)
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(t.fingerId))
            {
                touchTracking = false;
                return;
            }
            touchStartPos = t.position;
            touchTracking = true;
            touchConsumed = false;
        }
        else if (touchTracking && !touchConsumed && (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Ended))
        {
            Vector2 delta = t.position - touchStartPos;
            float minSwipe = Mathf.Max(28f, Mathf.Min(Screen.width, Screen.height) * 0.045f);
            if (delta.magnitude >= minSwipe)
            {
                touchConsumed = true;
                if (Mathf.Abs(delta.x) > Mathf.Abs(delta.y))
                {
                    ChangeLane(delta.x > 0f ? 1 : -1);
                }
                else
                {
                    if (delta.y > 0f) jumpBufferTimer = 0.16f;
                    else TriggerSlideOrFastFall();
                }
            }
        }
        else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
        {
            touchTracking = false;
            touchConsumed = false;
        }
    }

    public void TogglePause()
    {
        if (State == GameState.Playing)
        {
            State = GameState.Paused;
            Time.timeScale = 0f;
        }
        else if (State == GameState.Paused)
        {
            State = GameState.Playing;
            Time.timeScale = 1f;
        }
    }

    public void RestartRun()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // ---------- 动作 ----------

    void ChangeLane(int dir)
    {
        int next = Mathf.Clamp(lane + dir, 0, 2);
        if (next == lane) return;
        lane = next;

        if (RunnerAudio.Instance != null) RunnerAudio.Instance.PlayLaneSwitch();
        if (vfx != null) vfx.EmitLaneDash(transform.position, dir);
        if (RunnerCamera.Instance != null) RunnerCamera.Instance.NudgeRoll(-dir * 2.2f);
    }

    void ExecuteJump()
    {
        if (IsSliding) EndSlide();
        fastFalling = false;
        queueSlideOnLand = false;

        Vector3 v = rb.velocity;
        v.y = jumpSpeed;
        rb.velocity = v;
        IsGrounded = false;
        wasGrounded = false;
        jumpGraceTimer = 0.12f;

        if (RunnerAudio.Instance != null) RunnerAudio.Instance.PlayJump();
        if (vfx != null) vfx.EmitJumpBurst(transform.position + Vector3.down * 0.48f);
    }

    void TriggerSlideOrFastFall()
    {
        if (!IsGrounded)
        {
            fastFalling = true;
            queueSlideOnLand = true;
            if (RunnerAudio.Instance != null) RunnerAudio.Instance.PlaySlide();
            return;
        }
        StartSlide();
    }

    void StartSlide()
    {
        slideTimer = slideDuration;
        if (box != null)
        {
            box.size = slideColSize;
            box.center = slideColCenter;
        }
        if (RunnerAudio.Instance != null) RunnerAudio.Instance.PlaySlide();
    }

    void EndSlide()
    {
        slideTimer = 0f;
        if (box != null)
        {
            box.size = standColSize;
            box.center = standColCenter;
        }
    }

    void OnLanded()
    {
        bool wasHeavy = fastFalling;
        fastFalling = false;

        if (RunnerAudio.Instance != null) RunnerAudio.Instance.PlayLand();
        if (vfx != null) vfx.EmitLandSplash(transform.position + Vector3.down * 0.48f, wasHeavy);
        if (wasHeavy && RunnerCamera.Instance != null) RunnerCamera.Instance.Shake(0.14f, 0.12f);

        if (queueSlideOnLand)
        {
            queueSlideOnLand = false;
            StartSlide();
        }
    }

    bool CheckGrounded()
    {
        // 从角色中心（路面上方约 0.5m）向下做三点射线检测，避免起点与路面重叠被 PhysX 忽略，并过滤自身碰撞体
        float rayLen = 0.62f;
        Vector3 center = transform.position;
        if (HitGroundRay(center, rayLen)) return true;
        if (HitGroundRay(center + new Vector3(0.22f, 0f, 0f), rayLen)) return true;
        if (HitGroundRay(center + new Vector3(-0.22f, 0f, 0f), rayLen)) return true;
        return false;
    }

    bool HitGroundRay(Vector3 origin, float distance)
    {
        var hits = Physics.RaycastAll(origin, Vector3.down, distance, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            var h = hits[i];
            if (h.collider == null) continue;
            if (h.collider == box || h.collider.transform.IsChildOf(transform)) continue;
            if (h.normal.y > 0.5f) return true;
        }
        return false;
    }

    // ---------- 收集与增益 ----------

    public void CollectCoin(int value, Vector3 worldPos)
    {
        if (State != GameState.Playing) return;
        Coins += value;
        Combo++;
        if (Combo > MaxCombo) MaxCombo = Combo;
        comboTimer = 2.4f;
        bonusScore += value * 10 * Multiplier;

        RunnerHUD.AddScore(value);
        if (RunnerAudio.Instance != null) RunnerAudio.Instance.PlayCoin(Combo);
        if (RunnerVoice.Instance != null) RunnerVoice.Instance.PlayCoinIfReady(Combo);
        if (vfx != null) vfx.EmitCoinPickup(worldPos, Combo >= 5);
    }

    public void ActivateShield(float duration = 14f)
    {
        shieldMaxDuration = duration;
        shieldTimer = duration;
        bonusScore += 50;
        if (RunnerAudio.Instance != null) RunnerAudio.Instance.PlayPowerup();
        if (RunnerVoice.Instance != null) RunnerVoice.Instance.PlayShield();
        if (vfx != null) vfx.EmitPowerupPickup(transform.position, new Color(0.35f, 0.90f, 1f));
        RunnerHUD.ShowToast("● 泡泡护盾已展开！可抵挡一次碰撞", 2.2f);
    }

    public void ActivateMagnet(float duration = 9f)
    {
        magnetMaxDuration = duration;
        magnetTimer = duration;
        bonusScore += 50;
        if (RunnerAudio.Instance != null) RunnerAudio.Instance.PlayPowerup();
        if (RunnerVoice.Instance != null) RunnerVoice.Instance.PlayMagnet();
        if (vfx != null) vfx.EmitPowerupPickup(transform.position, new Color(1f, 0.82f, 0.25f));
        RunnerHUD.ShowToast("★ 海星磁铁激活！自动吸附全道米饭", 2.2f);
    }

    public void ActivateBoost(float duration = 2.2f)
    {
        boostMaxDuration = duration;
        boostTimer = Mathf.Max(boostTimer, duration);
        bonusScore += 80;
        if (RunnerAudio.Instance != null) RunnerAudio.Instance.PlayBoost();
        if (RunnerVoice.Instance != null) RunnerVoice.Instance.PlayBoost();
        if (vfx != null) vfx.EmitPowerupPickup(transform.position, new Color(0.25f, 1f, 0.85f));
        if (RunnerCamera.Instance != null) RunnerCamera.Instance.Shake(0.16f, 0.12f);
        RunnerHUD.ShowToast("» 海浪冲刺！无敌破障！", 1.8f);
    }

    // ---------- 碰撞与护盾容错 ----------

    void OnCollisionEnter(Collision c)
    {
        if (State != GameState.Playing) return;
        var obs = c.gameObject.GetComponentInParent<ObstacleMarker>();
        if (obs == null) return;

        // 冲刺中或无敌帧中直接撞碎障碍并奖励加分
        if (IsInvincible)
        {
            SmashObstacle(obs, true);
            return;
        }

        // 有护盾则碎盾免死
        if (HasShield)
        {
            shieldTimer = 0f;
            invulnTimer = 1.25f;
            SmashObstacle(obs, false);
            if (RunnerAudio.Instance != null) RunnerAudio.Instance.PlayShieldBreak();
            if (RunnerVoice.Instance != null) RunnerVoice.Instance.PlayShieldBreak();
            if (vfx != null) vfx.EmitShieldBreak(transform.position);
            if (RunnerCamera.Instance != null) RunnerCamera.Instance.Shake(0.32f, 0.28f);
            RunnerHUD.ShowToast("◆ 护盾抵挡了一次撞击！", 1.8f);
            return;
        }

        Die();
    }

    void SmashObstacle(ObstacleMarker obs, bool giveBonus)
    {
        if (obs == null) return;
        if (vfx != null) vfx.EmitShieldBreak(obs.transform.position);
        if (giveBonus)
        {
            bonusScore += 60;
            if (RunnerCamera.Instance != null) RunnerCamera.Instance.Shake(0.15f, 0.12f);
        }
        Destroy(obs.gameObject);
    }

    void SetVisualBlink(bool hidden)
    {
        if (playerRenderers == null) return;
        for (int i = 0; i < playerRenderers.Length; i++)
        {
            var r = playerRenderers[i];
            if (r == null) continue;
            // 只闪烁角色模型自身的 SkinnedMeshRenderer / MeshRenderer，不干扰特效与旧隐藏 Cube
            if (r.gameObject == gameObject) continue;
            if (r.name.StartsWith("VFX_")) continue;
            if (r is SkinnedMeshRenderer) r.enabled = !hidden;
        }
    }

    public void Die()
    {
        if (State == GameState.Dead) return;
        State = GameState.Dead;
        dead = true;
        deadElapsed = 0f;
        speed = 0f;
        Combo = 0;
        SetVisualBlink(false);

        if (rb != null)
        {
            rb.velocity = Vector3.zero;
            rb.isKinematic = true;
        }

        int finalScore = TotalScore;
        int finalDist = Mathf.FloorToInt(Distance);
        if (finalScore > BestScore)
        {
            BestScore = finalScore;
            IsNewBest = true;
            PlayerPrefs.SetInt("Runner_BestScore", BestScore);
        }
        if (finalDist > BestDistance)
        {
            BestDistance = finalDist;
            PlayerPrefs.SetInt("Runner_BestDist", BestDistance);
        }
        PlayerPrefs.Save();

        if (RunnerAudio.Instance != null)
        {
            RunnerAudio.Instance.PlayHit();
            RunnerAudio.Instance.PlayGameOverJingle();
        }
        if (RunnerVoice.Instance != null) RunnerVoice.Instance.PlayFail();
        if (vfx != null) vfx.EmitCrash(transform.position);
        if (RunnerCamera.Instance != null) RunnerCamera.Instance.Shake(0.40f, 0.35f);
    }
}
