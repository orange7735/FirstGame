using UnityEngine;

/// <summary>
/// 调试用：在屏幕上显示角色的动画状态和物理数据。
/// 排查"动画卡住"时用，正式发布前删掉即可。
/// </summary>
public class PlayerDebugHUD : MonoBehaviour
{
    Animator anim;
    Rigidbody rb;
    SkinnedMeshRenderer smr;
    GUIStyle style;

    void Awake()
    {
        anim = GetComponentInChildren<Animator>();
        rb = GetComponent<Rigidbody>();
        smr = GetComponentInChildren<SkinnedMeshRenderer>();
    }

    void OnGUI()
    {
        if (anim == null) return;
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label);
            style.fontSize = 18;
            style.normal.textColor = Color.yellow;
        }

        var st = anim.GetCurrentAnimatorStateInfo(0);
        string stateName = st.IsName("Idle") ? "Idle"
                         : st.IsName("Run") ? "Run"
                         : st.IsName("Jump") ? "Jump"
                         : "(其它)";

        float speed = anim.GetFloat("Speed");
        bool grounded = anim.GetBool("Grounded");
        float vel = rb != null ? rb.velocity.magnitude : 0f;
        float vy = rb != null ? rb.velocity.y : 0f;

        GUI.Label(new Rect(20, 70, 1200, 30),
            $"状态: {stateName}   进度: {st.normalizedTime:F2}   循环: {(st.loop ? "是" : "否")}   culling: {anim.cullingMode}",
            style);
        GUI.Label(new Rect(20, 100, 1200, 30),
            $"Speed参数: {speed:F2}   Grounded: {grounded}   animator.speed: {anim.speed:F2}",
            style);
        GUI.Label(new Rect(20, 130, 1200, 30),
            $"刚体速度: {vel:F2} m/s   竖直: {vy:F2}", style);

        if (smr != null)
        {
            GUI.Label(new Rect(20, 160, 1200, 30),
                $"网格可见: {(smr.isVisible ? "是" : "否")}   包围盒中心: {smr.localBounds.center}   尺寸: {smr.localBounds.size}",
                style);
        }
    }
}
