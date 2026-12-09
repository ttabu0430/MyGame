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
    public int fontSize = 24;
    public bool background;   // 어두운 배경 상자 (상호작용 안내용)
    public bool outline;      // 굵은 검은 테두리 (퀘스트 표시용)

    static RectTransform layer;
    Text label;
    RectTransform box;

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
        if (background)
        {
            var img = new GameObject("LabelBox_" + name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            img.transform.SetParent(Layer(), false);
            img.color = new Color(0.05f, 0.05f, 0.08f, 0.85f);
            img.raycastTarget = false;
            box = img.rectTransform;
        }
        label = UIKit.Txt(Layer(), text, fontSize, TextAnchor.MiddleCenter, color,
            Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400, 40));
        label.name = "Label_" + name;
        label.fontStyle = FontStyle.Bold;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        var shadow = label.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0, 0, 0, 0.8f);
        shadow.effectDistance = new Vector2(2, -2);
        if (outline)
        {
            var o = label.gameObject.AddComponent<Outline>();
            o.effectColor = Color.black;
            o.effectDistance = new Vector2(3, -3);
        }
        label.raycastTarget = false;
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
        if (box) box.gameObject.SetActive(show);
        if (!show) return;
        label.text = text;
        label.color = color;
        label.transform.position = new Vector3(sp.x, sp.y, 0);
        if (box)
        {
            box.position = label.transform.position;
            box.sizeDelta = new Vector2(label.preferredWidth + 28, label.preferredHeight + 12);
        }
    }

    void OnDestroy()
    {
        if (label) Destroy(label.gameObject);
        if (box) Destroy(box.gameObject);
    }
}
