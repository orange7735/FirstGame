using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    public Transform target;                       // 要跟随谁
    public Vector3 offset = new Vector3(0, 6, -8); // 相机在目标后上方的偏移
    public float smooth = 8f;                      // 跟随的平滑程度

    void LateUpdate()
    {
        if (target == null) return;                // 没设目标就不动，防报错

        Vector3 desiredPosition = target.position + offset;
        transform.position = Vector3.Lerp(transform.position, desiredPosition, smooth * Time.deltaTime);
        transform.LookAt(target);
    }
}