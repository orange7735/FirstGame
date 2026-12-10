
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CharacterAnimator: MonoBehaviour
    { 
[Header("四个关节")]
public Transform shoulderL;
public Transform shoulderR;
public Transform hipL;
public Transform hipR;
[Header("动画参数")]
public float swingAngle = 45f;//摆动最大角度
public float swingSpeed = 10f;//摆动快慢
Rigidbody rb;
void Awake()
{
    rb = GetComponent<Rigidbody>();
}
void Update()
{
    //当前水平速度
    float speed = new Vector3(rb.velocity.x, 0f, rb.velocity.z).magnitude;
    //速度越快，摆幅越大（站着不动 = 0）
    float amplitude = Mathf.Clamp01(speed / 6f) * swingAngle;
    //用正弦余波产生往复摆动
    float swing = Mathf.Sin(Time.time * swingSpeed) * amplitude;
    //腿和手臂相反（左手配右腿）
    hipL.localRotation = Quaternion.Euler(-swing, 0f, 0f);
    hipR.localRotation = Quaternion.Euler(swing, 0f, 0f);
    shoulderL.localRotation = Quaternion.Euler(swing, 0f, 0f);
    shoulderR.localRotation = Quaternion.Euler(-swing, 0f, 0f);


}

 }