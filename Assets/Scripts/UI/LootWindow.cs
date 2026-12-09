using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static UIKit;

// 시체·사체를 뒤졌을 때 열리는 작은 전리품 창.
// [F]: 맨 앞 아이템부터 하나씩 획득. 마우스로 아이템을 클릭하면 그 아이템을 획득. 모두 가져가면 자동으로 닫힌다.
// [W][A][S][D]로 움직이면 창이 닫히고 그대로 이동 (남은 아이템은 다시 열면 그대로 있다).
public class LootWindow : MonoBehaviour
{
    public static LootWindow Instance { get; private set; }
    public static bool IsOpen => Instance && Instance.window.gameObject.activeSelf;

    const float W = 300, Row = 40;

    RectTransform window, list;
    Text title;
    List<ItemDef> items;
    Action onEmptied;
    int openedFrame;

    public static LootWindow Create(RectTransform canvas)
    {
        var w = MakeRect("LootWindow", canvas, new Vector2(0.5f, 0.5f), new Vector2(0, 0.5f), new Vector2(90, 20), new Vector2(W, 100));
        Img(w, new Color(0.08f, 0.07f, 0.1f, 0.97f));
        var m = w.gameObject.AddComponent<LootWindow>();
        Instance = m;
        m.window = w;
        var bar = MakeRect("TitleBar", w, new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(W, 36));
        Img(bar, TitleBar);
        m.title = Txt(bar, "", 19, TextAnchor.MiddleLeft, Color.white, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(12, 0), new Vector2(W - 24, 32));
        m.title.fontStyle = FontStyle.Bold;
        m.list = MakeRect("List", w, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -42), new Vector2(W - 16, 10));
        Txt(w, "[F] 또는 클릭으로 줍기   ·   [W][A][S][D] 닫기", 14, TextAnchor.MiddleCenter, new Color(1, 1, 1, 0.5f),
            new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 4), new Vector2(W, 22));
        w.gameObject.SetActive(false);
        return m;
    }

    // items 리스트는 그대로 참조해서 줄여 나간다 (창을 닫았다 다시 열어도 남은 것만 보인다)
    public void Open(string header, List<ItemDef> contents, Action emptied)
    {
        items = contents;
        onEmptied = emptied;
        title.text = header;
        openedFrame = Time.frameCount;
        GameUI.Instance.Open(window);
        Rebuild();
    }

    public void Close()
    {
        if (IsOpen) GameUI.Instance.Close(window);
    }

    void Rebuild()
    {
        for (int i = list.childCount - 1; i >= 0; i--) Destroy(list.GetChild(i).gameObject);
        for (int i = 0; i < items.Count; i++)
        {
            var def = items[i];
            var row = MakeRect("Row", list, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -i * (Row + 4)), new Vector2(W - 16, Row));
            var bg = Img(row, i == 0 ? new Color(0.35f, 0.27f, 0.45f) : new Color(1, 1, 1, 0.06f), true);
            int index = i;
            var btn = row.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;   // 마우스를 올리면 밝아지고, 클릭하면 획득
            btn.onClick.AddListener(() => Take(index));
            var icon = MakeRect("Icon", row, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(6, 0), new Vector2(Row - 10, Row - 10));
            Img(icon, def.color, false);
            Txt(row, def.name, 18, TextAnchor.MiddleLeft, Color.white, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(Row + 4, 0), new Vector2(W - Row - 80, Row));
            if (i == 0)
                Txt(row, "<color=#ffd34d>[F]</color>", 17, TextAnchor.MiddleRight, Color.white, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-10, 0), new Vector2(50, Row));
        }
        window.sizeDelta = new Vector2(W, 42 + items.Count * (Row + 4) + 30);
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null || GameUI.Paused || items == null) return;

        // 움직이면 자연스럽게 닫힌다
        if (kb.wKey.isPressed || kb.aKey.isPressed || kb.sKey.isPressed || kb.dKey.isPressed) { Close(); return; }

        if (kb.fKey.wasPressedThisFrame && Time.frameCount != openedFrame) Take(0);
    }

    // index번째 아이템 하나를 인벤토리로 (F는 맨 앞, 클릭은 누른 아이템)
    public void Take(int index)
    {
        if (items == null || index < 0 || index >= items.Count) return;
        var def = items[index];
        if (!Inventory.Instance.Add(def))
        {
            GameUI.Instance.Toast("인벤토리가 가득 찼습니다.", Color.white);
            return;
        }
        GameUI.Instance.Toast($"획득: {def.name}", Color.white);
        items.RemoveAt(index);
        if (items.Count == 0)
        {
            Close();
            onEmptied?.Invoke();
        }
        else Rebuild();
    }
}
