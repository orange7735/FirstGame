using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// 基于 Rigidbody 的角色控制：WASD 移动 + 空格跳跃。
/// 挂到方块上，方块需要一个 Rigidbody（下方 RequireComponent 会自动补）。
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class PlayerMove : MonoBehaviour
{
    [Header("移动")]
    public float moveSpeed = 6f;        // 水平移动速度
    public float accel = 40f;

    [Header("跳跃")]
    public float jumpSpeed = 6f;        // 起跳瞬间给的向上速度
    public float groundCheckDistance = 0.65f; // 向下检测地面的射线长度

    [Header("手感增强")]
    public float coyoteTime = 0.15f;
    public float jumpBufferTime = 0.15f;
    public float jumpCutMultiplier = 0.5f;
    float coyoteCounter;
    float jumpBufferCounter;

    Rigidbody rb;      // 物理刚体
    bool isGrounded;   // 当前是否站在地面上

    void Awake()
    {
        // 拿到同一物体上的 Rigidbody 组件
        rb = GetComponent<Rigidbody>();
    }

    void Update()
    {
        // ---------- 1. 读输入 ----------
        float h = Input.GetAxisRaw("Horizontal"); // A/D 或 ←/→，值只有 -1、0、1
        float v = Input.GetAxisRaw("Vertical");   // W/S 或 ↑/↓
        Vector3 dir = new Vector3(h, 0f, v).normalized; // 归一化，防止斜着走更快

        // ---------- 2. 水平加速 ----------
        Vector3 targetVelocity = new Vector3(dir.x * moveSpeed, 0f, dir.z * moveSpeed);
        Vector3 currentVelocity = new Vector3(rb.velocity.x, 0f, rb.velocity.z);
        Vector3 newVelocity = Vector3.MoveTowards(currentVelocity, targetVelocity, accel * Time.deltaTime);
        rb.velocity = new Vector3(newVelocity.x, rb.velocity.y, newVelocity.z);

        // ---------- 3. 检测地面+土狼计时----------
        // 从方块中心向下打一条 0.65 长的射线，碰到东西就说明站在地上
        isGrounded = Physics.Raycast(transform.position, Vector3.down, groundCheckDistance);
        if (isGrounded)
            coyoteCounter = coyoteTime;
        else
            coyoteCounter -= Time.deltaTime;
        // ---------- 4. 跳跃缓冲计时 ----------
        if (Input.GetKeyDown(KeyCode.Space))
            jumpBufferCounter = jumpBufferTime;
        else
            jumpBufferCounter -= Time.deltaTime;
        //------------5.真正起跳----------------
        if (jumpBufferCounter > 0f && coyoteCounter > 0f)
        {
            // 只改 Y 方向速度，保留当前水平速度，这样跳跃中还能控制方向
            rb.velocity = new Vector3(rb.velocity.x, jumpSpeed, rb.velocity.z);
            jumpBufferCounter = 0f;
            coyoteCounter = 0f;
        }
        //--------------6可变跳跃高度-----------
       if(Input.GetKeyUp(KeyCode.Space) && rb.velocity.y > 0f)
        {
            rb.velocity = new Vector3(rb.velocity.x, rb.velocity.y * jumpCutMultiplier, rb.velocity.z);
        }
    }
}
