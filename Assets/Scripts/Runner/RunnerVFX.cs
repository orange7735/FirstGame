using UnityEngine;

/// <summary>
/// 跑酷粒子与视觉特效总控：全部采用运行时程序化柔和光点贴图，零外部资源依赖。
/// 包含：脚步水雾、落地水花环、滑铲水花、换道微风、珍珠拾取星光、护盾泡泡/破盾爆裂、磁铁光环、加速风线、撞击星花。
/// </summary>
public class RunnerVFX : MonoBehaviour
{
    public static RunnerVFX Instance { get; private set; }

    ParticleSystem footSpray;
    ParticleSystem slideSpray;
    ParticleSystem speedLines;
    GameObject shieldBubble;
    GameObject magnetRing;
    Material shieldMat;
    Material magnetMat;

    static Material particleAdditiveMat;
    static Material particleAlphaMat;
    static Texture2D softDotTex;

    RunnerController runner;

    public static RunnerVFX AttachTo(RunnerController rc)
    {
        if (rc == null) return null;
        var existing = rc.GetComponent<RunnerVFX>();
        if (existing != null) return existing;
        return rc.gameObject.AddComponent<RunnerVFX>();
    }

    void Awake()
    {
        Instance = this;
        runner = GetComponent<RunnerController>();
        EnsureSharedResources();
        BuildPlayerEffects();
    }

    void Update()
    {
        if (runner == null) return;

        bool runningOnGround = runner.State == RunnerController.GameState.Playing
                            && runner.IsGrounded && !runner.IsSliding;

        // 脚步水雾随速度调节
        if (footSpray != null)
        {
            var em = footSpray.emission;
            em.rateOverTime = runningOnGround ? Mathf.Lerp(10f, 28f, runner.SpeedRatio) : 0f;
        }

        // 滑铲水花尾迹
        if (slideSpray != null)
        {
            var em = slideSpray.emission;
            em.rateOverTime = (runner.State == RunnerController.GameState.Playing && runner.IsSliding) ? 55f : 0f;
        }

        // 高速/冲刺风线
        if (speedLines != null)
        {
            var em = speedLines.emission;
            float boostBonus = runner.IsBoosting ? 42f : 0f;
            float highSpeed = runner.State == RunnerController.GameState.Playing
                ? Mathf.Max(0f, (runner.SpeedRatio - 0.35f) * 28f) + boostBonus
                : 0f;
            em.rateOverTime = highSpeed;
        }

        // 护盾透明水泡视觉表现
        if (shieldBubble != null)
        {
            bool active = runner.HasShield && runner.State != RunnerController.GameState.Dead;
            if (shieldBubble.activeSelf != active) shieldBubble.SetActive(active);
            if (active)
            {
                float pulse = 1.48f + Mathf.Sin(Time.time * 4.5f) * 0.05f;
                shieldBubble.transform.localScale = Vector3.one * pulse;
                shieldBubble.transform.Rotate(Vector3.up, 35f * Time.deltaTime, Space.Self);
            }
        }

        // 磁铁脚下发光环
        if (magnetRing != null)
        {
            bool active = runner.HasMagnet && runner.State != RunnerController.GameState.Dead;
            if (magnetRing.activeSelf != active) magnetRing.SetActive(active);
            if (active)
            {
                float pulse = 1.5f + Mathf.Sin(Time.time * 8f) * 0.12f;
                magnetRing.transform.localScale = new Vector3(pulse, 0.03f, pulse);
                magnetRing.transform.Rotate(Vector3.up, 160f * Time.deltaTime, Space.Self);
            }
        }
    }

    // ---------- 一次性触发特效 ----------

    public void EmitJumpBurst(Vector3 feetPos)
    {
        SpawnBurst(feetPos + Vector3.up * 0.08f, new Color(0.75f, 0.95f, 1f, 0.9f), 14, 2.2f, 0.24f, 0.42f, true);
    }

    public void EmitLandSplash(Vector3 feetPos, bool heavy)
    {
        int count = heavy ? 28 : 16;
        float spd = heavy ? 4.4f : 2.6f;
        SpawnBurst(feetPos + Vector3.up * 0.06f, new Color(0.86f, 0.97f, 1f, 0.95f), count, spd, heavy ? 0.34f : 0.22f, 0.45f, true);
    }

    public void EmitLaneDash(Vector3 pos, int dir)
    {
        SpawnBurst(pos, new Color(0.60f, 0.92f, 1f, 0.8f), 8, 2.0f, 0.18f, 0.26f, false);
    }

    public void EmitCoinPickup(Vector3 pos, bool highCombo)
    {
        Color c = highCombo ? new Color(1.0f, 0.92f, 0.45f, 1f) : new Color(0.65f, 0.96f, 1f, 1f);
        SpawnBurst(pos, c, highCombo ? 18 : 12, 3.6f, 0.22f, 0.38f, false);
    }

    public void EmitPowerupPickup(Vector3 pos, Color color)
    {
        SpawnBurst(pos, color, 28, 4.8f, 0.30f, 0.55f, false);
    }

    public void EmitShieldBreak(Vector3 pos)
    {
        SpawnBurst(pos, new Color(0.45f, 0.92f, 1f, 1f), 42, 6.8f, 0.36f, 0.60f, false);
    }

    public void EmitCrash(Vector3 pos)
    {
        SpawnBurst(pos, new Color(1f, 0.72f, 0.45f, 1f), 36, 5.8f, 0.32f, 0.58f, false);
    }

    void SpawnBurst(Vector3 pos, Color color, int count, float speed, float size, float lifetime, bool flatRing)
    {
        var go = new GameObject("VFX_Burst");
        go.transform.position = pos;

        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = lifetime;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.55f, lifetime);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.45f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
        main.startColor = color;
        main.gravityModifier = flatRing ? 0.5f : 0.2f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

        var shape = ps.shape;
        shape.shapeType = flatRing ? ParticleSystemShapeType.Circle : ParticleSystemShapeType.Sphere;
        shape.radius = flatRing ? 0.25f : 0.18f;
        if (flatRing) shape.rotation = new Vector3(-90f, 0f, 0f);

        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(color, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) }
        );
        colLife.color = grad;

        var sizeLife = ps.sizeOverLifetime;
        sizeLife.enabled = true;
        sizeLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.05f));

        var rend = ps.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = particleAdditiveMat;

        ps.Play();
        Destroy(go, lifetime + 0.15f);
    }

    // ---------- 持续特效构建 ----------

    void BuildPlayerEffects()
    {
        // 1) 脚底奔跑水雾
        footSpray = CreateContinuousPS("VFX_FootSpray", new Vector3(0f, -0.46f, -0.15f),
            new Color(0.82f, 0.96f, 1f, 0.72f), 0.16f, 0.35f, 1.3f, particleAlphaMat);
        var fsShape = footSpray.shape;
        fsShape.shapeType = ParticleSystemShapeType.Cone;
        fsShape.angle = 28f;
        fsShape.radius = 0.22f;
        footSpray.transform.localRotation = Quaternion.Euler(-25f, 180f, 0f);

        // 2) 滑铲水花尾迹
        slideSpray = CreateContinuousPS("VFX_SlideSpray", new Vector3(0f, -0.44f, -0.2f),
            new Color(0.75f, 0.96f, 1f, 0.9f), 0.24f, 0.38f, 3.0f, particleAdditiveMat);
        var slShape = slideSpray.shape;
        slShape.shapeType = ParticleSystemShapeType.Cone;
        slShape.angle = 40f;
        slShape.radius = 0.28f;
        slideSpray.transform.localRotation = Quaternion.Euler(-18f, 180f, 0f);

        // 3) 速度风线（前方飞过两侧的亮白流光）
        var lineGo = new GameObject("VFX_SpeedLines");
        lineGo.transform.SetParent(transform, false);
        lineGo.transform.localPosition = new Vector3(0f, 1.2f, 12f);
        lineGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        speedLines = lineGo.AddComponent<ParticleSystem>();
        var lm = speedLines.main;
        lm.startLifetime = 0.42f;
        lm.startSpeed = 32f;
        lm.startSize = 0.07f;
        lm.startColor = new Color(0.85f, 0.97f, 1f, 0.55f);
        lm.simulationSpace = ParticleSystemSimulationSpace.Local;
        var le = speedLines.emission;
        le.rateOverTime = 0f;
        var ls = speedLines.shape;
        ls.shapeType = ParticleSystemShapeType.Box;
        ls.scale = new Vector3(9.5f, 4.2f, 1f);
        var lr = speedLines.GetComponent<ParticleSystemRenderer>();
        lr.renderMode = ParticleSystemRenderMode.Stretch;
        lr.lengthScale = 6.5f;
        lr.sharedMaterial = particleAdditiveMat;

        // 4) 护盾泡泡球体
        shieldBubble = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        shieldBubble.name = "VFX_ShieldBubble";
        Destroy(shieldBubble.GetComponent<Collider>());
        shieldBubble.transform.SetParent(transform, false);
        shieldBubble.transform.localPosition = new Vector3(0f, 0.1f, 0f);
        shieldBubble.transform.localScale = Vector3.one * 1.48f;
        shieldMat = CreateTransparentMat("ShieldBubbleMat", new Color(0.35f, 0.88f, 1f, 0.28f), new Color(0.25f, 0.78f, 1f) * 0.55f);
        var smr = shieldBubble.GetComponent<MeshRenderer>();
        smr.sharedMaterial = shieldMat;
        smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        shieldBubble.SetActive(false);

        // 5) 磁铁光环
        magnetRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        magnetRing.name = "VFX_MagnetRing";
        Destroy(magnetRing.GetComponent<Collider>());
        magnetRing.transform.SetParent(transform, false);
        magnetRing.transform.localPosition = new Vector3(0f, -0.45f, 0f);
        magnetRing.transform.localScale = new Vector3(1.5f, 0.03f, 1.5f);
        magnetMat = CreateTransparentMat("MagnetRingMat", new Color(1f, 0.82f, 0.28f, 0.35f), new Color(1f, 0.78f, 0.2f) * 0.75f);
        var mmr = magnetRing.GetComponent<MeshRenderer>();
        mmr.sharedMaterial = magnetMat;
        mmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        magnetRing.SetActive(false);
    }

    ParticleSystem CreateContinuousPS(string name, Vector3 localPos, Color color, float size, float lifetime, float speed, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPos;
        var ps = go.AddComponent<ParticleSystem>();

        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.6f, lifetime);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
        main.startColor = color;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 0.35f;

        var em = ps.emission;
        em.rateOverTime = 0f;

        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(color, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0f, 1f) }
        );
        colLife.color = grad;

        var rend = ps.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = mat;
        return ps;
    }

    static Material CreateTransparentMat(string name, Color color, Color emission)
    {
        var m = new Material(Shader.Find("Standard"));
        m.name = name;
        m.color = color;
        m.SetFloat("_Mode", 3f); // Transparent
        m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetInt("_ZWrite", 0);
        m.DisableKeyword("_ALPHATEST_ON");
        m.EnableKeyword("_ALPHABLEND_ON");
        m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        m.renderQueue = 3000;
        m.SetFloat("_Glossiness", 0.9f);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", emission);
        return m;
    }

    static void EnsureSharedResources()
    {
        if (softDotTex == null)
        {
            const int res = 64;
            softDotTex = new Texture2D(res, res, TextureFormat.RGBA32, false);
            softDotTex.wrapMode = TextureWrapMode.Clamp;
            Color[] pixels = new Color[res * res];
            float half = (res - 1) * 0.5f;
            for (int y = 0; y < res; y++)
            {
                for (int x = 0; x < res; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - r);
                    a = a * a;
                    pixels[y * res + x] = new Color(1f, 1f, 1f, a);
                }
            }
            softDotTex.SetPixels(pixels);
            softDotTex.Apply();
        }

        if (particleAdditiveMat == null)
        {
            Shader sh = Shader.Find("Legacy Shaders/Particles/Additive");
            if (sh == null) sh = Shader.Find("Particles/Standard Unlit");
            particleAdditiveMat = new Material(sh);
            particleAdditiveMat.mainTexture = softDotTex;
        }

        if (particleAlphaMat == null)
        {
            Shader sh = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
            if (sh == null) sh = Shader.Find("Particles/Standard Unlit");
            particleAlphaMat = new Material(sh);
            particleAlphaMat.mainTexture = softDotTex;
        }
    }
}
