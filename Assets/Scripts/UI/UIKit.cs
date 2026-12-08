using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// 코드로 uGUI를 만드는 공용 헬퍼 (게임/타이틀 공용)
public static class UIKit
{
    public static readonly Color PanelBg = new Color(0.08f, 0.07f, 0.1f, 0.94f);
    public static readonly Color TitleBar = new Color(0.16f, 0.13f, 0.2f, 1f);
    public static readonly Color ButtonColor = new Color(0.3f, 0.25f, 0.38f);
    public static readonly Color Accent = new Color(0.8f, 0.55f, 1f);

    static Font font;
    public static Font Font => font ? font : (font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

    public static void EnsureEventSystem()
    {
        if (UnityEngine.Object.FindAnyObjectByType<EventSystem>()) return;
        var es = new GameObject("EventSystem", typeof(EventSystem));
        es.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
    }

    public static RectTransform MakeCanvas(string name, int sortingOrder)
    {
        var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        return (RectTransform)go.transform;
    }

    public static RectTransform MakeRect(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    public static Image Img(RectTransform rt, Color c, bool raycast = true)
    {
        var img = rt.gameObject.AddComponent<Image>();
        img.color = c;
        img.raycastTarget = raycast;
        return img;
    }

    public static Text Txt(Transform parent, string text, int size, TextAnchor align, Color color, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 rectSize)
    {
        var rt = MakeRect("Text", parent, anchor, pivot, pos, rectSize);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = Font; t.text = text; t.fontSize = size; t.alignment = align; t.color = color;
        t.supportRichText = true; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }

    public static void Stretch(RectTransform rt, float inset = 0)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset);
    }

    public static Button MakeButton(Transform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size, Action onClick, int fontSize = 26)
    {
        var rt = MakeRect("Button_" + label, parent, anchor, new Vector2(0.5f, 0.5f), pos, size);
        var img = Img(rt, ButtonColor);
        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        var cb = b.colors;
        cb.highlightedColor = new Color(1.25f, 1.25f, 1.35f); cb.pressedColor = new Color(0.8f, 0.8f, 0.85f);
        cb.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
        b.colors = cb;
        b.onClick.AddListener(() => onClick());
        Txt(rt, label, fontSize, TextAnchor.MiddleCenter, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size).fontStyle = FontStyle.Bold;
        return b;
    }

    // 제목 표시줄이 있는 창. 제목 표시줄을 끌면 창이 움직인다.
    public static RectTransform Window(Transform parent, string name, string title, Vector2 pos, Vector2 size, Action onClose)
    {
        var w = MakeRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
        Img(w, PanelBg);
        w.gameObject.AddComponent<WindowFocus>();
        var bar = MakeRect("TitleBar", w, new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(size.x, 48));
        Img(bar, TitleBar);
        bar.gameObject.AddComponent<WindowDrag>().window = w;
        Txt(bar, title, 24, TextAnchor.MiddleLeft, Color.white, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(18, 0), new Vector2(size.x - 80, 44)).fontStyle = FontStyle.Bold;
        if (onClose != null) MakeButton(bar, "X", new Vector2(1, 0.5f), new Vector2(-26, 0), new Vector2(40, 36), onClose, 20);
        return w;
    }

    // 설정 창 내용 (볼륨, 전체화면)
    public static RectTransform SettingsWindow(Transform parent, Action onClose)
    {
        var w = Window(parent, "SettingsWindow", "설정", Vector2.zero, new Vector2(480, 300), onClose);
        var top = new Vector2(0.5f, 1);

        Txt(w, "전체 볼륨", 22, TextAnchor.MiddleLeft, Color.white, top, top, new Vector2(-60, -95), new Vector2(240, 40));
        var vol = Txt(w, "", 22, TextAnchor.MiddleCenter, UIKit.Accent, top, top, new Vector2(120, -95), new Vector2(80, 40));
        void ShowVol() => vol.text = $"{Mathf.RoundToInt(GameSettings.Volume * 100)}%";
        MakeButton(w, "-", top, new Vector2(55, -95), new Vector2(44, 40), () => { GameSettings.Volume -= 0.1f; ShowVol(); });
        MakeButton(w, "+", top, new Vector2(185, -95), new Vector2(44, 40), () => { GameSettings.Volume += 0.1f; ShowVol(); });
        ShowVol();

        Txt(w, "전체화면", 22, TextAnchor.MiddleLeft, Color.white, top, top, new Vector2(-60, -160), new Vector2(240, 40));
        Button fsBtn = null;
        fsBtn = MakeButton(w, "", top, new Vector2(120, -160), new Vector2(174, 40), () =>
        {
            GameSettings.Fullscreen = !GameSettings.Fullscreen;
            fsBtn.GetComponentInChildren<Text>().text = GameSettings.Fullscreen ? "켜짐" : "꺼짐";
        }, 20);
        fsBtn.GetComponentInChildren<Text>().text = GameSettings.Fullscreen ? "켜짐" : "꺼짐";

        MakeButton(w, "닫기", new Vector2(0.5f, 0), new Vector2(0, 45), new Vector2(200, 50), onClose);
        return w;
    }
}

public static class GameSettings
{
    public static float Volume
    {
        get => PlayerPrefs.GetFloat("volume", 1f);
        set { var v = Mathf.Clamp01(Mathf.Round(value * 10f) / 10f); PlayerPrefs.SetFloat("volume", v); AudioListener.volume = v; }
    }

    public static bool Fullscreen
    {
        get => Screen.fullScreen;
        set => Screen.fullScreen = value;
    }

    [RuntimeInitializeOnLoadMethod]
    static void Apply() => AudioListener.volume = Volume;
}

// 제목 표시줄 드래그로 창 이동 (화면 밖으로는 못 나감)
public class WindowDrag : MonoBehaviour, IBeginDragHandler, IDragHandler
{
    public RectTransform window;
    Canvas canvas;

    public void OnBeginDrag(PointerEventData e)
    {
        canvas = GetComponentInParent<Canvas>().rootCanvas;
        GameUI.Instance?.Focus(window);
    }

    public void OnDrag(PointerEventData e)
    {
        window.anchoredPosition += e.delta / canvas.scaleFactor;
        var parent = (RectTransform)window.parent;
        Vector2 half = parent.rect.size / 2f, size = window.rect.size;
        var p = window.anchoredPosition;
        // 제목 표시줄이 화면 안에 남도록 제한
        p.x = Mathf.Clamp(p.x, -half.x + size.x * 0.25f, half.x - size.x * 0.25f);
        p.y = Mathf.Clamp(p.y, -half.y - size.y / 2f + 48, half.y - size.y / 2f);
        window.anchoredPosition = p;
    }
}

// 창을 클릭하면 맨 앞으로
public class WindowFocus : MonoBehaviour, IPointerDownHandler
{
    public void OnPointerDown(PointerEventData e) => GameUI.Instance?.Focus((RectTransform)transform);
}
