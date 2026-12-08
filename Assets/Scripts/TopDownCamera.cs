using UnityEngine;

// 고정 각도 탑뷰 카메라. focus가 있으면 연출용으로 그쪽을 비춘다.
public class TopDownCamera : MonoBehaviour
{
    public Transform target;
    public Transform focus;
    public Vector3 offset = new Vector3(0, 16, -9);
    public float smooth = 6f;

    // 순간이동 직후 카메라가 먼 거리를 미끄러지지 않도록 바로 붙인다
    public void Snap()
    {
        var t = focus ? focus : target;
        if (!t) return;
        transform.position = t.position + offset;
        transform.rotation = Quaternion.LookRotation(-offset);
    }

    void LateUpdate()
    {
        var t = focus ? focus : target;
        if (!t) return;
        transform.position = Vector3.Lerp(transform.position, t.position + offset, 1f - Mathf.Exp(-smooth * Time.deltaTime));
        transform.rotation = Quaternion.LookRotation(-offset);
    }
}
