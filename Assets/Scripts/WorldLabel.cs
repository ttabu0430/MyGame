using UnityEngine;
using UnityEngine.UI;

// 더미 오브젝트 위에 이름표를 띄운다.
// 게임 UI(sortingOrder 10)보다 아래 캔버스(0)에 그려서 메뉴/창이 항상 위에 오도록 한다.
public class WorldLabel : MonoBehaviour
{
    public string text;
    public float height = 3f;
    public Color color = Color.white;
    public float maxDistance = 30f;

    static RectTransform layer;
    Text label;

    static RectTransform Layer()
    {
        if (layer) return layer;
        layer = UIKit.MakeCanvas("WorldLabelCanvas", 0);
        // 이름표는 클릭을 받지 않는다
        Destroy(layer.GetComponent<GraphicRaycaster>());
        return layer;
    }

    void Start()
    {
        label = UIKit.Txt(Layer(), text, 24, TextAnchor.MiddleCenter, color,
            Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400, 40));
        label.name = "Label_" + name;
        label.fontStyle = FontStyle.Bold;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        var shadow = label.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0, 0, 0, 0.8f);
        shadow.effectDistance = new Vector2(2, -2);
    }

    void LateUpdate()
    {
        if (!label) return;
        var cam = Camera.main;
        var world = transform.position + Vector3.up * height;
        bool show = cam && !string.IsNullOrEmpty(text) && Vector3.Distance(cam.transform.position, world) <= maxDistance;
        Vector3 sp = show ? cam.WorldToScreenPoint(world) : Vector3.zero;
        show &= sp.z > 0;

        label.enabled = show;
        if (!show) return;
        label.text = text;
        label.color = color;
        label.transform.position = new Vector3(sp.x, sp.y, 0);
    }

    void OnDestroy()
    {
        if (label) Destroy(label.gameObject);
    }
}
