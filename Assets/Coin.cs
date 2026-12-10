using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Coin : MonoBehaviour
{
    public float rotateSpeed = 120f;
    public AudioClip pickupSound;//吃金币音效
    void Update()
    {
        //绕世界坐标的Y轴旋转
        transform.Rotate(Vector3.up, rotateSpeed * Time.deltaTime, Space.World);
    }
    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            if (pickupSound != null)
                AudioSource.PlayClipAtPoint(pickupSound, transform.position);
            GameManager.Instance.AddCoin();
            Destroy(gameObject);
        }
    }
}
