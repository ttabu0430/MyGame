using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static UIKit;

// 무기점 창: 구매 / 판매 / 강화 / 제작. 확률과 가격은 항상 화면에 보여준다.
public class ShopUI : MonoBehaviour
{
    public static ShopUI Instance { get; private set; }

    // ───────── 상점 데이터 (프로토타입용 하드코딩) ─────────
    static readonly (string id, int price)[] BuyList =
    {
        ("short_sword", 300), ("long_sword", 900), ("leather_armor", 250), ("iron_helm", 220), ("wood_shield", 450),
    };

    class Recipe { public string result; public (string id, int n)[] mats; public int gold; }
    static readonly Recipe[] Recipes =
    {
        new Recipe { result = "iron_helm",     mats = new[] { ("iron_scrap", 3) }, gold = 50 },
        new Recipe { result = "magic_staff",   mats = new[] { ("mana_shard", 1), ("slime_jelly", 3) }, gold = 100 },
        new Recipe { result = "fang_necklace", mats = new[] { ("wolf_fang", 3), ("goblin_ear", 2) }, gold = 80 },
        new Recipe { result = "mana_ring",     mats = new[] { ("mana_shard", 2), ("bat_wing", 2) }, gold = 120 },
    };

    public const int MaxPlus = 10;
    // 강화 성공 확률 (현재 단계 → 다음 단계). 실패해도 장비는 그대로, 골드만 소모
    public static int EnhanceChance(int plus) => Mathf.Max(10, 95 - plus * 10 + (plus == 0 ? 0 : 5));
    public static int EnhanceCost(ItemStack s) => 50 * (s.plus + 1) * (1 + (int)s.grade);

    public static int SellPrice(ItemStack s)
    {
        if (s.def.category == ItemCategory.Loot) return s.def.id == "gold_pouch" ? 60 : Mathf.Max(3, s.def.value * 12);
        return (s.def.value * 10 + 20) * (1 + (int)s.grade) + s.plus * 30;
    }

    // ───────── UI ─────────
    enum Tab { Buy, Sell, Enhance, Craft }
    Tab tab;
    RectTransform window, content;
    Text goldText;
    readonly Image[] tabImgs = new Image[4];
    ItemStack selected;

    static readonly Color TabOn = new Color(0.55f, 0.3f, 0.8f), TabOff = new Color(0.22f, 0.2f, 0.27f);
    static readonly Color RowBg = new Color(1, 1, 1, 0.05f), SelBg = new Color(0.8f, 0.55f, 1f, 0.35f);
    const float W = 720, H = 620;

    static int Gold { get => StoryDirector.Instance.gold; set => StoryDirector.Instance.gold = value; }
    static Inventory Inv => Inventory.Instance;

    public static ShopUI Create(RectTransform canvas)
    {
        var win = Window(canvas, "ShopWindow", "무기점", Vector2.zero, new Vector2(W, H), null);
        var ui = win.gameObject.AddComponent<ShopUI>();
        Instance = ui;
        ui.window = win;
        MakeButton(win.Find("TitleBar"), "X", new Vector2(1, 0.5f), new Vector2(-26, 0), new Vector2(40, 36), () => GameUI.Instance.Close(win), 20);
        ui.goldText = Txt(win, "", 20, TextAnchor.MiddleRight, new Color(1f, 0.85f, 0.35f), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-70, -10), new Vector2(240, 28));
        string[] names = { "구매", "판매", "강화", "제작" };
        for (int i = 0; i < 4; i++)
        {
            int t = i;
            var b = MakeButton(win, names[i], new Vector2(0, 1), new Vector2(24 + 80 + i * 168, -78), new Vector2(160, 44), () => ui.Show((Tab)t), 22);
            ui.tabImgs[i] = b.GetComponent<Image>();
        }
        ui.content = MakeRect("Content", win, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -110), new Vector2(W - 40, H - 150));
        Txt(win, "[ESC] 닫기", 14, TextAnchor.LowerCenter, new Color(1, 1, 1, 0.4f), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 8), new Vector2(300, 20));
        win.gameObject.SetActive(false);
        return ui;
    }

    void OnEnable() { if (Inv) Inv.Changed += Rebuild; }
    void OnDisable() { if (Inv) Inv.Changed -= Rebuild; }

    // 창을 열고 닫힐 때까지 기다린다
    public IEnumerator Run()
    {
        selected = null;
        GameUI.Instance.Open(window);
        Show(Tab.Buy);
        yield return new WaitUntil(() => !window.gameObject.activeSelf);
    }

    void Show(Tab t)
    {
        if (tab != t) selected = null;
        tab = t;
        for (int i = 0; i < 4; i++) tabImgs[i].color = i == (int)t ? TabOn : TabOff;
        Rebuild();
    }

    void Rebuild()
    {
        if (!gameObject.activeSelf) return;
        goldText.text = $"소지금 {Gold:N0} G";
        for (int i = content.childCount - 1; i >= 0; i--) Destroy(content.GetChild(i).gameObject);
        switch (tab)
        {
            case Tab.Buy: BuildBuy(); break;
            case Tab.Sell: BuildSell(); break;
            case Tab.Enhance: BuildEnhance(); break;
            case Tab.Craft: BuildCraft(); break;
        }
    }

    // ───────── 구매 ─────────
    void BuildBuy()
    {
        Note("기본 장비를 판다. 등급은 항상 [일반]. 더 좋은 등급은 유물에서만 나온다.");
        float y = -36;
        foreach (var (id, price) in BuyList)
        {
            var def = ItemDatabase.Get(id);
            var s = new ItemStack { def = def };
            bool can = Gold >= price;
            Row(ref y, def.color, $"<b>{s.DisplayName}</b>", $"{ItemDatabase.CategoryName(def.category)} · {ItemDatabase.StatLine(s)}",
                $"{price:N0} G", can, "구매", () =>
                {
                    if (Gold < price) return;
                    if (!Inv.Add(def)) { GameUI.Instance.Toast("인벤토리가 가득 찼다", new Color(1f, 0.5f, 0.5f)); return; }
                    Gold -= price;
                    GameUI.Instance.Toast($"{s.DisplayName} 구매!", Color.white);
                    Rebuild();
                });
        }
    }

    // ───────── 판매 ─────────
    void BuildSell()
    {
        Note("팔 물건을 고르세요. (장착 중인 장비와 중요한 물건은 팔 수 없다)");
        Grid(-36, i => Inv.slots[i] != null && !ItemDatabase.IsKeyItem(Inv.slots[i].def), null);
        if (selected == null || System.Array.IndexOf(Inv.slots, selected) < 0) { selected = null; return; }
        int price = SellPrice(selected);
        var d = Detail(-36 - 3 * 76 - 14);
        Txt(d, $"<b>{selected.DisplayName}</b>  x{selected.count}\n<size=16>1개 {price:N0} G</size>", 20, TextAnchor.MiddleLeft, Color.white,
            new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(16, 0), new Vector2(360, 70));
        MakeButton(d, $"1개 판매 (+{price:N0}G)", new Vector2(1, 0.5f), new Vector2(-250, 0), new Vector2(190, 50), () => Sell(1), 18);
        if (selected.count > 1)
            MakeButton(d, $"모두 판매 (+{price * selected.count:N0}G)", new Vector2(1, 0.5f), new Vector2(-105, 0), new Vector2(190, 50), () => Sell(selected.count), 16);
    }

    void Sell(int n)
    {
        int idx = System.Array.IndexOf(Inv.slots, selected);
        if (idx < 0) return;
        int price = SellPrice(selected);
        string name = selected.DisplayName;
        for (int i = 0; i < n; i++) Inv.TakeOne(idx);
        Gold += price * n;
        GameUI.Instance.Toast($"{name} 판매 +{price * n:N0}G", new Color(1f, 0.85f, 0.35f));
        if (Inv.slots[idx] == null) selected = null;
        Rebuild();
    }

    // ───────── 강화 ─────────
    void BuildEnhance()
    {
        Note("장비를 골라 강화. 실패해도 장비는 그대로, 골드만 소모된다.");
        // 장착 중인 3칸 + 인벤토리 장비
        var list = new List<ItemStack>();
        foreach (var e in Inv.equipped) if (e != null) list.Add(e);
        foreach (var s in Inv.slots) if (s != null && s.def.category != ItemCategory.Loot) list.Add(s);
        GridOf(-36, list, s => System.Array.IndexOf(Inv.equipped, s) >= 0 ? "장착" : "");
        if (selected == null || !list.Contains(selected)) { selected = null; return; }

        var d = Detail(-36 - 3 * 76 - 14);
        if (selected.plus >= MaxPlus)
        {
            Txt(d, $"<b>{selected.DisplayName}</b>\n<size=16>최대 강화 단계(+{MaxPlus})입니다</size>", 20, TextAnchor.MiddleLeft, Color.white,
                new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(16, 0), new Vector2(560, 70));
            return;
        }
        int chance = EnhanceChance(selected.plus), cost = EnhanceCost(selected);
        var next = new ItemStack { def = selected.def, grade = selected.grade, plus = selected.plus + 1 };
        Txt(d, $"<b>{selected.DisplayName}</b>  →  <color=#d08cff>+{selected.plus + 1}</color>\n" +
               $"<size=16>{ItemDatabase.StatLine(selected)} → {ItemDatabase.StatLine(next)}</size>\n" +
               $"<size=18>성공 확률 <color=#7dff8a><b>{chance}%</b></color>   비용 <color=#ffd34d>{cost:N0} G</color></size>",
            19, TextAnchor.MiddleLeft, Color.white, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(16, 0), new Vector2(440, 90));
        var b = MakeButton(d, "강화!", new Vector2(1, 0.5f), new Vector2(-90, 0), new Vector2(150, 56), Enhance, 24);
        b.interactable = Gold >= cost;
    }

    void Enhance()
    {
        var s = selected;
        if (s == null || s.plus >= MaxPlus) return;
        int cost = EnhanceCost(s);
        if (Gold < cost) return;
        Gold -= cost;
        if (Random.Range(0, 100) < EnhanceChance(s.plus))
        {
            s.plus++;
            GameUI.Instance.Toast($"강화 성공! {s.DisplayName}", new Color(0.5f, 1f, 0.55f));
        }
        else GameUI.Instance.Toast("강화 실패... (장비는 무사하다)", new Color(1f, 0.5f, 0.5f));
        Inv.Notify(); // 능력치/화면 갱신
        Rebuild();
    }

    // ───────── 제작 ─────────
    void BuildCraft()
    {
        Note("재료와 골드로 정해진 장비를 만든다. 등급은 항상 [일반].");
        float y = -36;
        foreach (var r in Recipes)
        {
            var def = ItemDatabase.Get(r.result);
            var s = new ItemStack { def = def };
            bool ok = Gold >= r.gold;
            var mats = new List<string>();
            foreach (var (id, n) in r.mats)
            {
                var md = ItemDatabase.Get(id);
                int have = Inv.CountOf(md);
                if (have < n) ok = false;
                mats.Add($"<color={(have >= n ? "#9dff9d" : "#ff8080")}>{md.name} {have}/{n}</color>");
            }
            var recipe = r;
            Row(ref y, def.color, $"<b>{s.DisplayName}</b>  <size=15>{ItemDatabase.StatLine(s)}</size>", string.Join("  ", mats),
                $"{r.gold:N0} G", ok, "제작", () => Craft(recipe));
        }
    }

    void Craft(Recipe r)
    {
        if (Gold < r.gold) return;
        foreach (var (id, n) in r.mats) if (Inv.CountOf(ItemDatabase.Get(id)) < n) return;
        if (System.Array.IndexOf(Inv.slots, null) < 0) { GameUI.Instance.Toast("인벤토리가 가득 찼다", new Color(1f, 0.5f, 0.5f)); return; }
        foreach (var (id, n) in r.mats) Inv.Remove(ItemDatabase.Get(id), n);
        Gold -= r.gold;
        var def = ItemDatabase.Get(r.result);
        Inv.Add(def);
        GameUI.Instance.Toast($"{def.name} 제작 완료!", Color.white);
        Rebuild();
    }

    // ───────── 공용 UI 조각 ─────────
    void Note(string text) =>
        Txt(content, text, 16, TextAnchor.MiddleLeft, new Color(1, 1, 1, 0.6f), new Vector2(0, 1), new Vector2(0, 1), new Vector2(4, 0), new Vector2(W - 50, 28));

    void Row(ref float y, Color icon, string title, string sub, string price, bool can, string action, System.Action onClick)
    {
        var row = MakeRect("Row", content, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(W - 40, 70));
        Img(row, RowBg, false);
        var ic = MakeRect("Icon", row, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(12, 0), new Vector2(46, 46));
        Img(ic, icon, false);
        Txt(row, title, 20, TextAnchor.UpperLeft, Color.white, new Vector2(0, 1), new Vector2(0, 1), new Vector2(72, -8), new Vector2(400, 28));
        Txt(row, sub, 15, TextAnchor.UpperLeft, new Color(1, 1, 1, 0.75f), new Vector2(0, 1), new Vector2(0, 1), new Vector2(72, -38), new Vector2(420, 26));
        Txt(row, price, 19, TextAnchor.MiddleRight, can ? new Color(1f, 0.85f, 0.35f) : new Color(1f, 0.45f, 0.45f),
            new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-130, 0), new Vector2(110, 30));
        var b = MakeButton(row, action, new Vector2(1, 0.5f), new Vector2(-60, 0), new Vector2(100, 44), onClick, 20);
        b.interactable = can;
        y -= 78;
    }

    // 인벤토리 24칸 격자 (8x3)
    void Grid(float y, System.Func<int, bool> show, System.Func<ItemStack, string> tag)
    {
        var list = new List<ItemStack>();
        for (int i = 0; i < Inventory.Capacity; i++) list.Add(show(i) ? Inv.slots[i] : null);
        GridOf(y, list, tag, fixedSlots: true);
    }

    void GridOf(float y, List<ItemStack> items, System.Func<ItemStack, string> tag, bool fixedSlots = false)
    {
        const int cols = 8; const float cell = 70, gap = 6;
        float startX = -(cols * cell + (cols - 1) * gap) / 2 + cell / 2;
        int n = fixedSlots ? Inventory.Capacity : Mathf.Max(items.Count, cols * 3);
        for (int i = 0; i < Mathf.Min(n, cols * 3); i++)
        {
            var s = i < items.Count ? items[i] : null;
            var pos = new Vector2(startX + (i % cols) * (cell + gap), y - cell / 2 - (i / cols) * (cell + gap));
            var slot = MakeRect("Slot", content, new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), pos, new Vector2(cell, cell));
            var bg = Img(slot, s != null && s == selected ? SelBg : new Color(0.18f, 0.17f, 0.2f));
            if (s == null) continue;
            var frameCol = s.def.category == ItemCategory.Loot ? new Color(0.35f, 0.32f, 0.3f) : ItemDatabase.GradeColor(s.grade);
            var ic = MakeRect("Icon", slot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(44, 44));
            Img(ic, s.def.color, false);
            var frame = MakeRect("Frame", slot, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 3), new Vector2(cell - 8, 4));
            Img(frame, frameCol, false);
            string corner = s.count > 1 ? $"x{s.count}" : s.plus > 0 ? $"+{s.plus}" : "";
            if (corner != "") Txt(slot, corner, 15, TextAnchor.LowerRight, Color.white, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-4, 6), new Vector2(60, 20)).fontStyle = FontStyle.Bold;
            string t = tag?.Invoke(s) ?? "";
            if (t != "") Txt(slot, t, 13, TextAnchor.UpperLeft, new Color(0.6f, 1f, 0.6f), new Vector2(0, 1), new Vector2(0, 1), new Vector2(4, -2), new Vector2(60, 18));
            var item = s;
            var btn = slot.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() => { selected = item; Rebuild(); });
            // 마우스를 올리면 이름 툴팁
            var hover = slot.gameObject.AddComponent<ShopHover>();
            hover.item = item;
        }
    }

    RectTransform Detail(float y)
    {
        var d = MakeRect("Detail", content, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(W - 40, 100));
        Img(d, RowBg, false);
        return d;
    }
}

// 상점 격자 칸 위에 마우스를 올리면 기존 툴팁을 띄운다
public class ShopHover : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler
{
    public ItemStack item;
    public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e) => GameUI.Instance.Hover(item);
    public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e) => GameUI.Instance.Hover(null);
}
