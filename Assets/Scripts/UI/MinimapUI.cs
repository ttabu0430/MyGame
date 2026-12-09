using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static UIKit;

// [M] 던전 지도 창. 던전 안에서만 열린다.
// 구역(방)은 실제 크기 비율대로 그리고, 통로로 이어 보여준다.
// 보스 구역(빨강)은 처음부터 표시, 나머지는 가 본 구역과 그 옆 구역만 드러난다.
// 클리어한 구역을 더블클릭하면 그곳으로 순간이동.
public class MinimapUI : MonoBehaviour
{
    public static MinimapUI Instance { get; private set; }

    const float W = 820, H = 640, Pad = 30;

    static readonly Color Unknown = new Color(0.3f, 0.3f, 0.35f, 0.9f);
    static readonly Color VisitedCol = new Color(0.62f, 0.62f, 0.68f);
    static readonly Color ClearedCol = new Color(0.45f, 0.7f, 0.5f);
    static readonly Color BattleCol = new Color(0.85f, 0.45f, 0.3f);
    static readonly Color BossCol = new Color(0.9f, 0.2f, 0.2f);
    static readonly Color TreasureCol = new Color(0.95f, 0.78f, 0.25f);
    static readonly Color PathCol = new Color(0.5f, 0.5f, 0.56f, 0.9f);

    RectTransform window, area, playerDot;
    Vector2 worldMin; float scale = 1f;

    public bool IsOpen => window.gameObject.activeSelf;

    public static MinimapUI Create(RectTransform canvas)
    {
        var w = Window(canvas, "MapWindow", "던전 1층 지도", Vector2.zero, new Vector2(W, H + 48 + 40), null);
        var m = w.gameObject.AddComponent<MinimapUI>();
        Instance = m;
        m.window = w;
        var bg = PanelBg; bg.a = 1f;
        w.GetComponent<Image>().color = bg;   // 뒤쪽 월드 글자가 비치지 않게 불투명
        MakeButton(w.Find("TitleBar"), "X", new Vector2(1, 0.5f), new Vector2(-26, 0), new Vector2(40, 36), m.Close, 20);
        m.area = MakeRect("Area", w, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(W, H));
        Txt(w, "<color=#e64444>■</color> 보스   <color=#73b380>■</color> 클리어   <color=#d97350>■</color> 전투 중   <color=#9e9eae>■</color> 가 본 곳   <color=#4d4d59>■</color> 미탐색      " +
               "클리어한 구역 <color=#d08cff>더블클릭</color> = 순간이동   ·   [M]/[ESC] 닫기",
            16, TextAnchor.MiddleCenter, new Color(1, 1, 1, 0.75f), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 8), new Vector2(W - 20, 28));
        w.gameObject.SetActive(false);
        return m;
    }

    void Start() => DungeonManager.Instance.MapChanged += OnMapChanged;

    void OnDestroy()
    {
        if (DungeonManager.Instance) DungeonManager.Instance.MapChanged -= OnMapChanged;
    }

    public void Toggle()
    {
        if (IsOpen) { Close(); return; }
        var dm = DungeonManager.Instance;
        if (!dm || !dm.InDungeon)
        {
            GameUI.Instance.Toast("지도는 던전 안에서만 볼 수 있다", new Color(0.85f, 0.85f, 0.9f));
            return;
        }
        if (dm.InBranch)
        {
            GameUI.Instance.Toast(dm.BranchStatus, new Color(0.85f, 0.85f, 0.9f));
            return;
        }
        GameUI.Instance.Open(window);
        Rebuild();
    }

    public void Close() => GameUI.Instance.Close(window);

    void OnMapChanged()
    {
        if (!IsOpen) return;
        if (!DungeonManager.Instance.InDungeon) Close();
        else Rebuild();
    }

    Vector2 ToMap(Vector3 world) => (new Vector2(world.x, world.z) - worldMin) * scale + new Vector2(Pad, Pad);

    void Rebuild()
    {
        var dm = DungeonManager.Instance;
        for (int i = area.childCount - 1; i >= 0; i--) Destroy(area.GetChild(i).gameObject);
        if (dm.Rooms.Count == 0) return;

        // 맵 전체가 창에 들어가도록 축척 계산
        Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = -min;
        foreach (var r in dm.Rooms.Values)
        {
            var c = new Vector2(r.Center.x, r.Center.z);
            min = Vector2.Min(min, c - r.half); max = Vector2.Max(max, c + r.half);
        }
        var size = max - min;
        scale = Mathf.Min((W - Pad * 2) / size.x, (H - Pad * 2) / size.y);
        worldMin = min - ((new Vector2(W - Pad * 2, H - Pad * 2) / scale - size) / 2);   // 가운데 정렬

        // 통로 (양쪽 구역이 모두 드러났을 때)
        foreach (var (a, b, rect) in dm.Paths)
        {
            if (!dm.Discovered.Contains(a) || !dm.Discovered.Contains(b)) continue;
            var p0 = ToMap(new Vector3(rect.xMin, 0, rect.yMin));
            var p1 = ToMap(new Vector3(rect.xMax, 0, rect.yMax));
            var rt = MakeRect("Path", area, Vector2.zero, Vector2.zero, p0, p1 - p0);
            Img(rt, PathCol, false);
        }

        // 구역
        foreach (var kv in dm.Rooms)
        {
            var c = kv.Key; var room = kv.Value;
            if (!dm.Discovered.Contains(c)) continue;
            bool visited = dm.Visited.Contains(c);
            Color col =
                room.type == RoomType.Boss ? BossCol :
                room.InBattle ? BattleCol :
                room.type == RoomType.Treasure && visited ? TreasureCol :
                room.cleared ? ClearedCol :
                visited ? VisitedCol : Unknown;

            var rt = MakeRect($"Room_{c.x}_{c.y}", area, Vector2.zero, new Vector2(0.5f, 0.5f), ToMap(room.Center), room.half * 2 * scale);
            bool canTeleport = room.cleared;
            Img(rt, col, canTeleport);
            if (canTeleport) rt.gameObject.AddComponent<MinimapRoomClick>().cell = c;

            string mark = room.type == RoomType.Boss ? "보스" : room.type == RoomType.Start ? "입구" :
                          room.type == RoomType.Treasure && visited ? "보물" : !visited ? "?" : "";
            if (mark != "")
                Txt(rt, mark, 18, TextAnchor.MiddleCenter, new Color(0, 0, 0, 0.8f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, rt.sizeDelta).fontStyle = FontStyle.Bold;
        }

        // 현재 위치
        var ring = MakeRect("PlayerRing", area, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * 18);
        Img(ring, Color.black, false);
        playerDot = ring;
        var dot = MakeRect("Dot", ring, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * 12);
        Img(dot, Color.white, false);
        UpdateDot();
    }

    void Update() => UpdateDot();

    void UpdateDot()
    {
        if (!playerDot || !PlayerStats.Instance) return;
        playerDot.anchoredPosition = ToMap(PlayerStats.Instance.transform.position);
        playerDot.localScale = Vector3.one * (1f + 0.15f * Mathf.Sin(Time.unscaledTime * 6f));
    }
}

// 지도의 구역 칸: 더블클릭하면 순간이동
public class MinimapRoomClick : MonoBehaviour, IPointerClickHandler
{
    public Vector2Int cell;

    public void OnPointerClick(PointerEventData e)
    {
        if (e.button != PointerEventData.InputButton.Left || e.clickCount < 2) return;
        MinimapUI.Instance.Close();
        DungeonManager.Instance.TeleportTo(cell);
    }
}
