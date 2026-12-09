using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

// 던전 1층: 하나로 이어진 넓은 맵.
// 크기가 제각각인 구역(방) 여러 개가 통로로 이어져 있고, 문 없이 걸어서 오간다.
// 전투 구역에 들어서면 통로 입구가 봉쇄되고, 마물을 모두 쓰러뜨리면 다시 열린다.
// 맵 곳곳에 파밍 요소(모험가 시체, 마물 사체, 상자, 약초)가 놓여 있다.
// [M] 지도: 클리어한 구역을 더블클릭하면 그곳으로 순간이동.
// 골렘(중간 보스)을 쓰러뜨리면 분기 길로 이어진다 (DungeonBranch.cs).
// (마을 씬 안, 멀리 떨어진 곳에 생성 → 순간이동)
public partial class DungeonManager : MonoBehaviour
{
    public static DungeonManager Instance { get; private set; }

    public const int GridSize = 4;
    const int AreaCount = 8;
    const int BossMinDistance = 3;   // 보스 구역은 시작에서 최소 이만큼(지나는 구역 수) 떨어진 곳
    const float Spacing = 42f;       // 구역 중심 사이 기본 거리
    const float PathWidth = 6f;      // 통로 폭
    const float WallHeight = 2.6f;

    [Header("Materials")]
    public Material floorMaterial;
    public Material wallMaterial;
    public Material gateMaterial;

    [Header("Places")]
    public Vector3 origin = new Vector3(0, 0, 300);
    public Transform villageReturnPoint;
    public Transform revivePoint; // 죽었을 때 깨어나는 곳 (수도원 앞)

    public bool InDungeon { get; private set; }

    // 지도용 상태
    public readonly Dictionary<Vector2Int, RoomController> Rooms = new Dictionary<Vector2Int, RoomController>();
    public readonly List<(Vector2Int a, Vector2Int b, Rect rect)> Paths = new List<(Vector2Int, Vector2Int, Rect)>();
    public readonly HashSet<Vector2Int> Discovered = new HashSet<Vector2Int>();
    public readonly HashSet<Vector2Int> Visited = new HashSet<Vector2Int>();
    public RoomController Current { get; private set; }   // 플레이어가 서 있는 구역 (통로에서는 마지막 구역)
    public RoomController Boss { get; private set; }
    public event Action MapChanged;
    bool tutorialShown; // 첫 전투 구역 클리어 시 안내 (한 번만)

    Transform root;
    bool transitioning;
    public bool Transitioning => transitioning;
    public bool InBattle { get { foreach (var r in Rooms.Values) if (r.InBattle) return true; return false; } }

    void Awake() => Instance = this;

    void Start() => PlayerStats.Instance.Died += () => { if (InDungeon) StartCoroutine(DeathSequence()); };

    void Update()
    {
        if (!InDungeon || !PlayerStats.Instance) return;
        var pos = PlayerStats.Instance.transform.position;
        foreach (var r in Rooms.Values)
        {
            if (r == Current || !r.Contains(pos)) continue;
            Current = r;
            Visit(r);
            break;
        }
    }

    void Visit(RoomController r)
    {
        Visited.Add(r.gridPos);
        Discovered.Add(r.gridPos);
        for (int d = 0; d < 4; d++)
            if (r.links[d]) Discovered.Add(r.gridPos + RoomController.DirOffset[d]);
        MapChanged?.Invoke();
    }

    // ───────── 입장 / 퇴장 ─────────
    public IEnumerator Enter()
    {
        if (transitioning) yield break;
        transitioning = true;
        StoryDirector.Instance.Lock(true);
        yield return GameUI.Instance.Fade(1f);

        BuildFloor();
        PlayerStats.Instance.HealFull();
        InDungeon = true;

        yield return GameUI.Instance.Fade(0f);
        GameUI.Instance.Toast("던전 1층", new Color(1f, 0.55f, 0.45f));
        StoryDirector.Instance.Lock(false);
        transitioning = false;
    }

    IEnumerator Exit(string message, string objective, Transform at = null)
    {
        if (transitioning) yield break;
        transitioning = true;
        StoryDirector.Instance.Lock(true);
        yield return GameUI.Instance.Fade(1f);

        ClearFloor();
        if (!at) at = villageReturnPoint;
        Teleport(at.position, at.rotation);
        PlayerStats.Instance.HealFull();
        InDungeon = false;
        StoryDirector.Instance.SetObjective(objective);
        MapChanged?.Invoke();

        yield return GameUI.Instance.Fade(0f);
        GameUI.Instance.Toast(message, Color.white);
        StoryDirector.Instance.Lock(false);
        transitioning = false;
    }

    IEnumerator DeathSequence()
    {
        StoryDirector.Instance.Lock(true);
        GameUI.Instance.Toast("쓰러졌다...", new Color(1f, 0.4f, 0.4f));
        yield return new WaitForSecondsRealtime(1.5f);
        // 죽으면 수도원 앞에서 부활 (수녀가 치료해 준다)
        yield return Exit("정신을 차려보니 수도원 앞이다.", "체력을 회복했다. 다시 던전에 도전하자", revivePoint);
        StoryDirector.Instance.OnRevived();
    }

    // ───────── 맵 생성 ─────────
    void ClearFloor()
    {
        foreach (var e in Enemy.All.ToArray()) Destroy(e.gameObject);
        foreach (var p in FindObjectsByType<ItemPickup>()) Destroy(p.gameObject);
        if (root) Destroy(root.gameObject);
        ClearBranch();
        Rooms.Clear(); Paths.Clear(); Discovered.Clear(); Visited.Clear(); lootContents.Clear();
        if (LootWindow.Instance) LootWindow.Instance.Close();
        Current = null; Boss = null;
    }

    void BuildFloor()
    {
        ClearFloor();
        root = new GameObject("Dungeon_F1").transform;
        root.position = origin;

        var layout = GenerateLayout(AreaCount, out var start, out var boss, out var treasure);

        // 1) 구역 위치와 크기 (조금씩 어긋나게 배치해서 격자 느낌을 줄인다)
        foreach (var kv in layout)
        {
            var cell = kv.Key;
            var type = cell == start ? RoomType.Start : cell == boss ? RoomType.Boss : cell == treasure ? RoomType.Treasure : RoomType.Battle;
            Vector2 half = type switch
            {
                RoomType.Start => new Vector2(8, 8),
                RoomType.Boss => new Vector2(13, 13),
                RoomType.Treasure => new Vector2(7, 7),
                _ => new Vector2(Random.Range(9, 14), Random.Range(9, 14)),
            };
            var jitter = new Vector3(Random.Range(-3f, 3f), 0, Random.Range(-3f, 3f));
            var go = new GameObject($"Area_{cell.x}_{cell.y}_{type}");
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(cell.x * Spacing, 0, cell.y * Spacing) + jitter;
            var room = go.AddComponent<RoomController>();
            room.type = type; room.half = half; room.gridPos = cell; room.links = kv.Value;
            Rooms[cell] = room;
        }

        // 2) 통로 (북·동 방향만 보면 중복 없음). 구역마다 통로가 붙는 위치를 기록
        var openings = new Dictionary<(Vector2Int, int), float>();
        foreach (var kv in layout)
            for (int d = 0; d < 2; d++)
            {
                if (!kv.Value[d]) continue;
                var a = Rooms[kv.Key]; var b = Rooms[kv.Key + RoomController.DirOffset[d]];
                BuildPath(a, b, d, openings);
            }

        // 3) 구역 바닥·벽·봉쇄문
        foreach (var room in Rooms.Values) BuildArea(room, openings);

        // 4) 바깥 어둠 (빈 공간이 하얗게 보이지 않게)
        var bg = Box("Void", root.position + new Vector3(1.5f * Spacing, -0.6f, 1.5f * Spacing), new Vector3(8 * Spacing, 0.1f, 8 * Spacing), null, new Color(0.05f, 0.04f, 0.06f), false);
        bg.transform.SetParent(root, true);

        // 5) 파밍 요소
        foreach (var room in Rooms.Values) PlaceProps(room);
        foreach (var p in Paths) if (Random.value < 0.6f) PlacePathProp(p.rect);

        Boss = Rooms[boss];
        Discovered.Add(boss);
        var s = Rooms[start];
        Teleport(s.Center + Vector3.up * 0.05f, Quaternion.LookRotation(Vector3.forward));
        Current = s;
        Visit(s);
        StoryDirector.Instance.SetObjective("골렘이 있는 보스 구역을 찾아가자 ([M] 지도)");
    }

    void BuildPath(RoomController a, RoomController b, int d, Dictionary<(Vector2Int, int), float> openings)
    {
        Vector3 pa = a.Center, pb = b.Center;
        Rect rect;
        if (d == 1) // 동쪽: x 방향 통로
        {
            float x0 = pa.x + a.half.x, x1 = pb.x - b.half.x;
            float lo = Mathf.Max(pa.z - a.half.y, pb.z - b.half.y) + PathWidth / 2 + 1;
            float hi = Mathf.Min(pa.z + a.half.y, pb.z + b.half.y) - PathWidth / 2 - 1;
            float cz = Mathf.Clamp((pa.z + pb.z) / 2 + Random.Range(-3f, 3f), lo, hi);
            openings[(a.gridPos, 1)] = cz; openings[(b.gridPos, 3)] = cz;
            rect = Rect.MinMaxRect(x0, cz - PathWidth / 2, x1, cz + PathWidth / 2);
            Wall(new Vector3((x0 + x1) / 2, 0, cz + PathWidth / 2 + 0.5f), new Vector3(x1 - x0, WallHeight, 1));
            Wall(new Vector3((x0 + x1) / 2, 0, cz - PathWidth / 2 - 0.5f), new Vector3(x1 - x0, WallHeight, 1));
        }
        else // 북쪽: z 방향 통로
        {
            float z0 = pa.z + a.half.y, z1 = pb.z - b.half.y;
            float lo = Mathf.Max(pa.x - a.half.x, pb.x - b.half.x) + PathWidth / 2 + 1;
            float hi = Mathf.Min(pa.x + a.half.x, pb.x + b.half.x) - PathWidth / 2 - 1;
            float cx = Mathf.Clamp((pa.x + pb.x) / 2 + Random.Range(-3f, 3f), lo, hi);
            openings[(a.gridPos, 0)] = cx; openings[(b.gridPos, 2)] = cx;
            rect = Rect.MinMaxRect(cx - PathWidth / 2, z0, cx + PathWidth / 2, z1);
            Wall(new Vector3(cx + PathWidth / 2 + 0.5f, 0, (z0 + z1) / 2), new Vector3(1, WallHeight, z1 - z0));
            Wall(new Vector3(cx - PathWidth / 2 - 0.5f, 0, (z0 + z1) / 2), new Vector3(1, WallHeight, z1 - z0));
        }
        Box("PathFloor", new Vector3(rect.center.x, -0.1f, rect.center.y), new Vector3(rect.width + 0.2f, 0.2f, rect.height + 0.2f), floorMaterial, new Color(0.3f, 0.28f, 0.3f), true);
        Paths.Add((a.gridPos, b.gridPos, rect));
    }

    void BuildArea(RoomController room, Dictionary<(Vector2Int, int), float> openings)
    {
        var c = room.Center; var h = room.half;
        var floorCol = room.type == RoomType.Boss ? new Color(0.35f, 0.22f, 0.22f) : new Color(0.32f, 0.3f, 0.33f);
        var floor = Box("Floor", c + Vector3.down * 0.1f, new Vector3(h.x * 2 + 2, 0.2f, h.y * 2 + 2), room.type == RoomType.Boss ? null : floorMaterial, floorCol, true);
        floor.transform.SetParent(room.transform, true);

        bool battle = room.type == RoomType.Battle || room.type == RoomType.Boss;
        for (int d = 0; d < 4; d++)
        {
            bool alongX = d == 0 || d == 2;              // 북/남 벽은 x 방향으로 길다
            float sign = d == 0 || d == 1 ? 1 : -1;
            float len = alongX ? h.x + 1 : h.y + 1;       // 벽 절반 길이 (모서리 덮기)
            float line = (alongX ? h.y : h.x) + 0.5f;     // 중심에서 벽까지
            Vector3 Pos(float along) => alongX ? c + new Vector3(along, 0, sign * line) : c + new Vector3(sign * line, 0, along);
            Vector3 Size(float length, float thick) => alongX ? new Vector3(length, WallHeight, thick) : new Vector3(thick, WallHeight, length);

            if (!openings.TryGetValue((room.gridPos, d), out float open))
            {
                Wall(Pos(0), Size(len * 2, 1)).transform.SetParent(room.transform, true);
                continue;
            }
            float o = open - (alongX ? c.x : c.z);        // 구역 기준 통로 위치
            float g0 = o - PathWidth / 2, g1 = o + PathWidth / 2;
            Wall(Pos((-len + g0) / 2), Size(g0 + len, 1)).transform.SetParent(room.transform, true);
            Wall(Pos((g1 + len) / 2), Size(len - g1, 1)).transform.SetParent(room.transform, true);

            if (!battle) continue;
            var gate = Box("Gate", Pos(o), Size(PathWidth, 0.6f), gateMaterial, new Color(0.9f, 0.25f, 0.2f), true);
            var r = gate.GetComponent<Renderer>();
            r.material.EnableKeyword("_EMISSION");
            r.material.SetColor("_EmissionColor", new Color(0.9f, 0.2f, 0.1f) * 1.5f);
            gate.transform.SetParent(room.transform, true);
            gate.SetActive(false);
            room.gates.Add(gate);
        }

        if (room.type == RoomType.Boss)
        {
            var mark = Box("BossMark", c + Vector3.up * 0.01f, new Vector3(5, 0.02f, 5), null, new Color(0.6f, 0.12f, 0.12f), false);
            mark.transform.SetParent(room.transform, true);
        }
    }

    GameObject Wall(Vector3 basePos, Vector3 size)
    {
        var w = Box("Wall", basePos + Vector3.up * size.y / 2, size, wallMaterial, new Color(0.22f, 0.2f, 0.25f), true);
        return w;
    }

    GameObject Box(string name, Vector3 pos, Vector3 size, Material mat, Color color, bool collider)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        if (!collider) Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(root, false);
        go.transform.position = pos;
        go.transform.localScale = size;
        var r = go.GetComponent<Renderer>();
        if (mat) r.sharedMaterial = mat; else r.material.color = color;
        return go;
    }

    // 무작위 트리 + 약간의 순환. 보스는 시작에서 3칸 이상 떨어진 곳, 보물은 막다른 곳.
    static Dictionary<Vector2Int, bool[]> GenerateLayout(int count, out Vector2Int start, out Vector2Int boss, out Vector2Int treasure)
    {
        for (int attempt = 0; ; attempt++)
        {
            var map = new Dictionary<Vector2Int, bool[]>();
            start = new Vector2Int(Random.Range(0, GridSize), Random.Range(0, GridSize));
            map[start] = new bool[4];
            var cells = new List<Vector2Int> { start };

            int guard = 0;
            while (map.Count < count && guard++ < 1000)
            {
                var from = cells[Random.Range(0, cells.Count)];
                int d = Random.Range(0, 4);
                var to = from + RoomController.DirOffset[d];
                if (!InGrid(to) || map.ContainsKey(to)) continue;
                map[to] = new bool[4];
                Link(map, from, d);
                cells.Add(to);
            }

            // 이웃끼리 25% 확률로 추가 연결 (길이 순환하도록)
            foreach (var c in cells)
                for (int d = 0; d < 2; d++)
                {
                    var n = c + RoomController.DirOffset[d];
                    if (map.ContainsKey(n) && !map[c][d] && Random.value < 0.25f) Link(map, c, d);
                }

            var dist = new Dictionary<Vector2Int, int> { [start] = 0 };
            var q = new Queue<Vector2Int>();
            q.Enqueue(start);
            while (q.Count > 0)
            {
                var c = q.Dequeue();
                for (int d = 0; d < 4; d++)
                {
                    if (!map[c][d]) continue;
                    var n = c + RoomController.DirOffset[d];
                    if (dist.ContainsKey(n)) continue;
                    dist[n] = dist[c] + 1;
                    q.Enqueue(n);
                }
            }
            int maxDist = 0;
            foreach (var v in dist.Values) maxDist = Mathf.Max(maxDist, v);
            if (maxDist < BossMinDistance && attempt < 30) continue;
            var far = new List<Vector2Int>();
            foreach (var kv in dist) if (kv.Value >= Mathf.Min(BossMinDistance, maxDist)) far.Add(kv.Key);
            boss = far[Random.Range(0, far.Count)];

            treasure = new Vector2Int(-99, -99);
            var candidates = new List<Vector2Int>();
            foreach (var c in cells)
            {
                if (c == start || c == boss) continue;
                int links = 0;
                foreach (var l in map[c]) if (l) links++;
                if (links == 1) candidates.Add(c);
            }
            if (candidates.Count == 0)
                foreach (var c in cells) if (c != start && c != boss) candidates.Add(c);
            if (candidates.Count > 0) treasure = candidates[Random.Range(0, candidates.Count)];
            return map;
        }
    }

    static bool InGrid(Vector2Int c) => c.x >= 0 && c.y >= 0 && c.x < GridSize && c.y < GridSize;

    static void Link(Dictionary<Vector2Int, bool[]> map, Vector2Int c, int d)
    {
        map[c][d] = true;
        map[c + RoomController.DirOffset[d]][(d + 2) % 4] = true;
    }

    // ───────── 파밍 요소 ─────────
    void PlaceProps(RoomController room)
    {
        var used = new List<Vector3> { room.Center };   // 가운데(도착 지점)는 비워 둔다
        int n = room.type switch
        {
            RoomType.Start => 1,
            RoomType.Treasure => 2,
            RoomType.Boss => 0,
            _ => Random.Range(2, 5),
        };
        if (room.type == RoomType.Treasure)
        {
            var pos = room.Center + Vector3.forward * 2.5f;
            used.Add(pos);
            MakeChest(pos, true);
        }
        for (int i = 0; i < n; i++)
        {
            if (!FreeSpot(room, used, out var pos)) break;
            used.Add(pos);
            MakeRandomProp(pos, room.type == RoomType.Start);
        }
    }

    void PlacePathProp(Rect r)
    {
        // 통로 가운데 줄은 비우고 한쪽 벽에 붙여 놓는다
        bool alongX = r.width > r.height;
        float t = Random.Range(0.3f, 0.7f);
        float side = (Random.value < 0.5f ? -1 : 1) * (PathWidth / 2 - 1.1f);
        var pos = alongX
            ? new Vector3(Mathf.Lerp(r.xMin, r.xMax, t), 0, r.center.y + side)
            : new Vector3(r.center.x + side, 0, Mathf.Lerp(r.yMin, r.yMax, t));
        if (Random.value < 0.5f) MakeHerb(pos); else MakeCorpse(pos);
    }

    static bool FreeSpot(RoomController room, List<Vector3> used, out Vector3 pos)
    {
        for (int t = 0; t < 30; t++)
        {
            pos = room.RandomPoint(2.5f);
            bool ok = true;
            foreach (var u in used) if ((u - pos).sqrMagnitude < 3f * 3f) { ok = false; break; }
            if (ok) return true;
        }
        pos = default;
        return false;
    }

    void MakeRandomProp(Vector3 pos, bool safe)
    {
        float v = Random.value;
        if (safe || v < 0.35f) MakeHerb(pos);
        else if (v < 0.6f) MakeCarcass(pos);
        else if (v < 0.82f) MakeCorpse(pos);
        else MakeChest(pos, false);
    }

    GameObject Part(Transform parent, PrimitiveType shape, Vector3 localPos, Vector3 scale, Color color, Vector3 euler = default)
    {
        var go = GameObject.CreatePrimitive(shape);
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.GetComponent<Renderer>().material.color = color;
        return go;
    }

    Transform PropRoot(string name, Vector3 pos, string id, string prompt, float radius = 1.8f)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0, Random.Range(0, 360f), 0);
        var it = go.AddComponent<Interactable>();
        it.id = id; it.prompt = prompt; it.radius = radius; it.labelHeight = 1.3f;
        return go.transform;
    }

    GameObject MakeChest(Vector3 pos, bool golden)
    {
        var t = PropRoot(golden ? "Chest_Gold" : "Chest", pos, "chest", "상자를 연다");
        t.rotation = Quaternion.Euler(0, Random.Range(0, 4) * 90f, 0);
        var wood = new Color(0.45f, 0.3f, 0.15f);
        var trim = golden ? new Color(1f, 0.8f, 0.25f) : new Color(0.55f, 0.55f, 0.6f);
        var body = Part(t, PrimitiveType.Cube, new Vector3(0, 0.3f, 0), new Vector3(1.1f, 0.6f, 0.75f), wood);
        body.AddComponent<BoxCollider>();
        Part(t, PrimitiveType.Cube, new Vector3(0, 0.3f, 0.38f), new Vector3(0.2f, 0.25f, 0.04f), trim);
        // 뚜껑: 뒤쪽 모서리를 축으로 열린다
        var lid = new GameObject("Lid").transform;
        lid.SetParent(t, false);
        lid.localPosition = new Vector3(0, 0.6f, -0.375f);
        Part(lid, PrimitiveType.Cube, new Vector3(0, 0.1f, 0.375f), new Vector3(1.15f, 0.2f, 0.78f), golden ? trim : wood * 1.15f);
        t.gameObject.name = golden ? "Chest_Gold" : "Chest";
        return t.gameObject;
    }

    void MakeCorpse(Vector3 pos)
    {
        // 쓰러진 모험가: 누운 몸통 + 머리 + 떨어진 가방
        var t = PropRoot("Corpse", pos, "corpse", "쓰러진 모험가의 소지품을 뒤진다");
        var cloth = new Color(0.35f, 0.33f, 0.4f);
        Part(t, PrimitiveType.Capsule, new Vector3(0, 0.25f, 0), new Vector3(0.5f, 0.6f, 0.4f), cloth, new Vector3(90, 0, 0));
        Part(t, PrimitiveType.Sphere, new Vector3(0, 0.22f, 0.75f), Vector3.one * 0.35f, new Color(0.75f, 0.7f, 0.62f));
        Part(t, PrimitiveType.Cube, new Vector3(0.6f, 0.15f, -0.2f), new Vector3(0.4f, 0.3f, 0.3f), new Color(0.5f, 0.35f, 0.2f), new Vector3(0, 25, 0));
        Part(t, PrimitiveType.Cube, new Vector3(-0.55f, 0.04f, 0.3f), new Vector3(0.08f, 0.04f, 0.9f), new Color(0.7f, 0.72f, 0.78f), new Vector3(0, -30, 0)); // 떨어진 검
    }

    static readonly string[] CarcassKinds = { "slime", "bat", "wolf", "goblin" };

    void MakeCarcass(Vector3 pos)
    {
        string kind = CarcassKinds[Random.Range(0, CarcassKinds.Length)];
        var def = Enemy.Defs[kind];
        var t = PropRoot("Carcass_" + kind, pos, "carcass", $"{def.name} 사체에서 쓸 만한 걸 챙긴다");
        t.gameObject.GetComponent<Interactable>().verb = "해체하기";
        var col = Color.Lerp(def.color, new Color(0.25f, 0.22f, 0.2f), 0.45f);
        Part(t, def.shape == PrimitiveType.Sphere ? PrimitiveType.Sphere : PrimitiveType.Capsule,
            new Vector3(0, 0.2f, 0), new Vector3(0.9f, 0.35f, 0.7f) * def.scale * 1.2f, col, def.shape == PrimitiveType.Capsule ? new Vector3(0, 0, 90) : Vector3.zero);
        Part(t, PrimitiveType.Cylinder, new Vector3(0.2f, 0.01f, 0.1f), new Vector3(1.4f, 0.01f, 1.1f), new Color(0.3f, 0.08f, 0.08f)); // 얼룩
        var label = t.gameObject.AddComponent<WorldLabel>();
        label.text = def.name + " 사체"; label.height = 0.9f; label.fontSize = 18; label.color = new Color(0.85f, 0.8f, 0.75f);
        carcassKind[t.gameObject] = kind;
    }

    readonly Dictionary<GameObject, string> carcassKind = new Dictionary<GameObject, string>();

    void MakeHerb(Vector3 pos)
    {
        var t = PropRoot("Herb", pos, "herb", "약초를 캔다", 1.5f);
        t.gameObject.GetComponent<Interactable>().verb = "채집하기";
        var leaf = new Color(0.3f, 0.7f, 0.3f);
        for (int i = 0; i < 4; i++)
        {
            float a = i * 90f + Random.Range(-20f, 20f);
            var dir = Quaternion.Euler(0, a, 0) * Vector3.forward * 0.12f;
            Part(t, PrimitiveType.Cube, dir + Vector3.up * 0.22f, new Vector3(0.1f, 0.45f, 0.18f), leaf, new Vector3(20, a, 0));
        }
        Part(t, PrimitiveType.Sphere, new Vector3(0, 0.5f, 0), Vector3.one * 0.16f, new Color(0.95f, 0.85f, 0.3f));
    }

    static List<ItemDef> CommonLoot => ItemDatabase.All.FindAll(d => d.category == ItemCategory.Loot && !ItemDatabase.IsKeyItem(d) && d.id != "rusty_nail" && d.id != "golem_core");

    // ───────── 구역 이벤트 ─────────
    public List<(string id, Vector3 pos, float mult)> PickEnemies(RoomController room)
    {
        if (branchNodes.TryGetValue(room, out var branch)) return BranchEnemies(room, branch);
        var list = new List<(string, Vector3, float)>();
        if (room.type == RoomType.Boss)
        {
            list.Add(("golem", room.Center + Vector3.forward * 2f, 1f));
            return list;
        }
        var pool = new[] { "slime", "bat" };
        var player = PlayerStats.Instance.transform.position;
        int count = Random.Range(3, 6);
        for (int i = 0; i < count; i++)
        {
            Vector3 p = room.RandomPoint(2.5f);
            for (int t = 0; t < 20 && (p - player).sqrMagnitude < 6f * 6f; t++) p = room.RandomPoint(2.5f);
            list.Add((pool[Random.Range(0, pool.Length)], p, 1f));
        }
        return list;
    }

    public void OnRoomActivated(RoomController room)
    {
        if (branchNodes.ContainsKey(room)) { OnBranchActivated(room); return; }
        switch (room.type)
        {
            case RoomType.Battle:
                StoryDirector.Instance.SetObjective("길이 막혔다! 마물을 모두 쓰러뜨리자");
                GameUI.Instance.Toast("마물이 나타났다!", new Color(1f, 0.6f, 0.4f));
                break;
            case RoomType.Treasure: StoryDirector.Instance.SetObjective("보물 상자를 열어보자"); break;
            case RoomType.Boss:
                StoryDirector.Instance.SetObjective("보스 골렘을 쓰러뜨리자!");
                GameUI.Instance.Toast("보스 출현!", new Color(1f, 0.45f, 0.2f));
                break;
        }
    }

    public void OnRoomCleared(RoomController room)
    {
        MapChanged?.Invoke();
        if (branchNodes.ContainsKey(room)) { OnBranchCleared(room); return; }
        switch (room.type)
        {
            case RoomType.Battle:
                GameUI.Instance.Toast("구역을 정리했다! 길이 열렸다", new Color(0.7f, 1f, 0.7f));
                StoryDirector.Instance.SetObjective("주변을 뒤져 전리품을 챙기고 나아가자");
                if (!tutorialShown)
                {
                    tutorialShown = true;
                    GameUI.Instance.ShowTutorial("던전 안내",
                        "• 전투 구역에 들어서면 길이 막히고, 마물을 모두 쓰러뜨리면 다시 열립니다.\n\n" +
                        "• 곳곳의 <color=#ffd34d>모험가 시체, 마물 사체, 상자, 약초</color>에 다가가 [F]로 전리품을 챙기세요.\n\n" +
                        "• <color=#d08cff>[M]</color> 지도\n   <color=#e64444>빨간 칸</color> 보스   <color=#73b380>초록 칸</color> 클리어한 구역   흰 점 현재 위치\n" +
                        "   클리어한 구역을 <color=#d08cff>더블클릭</color>하면 바로 순간이동합니다.\n\n" +
                        "• 보스 골렘을 쓰러뜨리면 갈 길을 고르는 분기문이 나타납니다.");
                }
                break;
            case RoomType.Boss:
                StartBranches(room);   // 골렘은 중간 보스: 분기 길로 이어진다
                break;
        }
    }

    // StoryDirector가 마을 쪽 id가 아닌 상호작용을 넘겨준다
    public void Interact(Interactable it)
    {
        var at = it.transform.position;
        switch (it.id)
        {
            case "chest":
            {
                it.enabled = false;
                var lid = it.transform.Find("Lid");
                if (lid) lid.localRotation = Quaternion.Euler(-70, 0, 0);
                if (chestPresets.TryGetValue(it.gameObject, out var preset))
                {
                    // 분기문에서 미리 보여 준 보상 그대로
                    foreach (var d in preset) ItemPickup.Spawn(d, at);
                    chestPresets.Remove(it.gameObject);
                    break;
                }
                bool golden = it.name == "Chest_Gold";
                var loot = CommonLoot;
                for (int i = 0; i < (golden ? 4 : 2); i++) ItemPickup.Spawn(loot[Random.Range(0, loot.Count)], at);
                if (golden || Random.value < 0.4f) ItemPickup.Spawn(ItemDatabase.Get("gold_pouch"), at);
                break;
            }
            case "corpse":
            case "carcass":
            {
                if (Gathering) break;
                bool corpse = it.id == "corpse";
                carcassKind.TryGetValue(it.gameObject, out var kind);
                string header = corpse ? "쓰러진 모험가" : Enemy.Defs[kind ?? "slime"].name + " 사체";
                // 이미 뒤진 곳은 바로 창을 연다 (남은 아이템만)
                if (lootContents.TryGetValue(it.gameObject, out var contents)) { OpenLoot(it, header, contents); break; }
                StartCoroutine(Gather(it, 1.5f, corpse ? "뒤지는 중..." : "해체하는 중...", () =>
                {
                    var c = corpse ? CorpseLoot() : CarcassLoot(kind);
                    lootContents[it.gameObject] = c;
                    OpenLoot(it, header, c);
                }));
                break;
            }
            case "herb":
            {
                if (Gathering) break;
                StartCoroutine(Gather(it, 1f, "채집 중...", () =>
                {
                    int n = Random.Range(1, 3);
                    for (int i = 0; i < n; i++) ItemPickup.Spawn(ItemDatabase.Get("herb"), at);
                    Destroy(it.gameObject);
                }));
                break;
            }
            case "branch_door":
                ChooseBranch(it);
                break;
            case "portal_home":
                StartCoroutine(Exit("던전에서 무사히 돌아왔다.", "전리품을 유물에 넣어 장비를 만들고, 다시 던전에 도전하자"));
                break;
        }
    }

    // ───────── 파밍: 채집 게이지 / 전리품 창 ─────────
    public bool Gathering { get; private set; }
    readonly Dictionary<GameObject, List<ItemDef>> lootContents = new Dictionary<GameObject, List<ItemDef>>();

    List<ItemDef> CorpseLoot()
    {
        var loot = CommonLoot;
        var list = new List<ItemDef>();
        int n = Random.Range(1, 3);
        for (int i = 0; i < n; i++) list.Add(loot[Random.Range(0, loot.Count)]);
        if (Random.value < 0.5f) list.Add(ItemDatabase.Get("gold_pouch"));
        if (Random.value < 0.3f) list.Add(ItemDatabase.Get("rusty_nail"));
        return list;
    }

    List<ItemDef> CarcassLoot(string kind)
    {
        var def = Enemy.Defs[kind ?? "slime"];
        var list = new List<ItemDef>();
        foreach (var (item, chance) in def.drops)
            if (Random.value < Mathf.Max(chance, 0.5f)) list.Add(ItemDatabase.Get(item));
        if (list.Count == 0) list.Add(ItemDatabase.Get(def.drops[0].item));
        return list;
    }

    void OpenLoot(Interactable it, string header, List<ItemDef> contents)
    {
        LootWindow.Instance.Open(header, contents, () =>
        {
            // 다 가져가면 빈 시체/사체로 남는다
            if (!it) return;
            it.enabled = false;
            Dim(it.transform);
            var label = it.GetComponent<WorldLabel>();
            if (label) label.text = "";
        });
    }

    // 제자리에서 duration초 동안 작업. 움직이거나 멀어지면 취소. 게이지는 대상 머리 위에 표시.
    IEnumerator Gather(Interactable it, float duration, string text, Action done)
    {
        Gathering = true;
        var player = PlayerStats.Instance.transform;
        var canvas = GameUI.Instance.CanvasRt;
        var gauge = UIKit.MakeRect("GatherGauge", canvas, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120, 16));
        UIKit.Img(gauge, new Color(0, 0, 0, 0.8f), false);
        var fill = UIKit.MakeRect("Fill", gauge, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(3, 0), new Vector2(0, 10));
        UIKit.Img(fill, new Color(0.55f, 0.9f, 0.4f), false);
        UIKit.Txt(gauge, text, 16, TextAnchor.LowerCenter, Color.white, new Vector2(0.5f, 1), new Vector2(0.5f, 0), new Vector2(0, 2), new Vector2(200, 22));
        var cam = Camera.main;

        bool ok = true;
        for (float t = 0; t < duration; t += Time.deltaTime)
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            bool moved = kb != null && (kb.wKey.isPressed || kb.aKey.isPressed || kb.sKey.isPressed || kb.dKey.isPressed);
            if (!it || !InDungeon || PlayerStats.Instance.Dead || moved ||
                Vector3.Distance(player.position, it.transform.position) > it.radius + 0.5f) { ok = false; break; }

            var screen = cam.WorldToScreenPoint(it.transform.position + Vector3.up * 1.3f);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, screen, null, out var local);
            gauge.anchoredPosition = local;
            fill.sizeDelta = new Vector2(114f * Mathf.Clamp01(t / duration), 10);
            yield return null;
        }
        Destroy(gauge.gameObject);
        Gathering = false;
        if (ok) done();
    }

    static void Dim(Transform t)
    {
        foreach (var r in t.GetComponentsInChildren<Renderer>()) r.material.color *= 0.55f;
    }

    // ───────── 지도 순간이동 ─────────
    public void TeleportTo(Vector2Int cell)
    {
        if (!InDungeon || transitioning) return;
        if (InBranch)
        {
            GameUI.Instance.Toast("분기 길에서는 되돌아갈 수 없다", new Color(1f, 0.5f, 0.5f));
            return;
        }
        if (!Rooms.TryGetValue(cell, out var room) || !room.cleared) return;
        if (InBattle)
        {
            GameUI.Instance.Toast("전투 중에는 순간이동할 수 없다", new Color(1f, 0.5f, 0.5f));
            return;
        }
        StartCoroutine(TeleportRoutine(room));
    }

    IEnumerator TeleportRoutine(RoomController room)
    {
        transitioning = true;
        StoryDirector.Instance.Lock(true);
        yield return GameUI.Instance.Fade(1f, 0.2f);
        Teleport(room.Center + Vector3.up * 0.05f, Quaternion.LookRotation(Vector3.forward));
        Current = room;
        MapChanged?.Invoke();
        yield return GameUI.Instance.Fade(0f, 0.2f);
        StoryDirector.Instance.Lock(false);
        transitioning = false;
    }

    public void Teleport(Vector3 pos, Quaternion rot)
    {
        var player = PlayerStats.Instance.transform;
        var cc = player.GetComponent<CharacterController>();
        cc.enabled = false;
        player.SetPositionAndRotation(pos, rot);
        cc.enabled = true;
        FindAnyObjectByType<TopDownCamera>()?.Snap();
    }

    void SpawnPortal(Vector3 pos, string id, string title, string prompt, Color color)
    {
        var portal = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(portal.GetComponent<Collider>());
        portal.name = id;
        portal.transform.SetParent(root, true);
        portal.transform.position = pos + Vector3.up * 0.05f;
        portal.transform.localScale = new Vector3(2.2f, 0.05f, 2.2f);
        var mat = portal.GetComponent<Renderer>().material;
        mat.color = color;
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", color * 2f);
        var light = new GameObject("PortalLight").AddComponent<Light>();
        light.transform.SetParent(portal.transform, false);
        light.transform.localPosition = Vector3.up * 20f;
        light.type = LightType.Point; light.color = color; light.range = 6; light.intensity = 4;
        var it = portal.AddComponent<Interactable>();
        it.id = id; it.prompt = prompt; it.radius = 2f;
        var label = portal.AddComponent<WorldLabel>();
        label.text = title; label.height = 1.5f; label.color = Color.Lerp(color, Color.white, 0.4f);
    }
}
