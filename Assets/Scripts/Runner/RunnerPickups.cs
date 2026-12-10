using UnityEngine;

/// <summary>障碍标记：挂在障碍根节点或碰撞体上，撞到时由 RunnerController 判定。</summary>
public class ObstacleMarker : MonoBehaviour
{
    public enum Kind
    {
        IcePillar,
        LowBarrier,
        OverheadArch
    }

    public Kind kind = Kind.IcePillar;
}

/// <summary>海洋珍珠/泡泡（金币）：支持平滑悬浮自转、磁铁吸附与连击计分。</summary>
public class RunnerCoin : MonoBehaviour
{
    public int value = 1;

    float baseLocalY;
    float bobPhase;
    bool attracted;

    void Start()
    {
        baseLocalY = transform.localPosition.y;
        bobPhase = transform.position.z * 0.45f;
    }

    void Update()
    {
        transform.Rotate(Vector3.up, 130f * Time.deltaTime, Space.World);

        var runner = RunnerController.Instance;
        if (runner != null && runner.State == RunnerController.GameState.Playing && runner.HasMagnet)
        {
            Vector3 target = runner.transform.position + Vector3.up * 0.35f;
            float dist = Vector3.Distance(transform.position, target);
            if (dist < 10.5f || attracted)
            {
                attracted = true;
                transform.position = Vector3.MoveTowards(transform.position, target, (runner.speed + 22f) * Time.deltaTime);
                if (dist < 1.15f)
                {
                    Collect(runner);
                }
                return;
            }
        }

        var lp = transform.localPosition;
        lp.y = baseLocalY + Mathf.Sin(Time.time * 3.4f + bobPhase) * 0.12f;
        transform.localPosition = lp;
    }

    void OnTriggerEnter(Collider other)
    {
        var runner = other.GetComponentInParent<RunnerController>();
        if (runner == null) return;
        Collect(runner);
    }

    void Collect(RunnerController runner)
    {
        runner.CollectCoin(value, transform.position);
        Destroy(gameObject);
    }
}

/// <summary>可拾取道具：泡泡护盾 / 海星磁铁。</summary>
public class RunnerPowerup : MonoBehaviour
{
    public enum Type
    {
        Shield,
        Magnet
    }

    public Type type = Type.Shield;
    float baseLocalY;

    void Start()
    {
        baseLocalY = transform.localPosition.y;
    }

    void Update()
    {
        transform.Rotate(Vector3.up, 95f * Time.deltaTime, Space.World);
        var lp = transform.localPosition;
        lp.y = baseLocalY + Mathf.Sin(Time.time * 3.0f) * 0.18f;
        transform.localPosition = lp;
    }

    void OnTriggerEnter(Collider other)
    {
        var runner = other.GetComponentInParent<RunnerController>();
        if (runner == null) return;

        if (type == Type.Shield) runner.ActivateShield(14f);
        else runner.ActivateMagnet(9f);

        Destroy(gameObject);
    }
}

/// <summary>路面黄色发光箭头加速带：实时向前滚动箭头纹理，踩上瞬间加速并短暂无敌破障。</summary>
public class RunnerBoostPad : MonoBehaviour
{
    bool triggered;
    Material mat;

    void Start()
    {
        var mr = GetComponent<MeshRenderer>();
        if (mr != null) mat = mr.sharedMaterial;
    }

    void Update()
    {
        // 所有加速带共享同一材质，由静态帧号去重防止多块加速带重复加速滚动
        if (mat != null && lastScrollFrame != Time.frameCount)
        {
            lastScrollFrame = Time.frameCount;
            // Cube 顶面 +Z 对应 -V，正向递增 offsetY 使黄色箭头沿前进方向向前奔涌
            float offsetY = (Time.time * 2.2f) % 1f;
            mat.mainTextureOffset = new Vector2(0f, offsetY);
        }
    }

    static int lastScrollFrame = -1;

    void OnTriggerEnter(Collider other)
    {
        if (triggered) return;
        var runner = other.GetComponentInParent<RunnerController>();
        if (runner == null) return;

        triggered = true;
        runner.ActivateBoost(2.2f);
    }
}

/// <summary>海面漂浮装饰物（浮标等）轻微随浪摇摆。</summary>
public class OceanBobber : MonoBehaviour
{
    public float amp = 0.22f;
    public float speed = 2.0f;
    public float tilt = 6f;

    Vector3 basePos;
    float phase;

    void Start()
    {
        basePos = transform.localPosition;
        phase = Random.Range(0f, Mathf.PI * 2f);
    }

    void Update()
    {
        float t = Time.time * speed + phase;
        transform.localPosition = basePos + Vector3.up * Mathf.Sin(t) * amp;
        transform.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.8f) * tilt, 0f, Mathf.Cos(t * 0.7f) * tilt);
    }
}
