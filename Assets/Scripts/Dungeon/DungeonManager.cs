using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

// 던전 10층. 각 층은 5x5 격자에 방을 무작위로 배치한다.
// 시작 위치는 무작위, 보스방은 시작에서 가장 먼 방(미니맵에 처음부터 표시).
// 방을 클리어하면 연결된 상하좌우 문이 열리고, 문 밖으로 나가면 옆 방으로 이동한다.
// (마을 씬 안, 멀리 떨어진 곳에 생성 → 순간이동)
public class DungeonManager : MonoBehaviour
{
    public static DungeonManager Instance { get; private set; }

    public const int MaxFloor = 10;
    public const int GridSize = 5;
    const float RoomSpacing = 40f;

    [Header("Room Prefabs")]
    public RoomController startRoom;
    public RoomController[] battleRooms;
    public RoomController treasureRoom;
    public RoomController bossRoom;
    public Material sealedDoorMaterial;

    [Header("Places")]
    public Vector3 origin = new Vector3(0, 0, 300);
    public Transform villageReturnPoint;

    public bool InDungeon { get; private set; }
    public int Floor { get; private set; } = 1;
    public int UnlockedFloor { get; private set; } = 1;  // 입장 가능한 가장 깊은 층
    public int ClearedFloor { get; private set; }         // 보스를 잡은 가장 깊은 층
    public bool Conquered { get; private set; }

    // 미니맵용 상태
    public readonly Dictionary<Vector2Int, RoomController> Rooms = new Dictionary<Vector2Int, RoomController>();
    public readonly HashSet<Vector2Int> Discovered = new HashSet<Vector2Int>();
    public readonly HashSet<Vector2Int> Visited = new HashSet<Vector2Int>();
    public RoomController Current { get; private set; }
    public RoomController Boss { get; private set; }
    public event Action MapChanged;

    Transform root;
    bool transitioning;
    public bool Transitioning => transitioning;

    void Awake() => Instance = this;

    void Start() => PlayerStats.Instance.Died += () => { if (InDungeon) StartCoroutine(DeathSequence()); };

    // ───────── 입장 / 퇴장 ─────────
    public IEnumerator Enter(int floor = 0)
    {
        if (transitioning) yield break;
        transitioning = true;
        StoryDirector.Instance.Lock(true);
        yield return GameUI.Instance.Fade(1f);

        Floor = floor > 0 ? Mathf.Clamp(floor, 1, UnlockedFloor) : UnlockedFloor;
        BuildFloor();
        PlayerStats.Instance.HealFull();
        InDungeon = true;

        yield return GameUI.Instance.Fade(0f);
        GameUI.Instance.Toast($"던전 {Floor}층", new Color(1f, 0.55f, 0.45f));
        StoryDirector.Instance.Lock(false);
        transitioning = false;
    }

    IEnumerator NextFloor()
    {
        if (transitioning) yield break;
        transitioning = true;
        StoryDirector.Instance.Lock(true);
        yield return GameUI.Instance.Fade(1f);

        Floor = Mathf.Min(Floor + 1, MaxFloor);
        BuildFloor();

        yield return GameUI.Instance.Fade(0f);
        GameUI.Instance.Toast($"던전 {Floor}층", new Color(1f, 0.55f, 0.45f));
        StoryDirector.Instance.Lock(false);
        transitioning = false;
    }

    IEnumerator Exit(string message, string objective)
    {
        if (transitioning) yield break;
        transitioning = true;
        StoryDirector.Instance.Lock(true);
        yield return GameUI.Instance.Fade(1f);

        ClearFloor();
        Teleport(villageReturnPoint.position, villageReturnPoint.rotation);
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
        yield return Exit("정신을 차려보니 마을이다.", $"체력을 회복했다. 다시 던전 {UnlockedFloor}층에 도전하자");
    }

    // ───────── 층 생성 ─────────
    void ClearFloor()
    {
        foreach (var e in Enemy.All.ToArray()) Destroy(e.gameObject);
        foreach (var p in FindObjectsByType<ItemPickup>()) Destroy(p.gameObject);
        if (root) Destroy(root.gameObject);
        Rooms.Clear(); Discovered.Clear(); Visited.Clear();
        Current = null; Boss = null;
    }

    void BuildFloor()
    {
        ClearFloor();
        root = new GameObject($"Dungeon_F{Floor}").transform;
        root.position = origin;

        var layout = GenerateLayout(Mathf.Clamp(6 + Floor / 2, 6, 11), out var start, out var boss, out var treasure);

        foreach (var kv in layout)
        {
            var cell = kv.Key;
            RoomController prefab =
                cell == start ? startRoom :
                cell == boss ? bossRoom :
                cell == treasure ? treasureRoom :
                battleRooms[Random.Range(0, battleRooms.Length)];
            var room = Instantiate(prefab, root);
            room.transform.localPosition = new Vector3(cell.x * RoomSpacing, 0, cell.y * RoomSpacing);
            room.name = $"Room_{cell.x}_{cell.y}_{prefab.name}";
            room.gridPos = cell;
            room.SetupLinks(kv.Value, sealedDoorMaterial);
            Rooms[cell] = room;
        }

        Boss = Rooms[boss];
        Discovered.Add(boss);
        EnterRoom(Rooms[start], -1);
        StoryDirector.Instance.SetObjective($"던전 {Floor}층 — 길을 골라 보스방(미니맵 빨간 칸)으로");
    }

    // 무작위 트리 + 약간의 순환. 보스는 시작에서 가장 먼 방(최소 3칸), 보물은 막다른 방.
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

            // 이웃끼리 25% 확률로 추가 연결 (선택지를 늘림)
            foreach (var c in cells)
                for (int d = 0; d < 2; d++)
                {
                    var n = c + RoomController.DirOffset[d];
                    if (map.ContainsKey(n) && !map[c][d] && Random.value < 0.25f) Link(map, c, d);
                }

            // BFS로 가장 먼 방 = 보스
            var dist = new Dictionary<Vector2Int, int> { [start] = 0 };
            var q = new Queue<Vector2Int>();
            q.Enqueue(start);
            boss = start;
            while (q.Count > 0)
            {
                var c = q.Dequeue();
                if (dist[c] > dist[boss]) boss = c;
                for (int d = 0; d < 4; d++)
                {
                    if (!map[c][d]) continue;
                    var n = c + RoomController.DirOffset[d];
                    if (dist.ContainsKey(n)) continue;
                    dist[n] = dist[c] + 1;
                    q.Enqueue(n);
                }
            }
            if (dist[boss] < 3 && attempt < 30) continue;

            // 보물방: 시작/보스가 아닌 막다른 방 (없으면 아무 방)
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

    // ───────── 방 이동 ─────────
    public void Travel(RoomController from, int dir)
    {
        if (transitioning) return;
        if (!Rooms.TryGetValue(from.gridPos + RoomController.DirOffset[dir], out var next)) return;
        StartCoroutine(TravelRoutine(next, (dir + 2) % 4));
    }

    IEnumerator TravelRoutine(RoomController next, int fromDir)
    {
        transitioning = true;
        StoryDirector.Instance.Lock(true);
        yield return GameUI.Instance.Fade(1f, 0.15f);
        foreach (var p in FindObjectsByType<ItemPickup>()) Destroy(p.gameObject); // 이전 방에 남은 전리품은 자동으로 회수
        EnterRoom(next, fromDir);
        yield return GameUI.Instance.Fade(0f, 0.15f);
        StoryDirector.Instance.Lock(false);
        transitioning = false;
    }

    void EnterRoom(RoomController room, int fromDir)
    {
        var face = fromDir < 0 ? Vector3.forward : -new Vector3(RoomController.DirOffset[fromDir].x, 0, RoomController.DirOffset[fromDir].y);
        var pos = fromDir < 0 ? room.transform.TransformPoint(new Vector3(0, 0.05f, RoomController.Size / 2)) : room.ArrivalPoint(fromDir);
        Teleport(pos, Quaternion.LookRotation(face));
        Current = room;
        Discovered.Add(room.gridPos);
        Visited.Add(room.gridPos);
        MapChanged?.Invoke();
    }

    void Teleport(Vector3 pos, Quaternion rot)
    {
        var player = PlayerStats.Instance.transform;
        var cc = player.GetComponent<CharacterController>();
        cc.enabled = false;
        player.SetPositionAndRotation(pos, rot);
        cc.enabled = true;
        FindAnyObjectByType<TopDownCamera>()?.Snap();
    }

    // ───────── 방 이벤트 ─────────
    public List<(string id, Vector3 pos, float mult)> PickEnemies(RoomController room)
    {
        var list = new List<(string, Vector3, float)>();
        if (room.type == RoomType.Boss)
        {
            list.Add(("golem", room.enemySpawns[0].position, 1f + 0.3f * (Floor - 1)));
            return list;
        }
        var pool = new List<string> { "slime", "bat" };
        if (Floor >= 2) pool.Add("wolf");
        if (Floor >= 4) pool.Add("goblin");
        float mult = 1f + 0.22f * (Floor - 1);

        var spawns = new List<Transform>(room.enemySpawns);
        int max = Floor == 1 ? 3 : spawns.Count;
        while (spawns.Count > max) spawns.RemoveAt(Random.Range(0, spawns.Count));
        foreach (var sp in spawns)
            list.Add((pool[Random.Range(0, pool.Count)], sp.position, mult));
        return list;
    }

    public void OnRoomActivated(RoomController room)
    {
        switch (room.type)
        {
            case RoomType.Battle: StoryDirector.Instance.SetObjective("방 안의 마물을 모두 쓰러뜨리자"); break;
            case RoomType.Treasure: StoryDirector.Instance.SetObjective("보물 상자를 열어보자"); break;
            case RoomType.Boss:
                StoryDirector.Instance.SetObjective($"{Floor}층 보스 골렘을 쓰러뜨리자!");
                GameUI.Instance.Toast("보스 출현!", new Color(1f, 0.45f, 0.2f));
                break;
        }
    }

    public void OnRoomCleared(RoomController room)
    {
        for (int d = 0; d < 4; d++)
            if (room.links[d]) Discovered.Add(room.gridPos + RoomController.DirOffset[d]);
        MapChanged?.Invoke();

        switch (room.type)
        {
            case RoomType.Start:
                break;
            case RoomType.Battle:
                GameUI.Instance.Toast("방을 정리했다! 길이 열렸다", new Color(0.7f, 1f, 0.7f));
                StoryDirector.Instance.SetObjective("열린 길 중 하나를 골라 나아가자");
                break;
            case RoomType.Boss:
                ClearedFloor = Mathf.Max(ClearedFloor, Floor);
                UnlockedFloor = Mathf.Max(UnlockedFloor, Mathf.Min(Floor + 1, MaxFloor));
                var at = room.transform;
                if (Floor < MaxFloor)
                {
                    SpawnPortal(at.TransformPoint(new Vector3(-3, 0, 12)), "portal_next", $"{Floor + 1}층으로", "다음 층으로 내려간다", new Color(1f, 0.5f, 0.3f));
                    SpawnPortal(at.TransformPoint(new Vector3(3, 0, 12)), "portal_home", "귀환 포털", "마을로 돌아간다", new Color(0.4f, 0.8f, 1f));
                    GameUI.Instance.Toast($"던전 {Floor}층 클리어!", new Color(1f, 0.85f, 0.3f));
                    StoryDirector.Instance.SetObjective("더 내려갈까, 마을로 돌아갈까?");
                }
                else
                {
                    Conquered = true;
                    SpawnPortal(at.TransformPoint(new Vector3(0, 0, 12)), "portal_home", "귀환 포털", "마을로 돌아간다", new Color(0.4f, 0.8f, 1f));
                    GameUI.Instance.Toast("던전 정복!", new Color(1f, 0.85f, 0.3f));
                    StoryDirector.Instance.SetObjective("던전을 정복했다! 마을로 돌아가자");
                }
                break;
        }
    }

    // StoryDirector가 마을 쪽 id가 아닌 상호작용을 넘겨준다
    public void Interact(Interactable it)
    {
        switch (it.id)
        {
            case "chest":
                it.enabled = false;
                var lid = it.transform.Find("Lid");
                if (lid) lid.localRotation = Quaternion.Euler(-70, 0, 0);
                var loot = ItemDatabase.All.FindAll(d => d.category == ItemCategory.Loot && d.id != "rusty_nail");
                for (int i = 0; i < 3 + Floor / 3; i++)
                    ItemPickup.Spawn(loot[Random.Range(0, loot.Count)], it.transform.position);
                ItemPickup.Spawn(ItemDatabase.Get("gold_pouch"), it.transform.position);
                StoryDirector.Instance.SetObjective("열린 길 중 하나를 골라 나아가자");
                break;
            case "portal_next":
                StartCoroutine(NextFloor());
                break;
            case "portal_home":
                StartCoroutine(Exit($"던전 {Floor}층에서 무사히 돌아왔다.",
                    Conquered ? "던전을 정복했다!" : $"전리품을 유물에 넣어 장비를 만들고, 던전 {UnlockedFloor}층에 도전하자"));
                break;
        }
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
