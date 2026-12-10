using UnityEngine;

/// <summary>
/// 把 Rigidbody 的运动状态翻译成 Animator 参数。
/// 挂在 Player 上（和 PlayerMove 同一个物体）。
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class PlayerAnimator : MonoBehaviour
{
    [Header("引用（留空会自动查找）")]
    public Animator animator;
    public Rigidbody rb;

    [Header("参数")]
    [Tooltip("速度平滑时间，越小切换越干脆")]
    public float speedDamp = 0.08f;
    [Tooltip("地面检测距离（从角色中心往下）")]
    public float groundCheckDistance = 0.75f;

    bool lastGrounded = true;

    void Reset()
    {
        animator = GetComponentInChildren<Animator>();
        rb = GetComponent<Rigidbody>();
    }

    void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (rb == null) rb = GetComponent<Rigidbody>();
    }

    void Update()
    {
        if (animator == null || rb == null) return;

        // 水平速度 → Speed 参数（控制 Idle / Run）
        Vector3 v = rb.velocity;
        v.y = 0f;
        animator.SetFloat("Speed", v.magnitude, speedDamp, Time.deltaTime);

        // 地面检测：射线 + 脚下小球双重判断，避免"落地了却还认为在空中"
        bool grounded = Physics.Raycast(transform.position, Vector3.down,
                                        groundCheckDistance, ~0, QueryTriggerInteraction.Ignore);
        if (!grounded)
        {
            Vector3 feet = transform.position + Vector3.down * 0.45f;
            grounded = Physics.CheckSphere(feet, 0.22f, ~0, QueryTriggerInteraction.Ignore);
        }
        animator.SetBool("Grounded", grounded);

        // 起跳瞬间触发 Jump
        if (!grounded && lastGrounded && rb.velocity.y > 0.3f)
            animator.SetTrigger("Jump");

        lastGrounded = grounded;
    }
}
