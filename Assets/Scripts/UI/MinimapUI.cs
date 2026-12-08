using UnityEngine;
using UnityEngine.UI;
using static UIKit;

// 오른쪽 위 미니맵. 던전 안에서만 보인다.
// 보스방(빨강)은 처음부터 표시, 나머지는 클리어한 방과 연결된 방만 드러난다.
public class MinimapUI : MonoBehaviour
{
    const float Cell = 36f, RoomPx = 26f;
    const int N = DungeonManager.GridSize;

    static readonly Color Unknown = new Color(0.3f, 0.3f, 0.35f, 0.9f);
    static readonly Color VisitedCol = new Color(0.62f, 0.62f, 0.68f);
    static readonly Color ClearedCol = new Color(0.45f, 0.7f, 0.5f);
    static readonly Color BossCol = new Color(0.9f, 0.2f, 0.2f);
    static readonly Color TreasureCol = new Color(0.95f, 0.78f, 0.25f);
    static readonly Color CurrentCol = new Color(1f, 1f, 1f);
    static readonly Color LinkCol = new Color(0.7f, 0.7f, 0.75f, 0.8f);

    RectTransform panel, grid;
    Text header;

    public static MinimapUI Create(RectTransform canvas)
    {
        float size = N * Cell + 16;
        var panel = MakeRect("Minimap", canvas, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-20, -20), new Vector2(size, size + 34));
        Img(panel, PanelBg, false);
        var m = panel.gameObject.AddComponent<MinimapUI>();
        m.panel = panel;
        m.header = Txt(panel, "", 20, TextAnchor.MiddleCenter, Accent, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -4), new Vector2(size, 28));
        m.header.fontStyle = FontStyle.Bold;
        m.grid = MakeRect("Grid", panel, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 8), new Vector2(N * Cell, N * Cell));
        return m;
    }

    void Start()
    {
        DungeonManager.Instance.MapChanged += Rebuild;
        Rebuild();
    }

    void OnDestroy()
    {
        if (DungeonManager.Instance) DungeonManager.Instance.MapChanged -= Rebuild;
    }

    Vector2 CellPos(Vector2Int c) => new Vector2((c.x + 0.5f) * Cell, (c.y + 0.5f) * Cell);

    void Rebuild()
    {
        var dm = DungeonManager.Instance;
        panel.gameObject.SetActive(dm.InDungeon && dm.Rooms.Count > 0);
        if (!panel.gameObject.activeSelf) return;

        header.text = $"던전 {dm.Floor}층 / {DungeonManager.MaxFloor}";
        for (int i = grid.childCount - 1; i >= 0; i--) Destroy(grid.GetChild(i).gameObject);

        // 연결 통로 (양쪽 방 중 하나라도 드러났으면)
        foreach (var kv in dm.Rooms)
        {
            var c = kv.Key;
            for (int d = 0; d < 2; d++) // 북, 동만 그리면 중복 없음
            {
                if (!kv.Value.links[d]) continue;
                var n = c + RoomController.DirOffset[d];
                if (!dm.Discovered.Contains(c) || !dm.Discovered.Contains(n)) continue;
                var mid = (CellPos(c) + CellPos(n)) / 2;
                var sz = d == 0 ? new Vector2(8, Cell - RoomPx + 4) : new Vector2(Cell - RoomPx + 4, 8);
                var r = MakeRect("Link", grid, Vector2.zero, new Vector2(0.5f, 0.5f), mid, sz);
                Img(r, LinkCol, false);
            }
        }

        // 방
        foreach (var kv in dm.Rooms)
        {
            var c = kv.Key; var room = kv.Value;
            if (!dm.Discovered.Contains(c)) continue;
            Color col =
                room.type == RoomType.Boss ? BossCol :
                room.type == RoomType.Treasure && dm.Visited.Contains(c) ? TreasureCol :
                room.cleared ? ClearedCol :
                dm.Visited.Contains(c) ? VisitedCol : Unknown;

            bool current = room == dm.Current;
            if (current)
            {
                var ring = MakeRect("Current", grid, Vector2.zero, new Vector2(0.5f, 0.5f), CellPos(c), Vector2.one * (RoomPx + 6));
                Img(ring, CurrentCol, false);
            }
            var r = MakeRect($"Room_{c.x}_{c.y}", grid, Vector2.zero, new Vector2(0.5f, 0.5f), CellPos(c), Vector2.one * RoomPx);
            Img(r, col, false);

            string mark = room.type == RoomType.Boss ? "B" : room.type == RoomType.Start ? "S" :
                          room.type == RoomType.Treasure && dm.Visited.Contains(c) ? "$" : current ? "●" : "";
            if (mark != "")
                Txt(r, mark, 16, TextAnchor.MiddleCenter, Color.black, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * RoomPx).fontStyle = FontStyle.Bold;
        }
    }
}
