using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UIKit;

// 런타임에 Canvas를 만들어 인벤토리(I), 유물 패널(오른쪽), 일시정지 메뉴(ESC)를 그린다.
// 창은 스택으로 관리: ESC는 맨 위 창부터 닫고, 열린 창이 없으면 일시정지.
public class GameUI : MonoBehaviour
{
    public static GameUI Instance { get; private set; }
    public static bool Paused { get; private set; }
    public const string TitleScene = "Title";

    RectTransform canvasRt, invWindow, relicPanel, tooltip, ghost, intakeZone, pauseRoot, settingsWindow;
    Text tooltipText, oddsText, toastText, resultName;
    Button craftButton;
    SlotView[] invSlots, relicSlots, equipSlots;
    RectTransform hud;
    Image hpFill, fadeImg;
    Text hpText, statText, goldText;
    public const float DungeonInventoryTimeScale = 0.25f; // 던전에서 인벤토리를 열면 시간이 느려진다
    SlotView resultSlot, dragSource;
    bool dropHandled;
    Coroutine toastRoutine, relicSlide;
    bool relicHidden;
    Text relicTabText;
    const float RelicShownX = -20f, RelicHiddenX = 380f, RelicY = -60f; // 숨기면 패널 폭만큼 화면 밖으로
    readonly List<RectTransform> openWindows = new List<RectTransform>();
    public bool AnyWindowOpen => openWindows.Count > 0;
    public RectTransform CanvasRt => canvasRt;
    readonly float[] gradeOdds = new float[5], catOdds = new float[3];

    static readonly Color SlotBg = new Color(0.18f, 0.17f, 0.2f, 1f);

    void Awake()
    {
        Instance = this;
        Paused = false;
        Time.timeScale = 1f;
        EnsureEventSystem();
        canvasRt = MakeCanvas("GameUICanvas", 10);
        BuildHud();
        BuildRelicPanel();
        MinimapUI.Create(canvasRt);
        ShopUI.Create(canvasRt);
        LootWindow.Create(canvasRt);
        BuildInventory();
        BuildPauseMenu();
        settingsWindow = SettingsWindow(canvasRt, () => Close(settingsWindow));
        settingsWindow.gameObject.SetActive(false);
        BuildOverlay();
    }

    void Start()
    {
        Inventory.Instance.Changed += Refresh;
        Relic.Instance.Changed += Refresh;
        Relic.Instance.Crafted += OnCrafted;
        Relic.Instance.PaperRead += OnPaperRead;
        if (PlayerStats.Instance) PlayerStats.Instance.Changed += RefreshHud;
        Refresh();
    }

    void OnDestroy()
    {
        if (Instance == this) { Paused = false; Time.timeScale = 1f; }
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.escapeKey.wasPressedThisFrame && !dragSource)
            {
                if (openWindows.Count > 0) Close(openWindows[openWindows.Count - 1]);
                else OpenPause();
            }
            else if (!Paused)
            {
                if (kb.iKey.wasPressedThisFrame) { if (invWindow.gameObject.activeSelf) Close(invWindow); else Open(invWindow); }
                // M: 던전 지도
                if (kb.mKey.wasPressedThisFrame && MinimapUI.Instance) MinimapUI.Instance.Toggle();
                // Tab: 인벤토리와 유물 창을 함께 열고 닫는다
                if (kb.tabKey.wasPressedThisFrame)
                {
                    bool open = !invWindow.gameObject.activeSelf;
                    if (open) Open(invWindow); else Close(invWindow);
                    if (Relic.Instance.unlocked && relicHidden == open) ToggleRelicPanel();
                }
                // 테스트용: F1으로 전리품 지급
                if (kb.f1Key.wasPressedThisFrame && Relic.Instance.unlocked) GiveTestLoot();
            }
        }
        if (!Paused)
        {
            bool slow = invWindow.gameObject.activeSelf && DungeonManager.Instance && DungeonManager.Instance.InDungeon;
            Time.timeScale = slow ? DungeonInventoryTimeScale : 1f;
        }
        if (invWindow.gameObject.activeSelf && StoryDirector.Instance)
            goldText.text = $"{StoryDirector.Instance.gold:N0} G";
        if (tooltip.gameObject.activeSelf && Mouse.current != null)
            tooltip.position = Mouse.current.position.ReadValue() + new Vector2(18, -18);
    }

    // ───────── 창 스택 ─────────
    public void Open(RectTransform w)
    {
        w.gameObject.SetActive(true);
        Focus(w);
    }

    public void Close(RectTransform w)
    {
        if (!openWindows.Remove(w)) return;
        w.gameObject.SetActive(false);
        Hover(null);
        if (w == pauseRoot) SetPaused(false);
    }

    public void Focus(RectTransform w)
    {
        if (!w.gameObject.activeSelf) return;
        openWindows.Remove(w);
        openWindows.Add(w);
        w.SetAsLastSibling();
        tooltip.SetAsLastSibling();
        ghost.SetAsLastSibling();
        fadeImg.transform.SetAsLastSibling();
    }

    // 화면 전체 페이드 (alpha 1 = 검정)
    public IEnumerator Fade(float to, float dur = 0.5f)
    {
        float from = fadeImg.color.a;
        fadeImg.transform.SetAsLastSibling();
        for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / dur)
        {
            fadeImg.color = new Color(0, 0, 0, Mathf.Lerp(from, to, t));
            yield return null;
        }
        fadeImg.color = new Color(0, 0, 0, to);
    }

    void OpenPause()
    {
        SetPaused(true);
        Open(pauseRoot);
    }

    void SetPaused(bool p)
    {
        Paused = p;
        Time.timeScale = p ? 0f : 1f;
    }

    void LoadScene(string scene)
    {
        SetPaused(false);
        SceneManager.LoadScene(scene);
    }

    // ───────── 드래그 & 드롭 ─────────
    public void BeginDrag(SlotView src, PointerEventData e)
    {
        dragSource = src;
        dropHandled = false;
        ghost.gameObject.SetActive(true);
        ghost.GetComponent<Image>().color = src.Item.def.color;
        ghost.GetComponentInChildren<Text>().text = src.label.text;
        ghost.position = e.position;
        Hover(null);
    }

    public void Drag(PointerEventData e) { if (dragSource) ghost.position = e.position; }

    public void EndDrag()
    {
        // 흡입구 칸을 바깥에 놓으면 인벤토리로 되돌린다
        if (dragSource && !dropHandled && dragSource.kind == SlotView.Kind.RelicInput)
            Relic.Instance.ReturnToInventory(dragSource.index);
        dragSource = null;
        ghost.gameObject.SetActive(false);
    }

    public void DropOn(SlotView target)
    {
        if (!dragSource) return;
        dropHandled = true;
        var relic = Relic.Instance;
        switch (dragSource.kind, target.kind)
        {
            case (SlotView.Kind.Inventory, SlotView.Kind.Inventory):
                if (dragSource != target) Inventory.Instance.Swap(dragSource.index, target.index);
                break;
            case (SlotView.Kind.Inventory, SlotView.Kind.RelicInput):
                relic.PutFromInventory(dragSource.index, target.index);
                break;
            case (SlotView.Kind.RelicInput, SlotView.Kind.Inventory):
                relic.ReturnToInventory(dragSource.index);
                break;
            case (SlotView.Kind.Inventory, SlotView.Kind.Equip):
                if (Inventory.EquipIndex(dragSource.Item.def) == target.index) TryEquip(dragSource.index);
                else Toast("이 칸에는 장착할 수 없습니다.", Color.white);
                break;
            case (SlotView.Kind.Equip, SlotView.Kind.Inventory):
                if (!Inventory.Instance.Unequip(dragSource.index)) Toast("인벤토리가 가득 찼습니다.", Color.white);
                break;
        }
    }

    // 더블클릭: 장착 / 해제
    public void DoubleClick(SlotView s)
    {
        if (s.Item == null) return;
        if (s.kind == SlotView.Kind.Inventory && Inventory.EquipIndex(s.Item.def) >= 0)
        {
            TryEquip(s.index);
            Hover(null);
        }
        else if (s.kind == SlotView.Kind.Equip && !Inventory.Instance.Unequip(s.index))
            Toast("인벤토리가 가득 찼습니다.", Color.white);
    }

    void TryEquip(int invIndex)
    {
        var err = Inventory.Instance.Equip(invIndex);
        if (!string.IsNullOrEmpty(err)) Toast(err, Color.white);
    }

    // 흡입구 영역(칸 사이 빈 곳 포함)에 떨어뜨리면 빈 칸에 넣는다
    public void DropOnIntake()
    {
        if (!dragSource) return;
        dropHandled = true;
        if (dragSource.kind == SlotView.Kind.Inventory && !Relic.Instance.PutFromInventory(dragSource.index))
            Toast("흡입구가 가득 찼습니다.", Color.white);
    }

    // 우클릭: 인벤토리 ↔ 흡입구 빠른 이동
    public void QuickMove(SlotView s)
    {
        if (s.Item == null) return;
        if (s.kind == SlotView.Kind.Inventory && Relic.Instance.unlocked) Relic.Instance.PutFromInventory(s.index);
        else if (s.kind == SlotView.Kind.RelicInput) Relic.Instance.ReturnToInventory(s.index);
        else if (s.kind == SlotView.Kind.Equip) Inventory.Instance.Unequip(s.index);
    }

    public void Hover(ItemStack s)
    {
        if (s == null || dragSource) { tooltip.gameObject.SetActive(false); return; }
        tooltip.gameObject.SetActive(true);
        var c = s.def.category == ItemCategory.Loot ? Color.white : ItemDatabase.GradeColor(s.grade);
        bool equip = s.def.category != ItemCategory.Loot;
        tooltipText.text = $"<color=#{ColorUtility.ToHtmlStringRGB(c)}><b>{s.DisplayName}</b></color>\n<size=16>{ItemDatabase.CategoryName(s.def.category)} · {ItemDatabase.StatLine(s)}</size>"
            + (equip ? "\n<size=14><color=#999999>더블클릭: 장착/해제</color></size>" : "");
        tooltip.sizeDelta = new Vector2(260, equip ? 84 : 64);
    }

    // ───────── 갱신 ─────────
    void Refresh()
    {
        var inv = Inventory.Instance;
        for (int i = 0; i < invSlots.Length; i++) invSlots[i].Set(inv.slots[i]);
        for (int i = 0; i < equipSlots.Length; i++) equipSlots[i].Set(inv.equipped[i]);
        RefreshHud();

        var relic = Relic.Instance;
        relicPanel.gameObject.SetActive(relic.unlocked);
        for (int i = 0; i < relicSlots.Length; i++) relicSlots[i].Set(relic.inputs[i]);
        resultSlot.Set(relic.lastResult);
        resultName.text = relic.lastResult != null ? relic.lastResult.DisplayName : "";
        resultName.color = relic.lastResult != null ? ItemDatabase.GradeColor(relic.lastResult.grade) : Color.white;

        if (!relic.oddsKnown)
        {
            // 아직 사용법을 모른다: 확률표를 전부 ??? 로 가린다
            oddsText.text = "<b>???</b>\n<color=#888888>???  ???  ???\n???  ???</color>\n<b>???</b>\n<color=#888888>???   ???   ???</color>";
            craftButton.interactable = relic.HasInput;
            return;
        }
        relic.GetOdds(gradeOdds, catOdds);
        var sb = new System.Text.StringBuilder("<b>등급 확률</b>\n");
        for (int g = 0; g < gradeOdds.Length; g++)
        {
            if (g == 3) sb.Append('\n'); // 다섯 등급은 한 줄에 안 들어가서 일반·고급·희귀 / 유니크·레전더리로 나눈다
            sb.Append($"<color=#{ColorUtility.ToHtmlStringRGB(ItemDatabase.GradeColor((Grade)g))}>{ItemDatabase.GradeName((Grade)g)} {gradeOdds[g] * 100f:0.#}%</color>  ");
        }
        sb.Append($"\n<b>종류 확률</b>\n무기 {catOdds[0] * 100f:0.#}%   방어구 {catOdds[1] * 100f:0.#}%   장신구 {catOdds[2] * 100f:0.#}%");
        oddsText.text = sb.ToString();
        craftButton.interactable = relic.HasInput;
    }

    void RefreshHud()
    {
        var ps = PlayerStats.Instance;
        hud.gameObject.SetActive(ps && Relic.Instance.unlocked);
        if (!ps) return;
        int max = ps.MaxHp;
        hpFill.fillAmount = max > 0 ? (float)ps.hp / max : 0;
        hpText.text = $"체력 {ps.hp} / {max}";
        statText.text = $"공격력 {ps.Attack}   방어력 {ps.Defense}";
    }

    public void ToggleRelicPanel()
    {
        relicHidden = !relicHidden;
        relicTabText.text = (relicHidden ? "◀" : "▶") + "\n\n유\n물";
        if (relicSlide != null) StopCoroutine(relicSlide);
        relicSlide = StartCoroutine(SlideRelic(relicHidden ? RelicHiddenX : RelicShownX));
    }

    IEnumerator SlideRelic(float targetX)
    {
        float startX = relicPanel.anchoredPosition.x;
        for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / 0.25f)
        {
            relicPanel.anchoredPosition = new Vector2(Mathf.Lerp(startX, targetX, Mathf.SmoothStep(0, 1, t)), RelicY);
            yield return null;
        }
        relicPanel.anchoredPosition = new Vector2(targetX, RelicY);
    }

    void OnCrafted(ItemStack s) => Toast($"{s.DisplayName} 생성!", ItemDatabase.GradeColor(s.grade));

    void OnPaperRead()
    {
        Toast("종이의 문자가 읽을 수 있는 표로 바뀌었다!", new Color(1f, 0.92f, 0.6f));
        ShowTutorial("유물 사용법",
            "종이에 적혀 있던 이상한 문자가 유물을 거치자 읽을 수 있는 표로 바뀌었다.\n\n" +
            "· 흡입구에 아이템을 최대 3개 넣고 [생성]을 누르면 새 장비가 나온다.\n" +
            "· 가치가 높은 재료를 넣을수록 좋은 등급이 나올 확률이 오른다.\n" +
            "· 날카로운 재료는 무기, 단단한 재료는 방어구, 마력이 깃든 재료는 장신구 쪽으로 기운다.\n" +
            "· 이제 유물 패널에 등급·종류 확률이 보인다.");
    }

    public void Toast(string msg, Color color)
    {
        if (toastRoutine != null) StopCoroutine(toastRoutine);
        toastRoutine = StartCoroutine(ToastRoutine(msg, color));
    }

    IEnumerator ToastRoutine(string msg, Color color)
    {
        toastText.text = msg;
        for (float t = 0; t < 2.2f; t += Time.unscaledDeltaTime)
        {
            color.a = t < 1.6f ? 1f : 1f - (t - 1.6f) / 0.6f;
            toastText.color = color;
            yield return null;
        }
        toastText.text = "";
    }

    void GiveTestLoot()
    {
        var loot = ItemDatabase.All.FindAll(d => d.category == ItemCategory.Loot && d.id != "rusty_nail");
        for (int i = 0; i < 3; i++) Inventory.Instance.Add(loot[Random.Range(0, loot.Count)]);
        Toast("(테스트) 전리품 3개 획득", Color.white);
    }

    // ───────── UI 생성 ─────────
    SlotView Slot(Transform parent, SlotView.Kind kind, int index, Vector2 anchor, Vector2 pos, float size)
    {
        var rt = MakeRect($"Slot_{kind}_{index}", parent, anchor, new Vector2(0.5f, 0.5f), pos, new Vector2(size, size));
        Img(rt, SlotBg);
        var sv = rt.gameObject.AddComponent<SlotView>();
        sv.kind = kind; sv.index = index;
        var fr = MakeRect("Frame", rt, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero); Stretch(fr, 3);
        sv.frame = Img(fr, Color.white, false);
        var ic = MakeRect("Icon", rt, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero); Stretch(ic, 7);
        sv.icon = Img(ic, Color.white, false);
        sv.label = Txt(rt, "", 15, TextAnchor.MiddleCenter, Color.black, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size - 8, size - 8));
        sv.label.fontStyle = FontStyle.Bold;
        sv.count = Txt(rt, "", 16, TextAnchor.LowerRight, Color.white, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-6, 4), new Vector2(40, 22));
        sv.count.gameObject.AddComponent<Outline>().effectColor = Color.black;
        sv.Set(null);
        return sv;
    }

    void BuildInventory()
    {
        const int cols = 6, rows = 4; const float cell = 72, pad = 20, equipRow = 100;
        float w = cols * cell + pad * 2, h = rows * cell + 68 + pad + 26 + equipRow + 40;
        invWindow = Window(canvasRt, "InventoryWindow", "인벤토리", new Vector2(-260, 0), new Vector2(w, h), () => Close(invWindow));
        Txt(invWindow, "[Tab]/[I]/[ESC] 닫기 · 우클릭: 유물에 넣기 · 더블클릭: 장착 · 제목 줄을 끌어 이동", 14, TextAnchor.MiddleCenter, new Color(1, 1, 1, 0.45f),
            new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 6), new Vector2(w - 20, 22));

        // 소지금 (그리드 아래)
        var goldBar = MakeRect("GoldBar", invWindow, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 32), new Vector2(w - pad * 2, 34));
        Img(goldBar, new Color(0.12f, 0.11f, 0.14f, 1f), false);
        goldText = Txt(goldBar, "", 20, TextAnchor.MiddleRight, new Color(1f, 0.82f, 0.25f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(w - pad * 2 - 20, 30));
        goldText.fontStyle = FontStyle.Bold;
        Txt(goldBar, "소지금", 18, TextAnchor.MiddleLeft, new Color(1, 1, 1, 0.6f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(w - pad * 2 - 20, 30));

        // 장비 칸
        // 화면 순서: 무기, 방패, 방어구, 장신구 (equipped 배열 번호와 다름)
        string[] equipNames = { "무기", "방어구", "장신구", "방패" };
        int[] screenPos = { 0, 2, 3, 1 };
        equipSlots = new SlotView[4];
        for (int i = 0; i < 4; i++)
        {
            float x = pad + 40 + screenPos[i] * 80;
            equipSlots[i] = Slot(invWindow, SlotView.Kind.Equip, i, new Vector2(0, 1), new Vector2(x, -95), cell - 8);
            Txt(invWindow, equipNames[i], 14, TextAnchor.UpperCenter, new Color(1, 1, 1, 0.55f), new Vector2(0, 1), new Vector2(0.5f, 1), new Vector2(x, -128), new Vector2(78, 20));
        }
        Txt(invWindow, "장비", 18, TextAnchor.MiddleLeft, Accent, new Vector2(0, 1), new Vector2(0, 1), new Vector2(pad + 320, -80), new Vector2(120, 30));

        invSlots = new SlotView[Inventory.Capacity];
        for (int i = 0; i < invSlots.Length; i++)
        {
            int c = i % cols, r = i / cols;
            invSlots[i] = Slot(invWindow, SlotView.Kind.Inventory, i, new Vector2(0, 1),
                new Vector2(pad + cell * c + cell / 2, -64 - equipRow - cell * r - cell / 2), cell - 8);
        }
        invWindow.gameObject.SetActive(false);
    }

    // 왼쪽 아래: 체력 바 + 능력치
    void BuildHud()
    {
        hud = MakeRect("PlayerHud", canvasRt, new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -20), new Vector2(380, 96));
        Img(hud, PanelBg, false);
        var barBg = MakeRect("HpBarBg", hud, new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -14), new Vector2(352, 34));
        Img(barBg, new Color(0.25f, 0.08f, 0.08f), false);
        var fill = MakeRect("HpFill", barBg, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
        Stretch(fill, 3);
        hpFill = Img(fill, new Color(0.85f, 0.2f, 0.2f), false);
        hpFill.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.one * 0.5f);
        hpFill.type = Image.Type.Filled;
        hpFill.fillMethod = Image.FillMethod.Horizontal;
        hpText = Txt(barBg, "", 20, TextAnchor.MiddleCenter, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(340, 30));
        hpText.fontStyle = FontStyle.Bold;
        hpText.gameObject.AddComponent<Outline>().effectColor = Color.black;
        statText = Txt(hud, "", 18, TextAnchor.MiddleLeft, new Color(0.9f, 0.9f, 0.9f), new Vector2(0, 0), new Vector2(0, 0), new Vector2(16, 10), new Vector2(350, 30));
        hud.gameObject.SetActive(false);
    }

    void BuildRelicPanel()
    {
        relicPanel = MakeRect("RelicPanel", canvasRt, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(RelicShownX, RelicY), new Vector2(380, 660));
        Img(relicPanel, PanelBg);

        // 왼쪽 가장자리의 숨기기/펼치기 탭 (패널이 숨겨져도 화면에 남는다)
        var tab = MakeButton(relicPanel, "", new Vector2(0, 0.5f), new Vector2(-22, 0), new Vector2(44, 140), ToggleRelicPanel, 22);
        tab.GetComponent<Image>().color = new Color(0.22f, 0.16f, 0.3f, 0.95f);
        relicTabText = tab.GetComponentInChildren<Text>();
        relicTabText.text = "▶\n\n유\n물";
        relicTabText.color = Accent;
        var top = new Vector2(0.5f, 1);
        Txt(relicPanel, "유물", 36, TextAnchor.MiddleCenter, Accent, top, top, new Vector2(0, -14), new Vector2(340, 50)).fontStyle = FontStyle.Bold;

        // 흡입구
        Txt(relicPanel, "▼ 흡입구", 20, TextAnchor.MiddleLeft, Accent, top, top, new Vector2(0, -70), new Vector2(340, 30));
        intakeZone = MakeRect("IntakeZone", relicPanel, top, top, new Vector2(0, -102), new Vector2(340, 140));
        Img(intakeZone, new Color(0.3f, 0.15f, 0.4f, 0.6f));
        intakeZone.gameObject.AddComponent<IntakeDropZone>();
        relicSlots = new SlotView[Relic.InputSlots];
        for (int i = 0; i < relicSlots.Length; i++)
            relicSlots[i] = Slot(intakeZone, SlotView.Kind.RelicInput, i, new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 104, 10), 90);
        Txt(intakeZone, "아이템을 끌어다 넣으세요", 15, TextAnchor.LowerCenter, new Color(1, 1, 1, 0.55f), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 4), new Vector2(330, 22));

        // 확률 (확률형 아이템 정보 공개용)
        oddsText = Txt(relicPanel, "", 17, TextAnchor.UpperLeft, new Color(0.9f, 0.9f, 0.9f), top, top, new Vector2(0, -258), new Vector2(340, 120));
        oddsText.lineSpacing = 1.15f;

        // 생성 버튼
        craftButton = MakeButton(relicPanel, "생성", top, new Vector2(0, -423), new Vector2(340, 66), () =>
        {
            var err = Relic.Instance.Synthesize();
            if (err != null) Toast(err, Color.white);
        }, 28);
        craftButton.GetComponent<Image>().color = new Color(0.55f, 0.3f, 0.8f);

        // 출구 (마지막 결과)
        Txt(relicPanel, "▲ 출구", 20, TextAnchor.MiddleLeft, Accent, top, top, new Vector2(0, -476), new Vector2(340, 30));
        var outRt = MakeRect("Output", relicPanel, top, top, new Vector2(0, -508), new Vector2(340, 120));
        Img(outRt, new Color(0.15f, 0.12f, 0.2f, 0.8f));
        resultSlot = Slot(outRt, SlotView.Kind.Result, 0, new Vector2(0, 0.5f), new Vector2(65, 0), 90);
        resultName = Txt(outRt, "", 20, TextAnchor.MiddleLeft, Color.white, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(125, 0), new Vector2(205, 100));
        resultName.fontStyle = FontStyle.Bold;

        Txt(relicPanel, "[F1] 테스트 전리품", 14, TextAnchor.LowerCenter, new Color(1, 1, 1, 0.35f), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 8), new Vector2(340, 20));
    }

    // ───────── 이동 안내 (W A S D를 한 번씩 다 누르면 사라짐) ─────────
    public void ShowMoveHint() => StartCoroutine(MoveHintRoutine());

    IEnumerator MoveHintRoutine()
    {
        const float key = 54, gap = 8;
        var hint = MakeRect("MoveHint", canvasRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -150), new Vector2(170 + 4 * key + 3 * gap + 30, key + 24));
        Img(hint, PanelBg, false);
        var group = hint.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        var label = Txt(hint, "이동", 26, TextAnchor.MiddleCenter, Accent, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(16, 0), new Vector2(150, key));
        label.fontStyle = FontStyle.Bold;

        string[] names = { "W", "A", "S", "D" };
        var boxes = new Image[4];
        for (int i = 0; i < 4; i++)
        {
            var b = MakeRect("Key_" + names[i], hint, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(170 + i * (key + gap), 0), new Vector2(key, key));
            boxes[i] = Img(b, ButtonColor, false);
            Txt(b, names[i], 28, TextAnchor.MiddleCenter, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(key, key)).fontStyle = FontStyle.Bold;
        }

        // 나타나기
        for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / 0.3f) { group.alpha = t; yield return null; }
        group.alpha = 1;

        var pressed = new bool[4];
        var done = new Color(0.35f, 0.75f, 0.45f);
        while (!(pressed[0] && pressed[1] && pressed[2] && pressed[3]))
        {
            var kb = Keyboard.current;
            if (kb != null && !Paused)
            {
                var keys = new[] { kb.wKey, kb.aKey, kb.sKey, kb.dKey };
                for (int i = 0; i < 4; i++)
                    if (!pressed[i] && keys[i].isPressed) { pressed[i] = true; boxes[i].color = done; }
            }
            yield return null;
        }

        // 다 눌렀으면 잠깐 보여주고 사라진다
        yield return new WaitForSecondsRealtime(0.5f);
        for (float t = 1; t > 0; t -= Time.unscaledDeltaTime / 0.5f) { group.alpha = t; yield return null; }
        Destroy(hint.gameObject);
    }

    // ───────── 튜토리얼 창 (확인/ESC로 닫을 때까지 플레이어 정지) ─────────
    RectTransform tutorialWindow;

    public void ShowTutorial(string title, string body) => StartCoroutine(TutorialRoutine(title, body));

    IEnumerator TutorialRoutine(string title, string body)
    {
        const float w = 620, h = 420;
        if (tutorialWindow) Destroy(tutorialWindow.gameObject);
        tutorialWindow = Window(canvasRt, "TutorialWindow", title, Vector2.zero, new Vector2(w, h), () => Close(tutorialWindow));
        var t = Txt(tutorialWindow, body, 19, TextAnchor.UpperLeft, Color.white,
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -68), new Vector2(w - 56, h - 150));
        t.lineSpacing = 1.15f;
        MakeButton(tutorialWindow, "확인", new Vector2(0.5f, 0), new Vector2(0, 42), new Vector2(160, 50), () => Close(tutorialWindow), 22);

        var story = StoryDirector.Instance;
        story.Lock(true);
        Open(tutorialWindow);
        yield return new WaitUntil(() => !tutorialWindow || !tutorialWindow.gameObject.activeSelf);
        story.Lock(false);
    }

    void BuildPauseMenu()
    {
        // 화면 전체를 어둡게 덮어 뒤쪽 클릭을 막는다
        pauseRoot = MakeRect("PauseMenu", canvasRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Stretch(pauseRoot);
        Img(pauseRoot, new Color(0, 0, 0, 0.6f));

        var panel = MakeRect("Panel", pauseRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(420, 460));
        Img(panel, PanelBg);
        var top = new Vector2(0.5f, 1);
        Txt(panel, "일시정지", 36, TextAnchor.MiddleCenter, Accent, top, top, new Vector2(0, -24), new Vector2(380, 56)).fontStyle = FontStyle.Bold;

        var size = new Vector2(320, 64);
        MakeButton(panel, "계속하기", top, new Vector2(0, -130), size, () => Close(pauseRoot));
        MakeButton(panel, "설정", top, new Vector2(0, -210), size, () => Open(settingsWindow));
        MakeButton(panel, "다시 시작", top, new Vector2(0, -290), size, () => LoadScene(SceneManager.GetActiveScene().name));
        MakeButton(panel, "타이틀로", top, new Vector2(0, -370), size, () => LoadScene(TitleScene));
        pauseRoot.gameObject.SetActive(false);
    }

    void BuildOverlay()
    {
        toastText = Txt(canvasRt, "", 30, TextAnchor.MiddleCenter, Color.white, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -110), new Vector2(900, 50));
        toastText.fontStyle = FontStyle.Bold;
        toastText.gameObject.AddComponent<Outline>().effectColor = Color.black;

        tooltip = MakeRect("Tooltip", canvasRt, Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(240, 64));
        Img(tooltip, new Color(0, 0, 0, 0.85f), false);
        tooltipText = Txt(tooltip, "", 19, TextAnchor.MiddleLeft, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(220, 60));
        tooltip.gameObject.SetActive(false);

        ghost = MakeRect("DragGhost", canvasRt, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(70, 70));
        Img(ghost, Color.white, false);
        Txt(ghost, "", 15, TextAnchor.MiddleCenter, Color.black, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(66, 66)).fontStyle = FontStyle.Bold;
        ghost.gameObject.SetActive(false);

        var fade = MakeRect("Fade", canvasRt, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
        Stretch(fade);
        fadeImg = Img(fade, new Color(0, 0, 0, 0), false);
    }
}

public class IntakeDropZone : MonoBehaviour, IDropHandler
{
    public void OnDrop(PointerEventData e) => GameUI.Instance.DropOnIntake();
}
