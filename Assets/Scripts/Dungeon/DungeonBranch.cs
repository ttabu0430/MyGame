using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

// 골렘(중간 보스)을 쓰러뜨린 뒤의 분기 길.
// 방을 끝낼 때마다 분기문 2~3개가 나타나고, 문 위에 어떤 방인지와 보상이 미리 보인다.
// 하나를 고르면 나머지 문은 사라지고 되돌아갈 수 없다.
// 분기를 BranchSteps번 지나면 마지막 분기점에서 최종 보스가 나온다.
public partial class DungeonManager
{
    public enum BranchKind { Battle, Elite, Treasure, Rest, FinalBoss }

    class BranchNode
    {
        public BranchKind kind;
        public int step;                                  // 몇 번째 분기 방인지 (0부터)
        public readonly List<ItemDef> reward = new List<ItemDef>();
    }

    // ── 숫자 조정 ──
    const int BranchSteps = 4;                                        // 최종 보스 전까지 고르는 횟수
    static readonly Vector3 BranchOffset = new Vector3(-220, 0, 0);   // 분기 방을 만드는 곳 (던전 원점 기준)
    const float BranchRoomHalf = 11f;
    const float BossRoomHalf = 13f;
    const float DoorSpacing = 8f;

    public bool InBranch { get; private set; }
    public int BranchStep { get; private set; }   // 지금까지 들어간 분기 방 수
    public string BranchStatus => $"분기 길 {Mathf.Min(BranchStep, BranchSteps)}/{BranchSteps} — 지나온 길로는 돌아갈 수 없다";

    Transform branchRoot;      // 지금 있는 분기 방 (다음 방으로 가면 통째로 지운다)
    bool branchTutorialShown;
    readonly Dictionary<RoomController, BranchNode> branchNodes = new Dictionary<RoomController, BranchNode>();
    readonly Dictionary<GameObject, BranchNode> branchDoors = new Dictionary<GameObject, BranchNode>();
    readonly Dictionary<GameObject, List<ItemDef>> chestPresets = new Dictionary<GameObject, List<ItemDef>>();

    static string KindName(BranchKind k) => k switch
    {
        BranchKind.Battle => "전투",
        BranchKind.Elite => "정예 전투",
        BranchKind.Treasure => "보물방",
        BranchKind.Rest => "휴식처",
        _ => "최종 보스",
    };

    static Color KindColor(BranchKind k) => k switch
    {
        BranchKind.Battle => new Color(0.95f, 0.6f, 0.3f),
        BranchKind.Elite => new Color(0.9f, 0.25f, 0.25f),
        BranchKind.Treasure => new Color(1f, 0.8f, 0.25f),
        BranchKind.Rest => new Color(0.4f, 0.9f, 0.55f),
        _ => new Color(0.7f, 0.3f, 0.95f),
    };

    void ClearBranch()
    {
        InBranch = false;
        BranchStep = 0;
        branchRoot = null;   // root 아래에 있으므로 root와 함께 지워진다
        branchNodes.Clear(); branchDoors.Clear(); chestPresets.Clear();
    }

    // ───────── 골렘 처치 → 첫 분기 ─────────
    void StartBranches(RoomController golemRoom)
    {
        InBranch = true;
        BranchStep = 0;
        GameUI.Instance.Toast("골렘을 쓰러뜨렸다! 분기문이 열렸다", new Color(1f, 0.85f, 0.3f));
        SpawnDoors(golemRoom, root);
        StoryDirector.Instance.SetObjective("문 위의 보상을 보고 갈 길을 고르자");
        if (branchTutorialShown) return;
        branchTutorialShown = true;
        GameUI.Instance.ShowTutorial("분기문",
            "• 문 위에 <color=#ffd34d>어떤 방인지와 보상</color>이 미리 표시됩니다.\n\n" +
            "• 문 하나를 고르면 <color=#e64444>나머지 길은 사라지고, 지나온 길로 돌아갈 수 없습니다.</color>\n\n" +
            $"• 분기를 {BranchSteps}번 지나면 마지막 분기점에서 <color=#c070ff>최종 보스</color>가 나타납니다.\n\n" +
            "• 분기 길에서는 지도 순간이동을 쓸 수 없습니다.");
    }

    // ───────── 선택지 ─────────
    List<BranchNode> RollOptions()
    {
        var list = new List<BranchNode>();
        if (BranchStep >= BranchSteps)
        {
            list.Add(new BranchNode { kind = BranchKind.FinalBoss, step = BranchStep });
            return list;
        }
        // 가중치: 전투 45 / 정예 25 / 보물 15 / 휴식 15. 한 분기점 안에서는 종류가 겹치지 않게
        var pool = new List<(BranchKind kind, float w)>
        {
            (BranchKind.Battle, 45), (BranchKind.Elite, 25), (BranchKind.Treasure, 15), (BranchKind.Rest, 15),
        };
        int n = Random.value < 0.5f ? 2 : 3;
        for (int i = 0; i < n; i++)
        {
            float total = 0;
            foreach (var p in pool) total += p.w;
            float r = Random.value * total;
            int pick = 0;
            for (; pick < pool.Count - 1; pick++) { r -= pool[pick].w; if (r <= 0) break; }
            var node = new BranchNode { kind = pool[pick].kind, step = BranchStep };
            RollReward(node);
            list.Add(node);
            pool.RemoveAt(pick);
        }
        return list;
    }

    static void RollReward(BranchNode n)
    {
        var loot = CommonLoot;
        void Add(int count) { for (int i = 0; i < count; i++) n.reward.Add(loot[Random.Range(0, loot.Count)]); }
        switch (n.kind)
        {
            case BranchKind.Battle:
                Add(3 + n.step / 2);
                if (Random.value < 0.3f) n.reward.Add(ItemDatabase.Get("gold_pouch"));
                break;
            case BranchKind.Elite:
                Add(4 + n.step / 2);
                n.reward.Add(ItemDatabase.Get("mana_shard"));
                if (Random.value < 0.5f) n.reward.Add(ItemDatabase.Get("golem_core"));
                n.reward.Add(ItemDatabase.Get("gold_pouch"));
                break;
            case BranchKind.Treasure:
                Add(2);
                n.reward.Add(ItemDatabase.Get("gold_pouch"));
                break;
        }
    }

    // 문 위에 띄울 보상 줄 (한 줄에 두 종류씩)
    static List<string> RewardLines(BranchNode n)
    {
        if (n.kind == BranchKind.Rest) return new List<string> { "체력 모두 회복" };
        if (n.kind == BranchKind.FinalBoss) return new List<string> { "보상: ???" };
        var order = new List<string>();
        var counts = new Dictionary<string, int>();
        foreach (var d in n.reward)
        {
            if (!counts.ContainsKey(d.name)) { counts[d.name] = 0; order.Add(d.name); }
            counts[d.name]++;
        }
        var lines = new List<string>();
        for (int i = 0; i < order.Count; i += 2)
        {
            string Entry(string name) => counts[name] > 1 ? $"{name} ×{counts[name]}" : name;
            lines.Add(i + 1 < order.Count ? $"{Entry(order[i])}, {Entry(order[i + 1])}" : Entry(order[i]));
        }
        return lines;
    }

    // ───────── 분기문 ─────────
    void SpawnDoors(RoomController room, Transform parent)
    {
        var options = RollOptions();
        for (int i = 0; i < options.Count; i++)
        {
            var pos = room.Center + new Vector3((i - (options.Count - 1) / 2f) * DoorSpacing, 0, room.half.y - 2.5f);
            var door = MakeDoor(pos, options[i]);
            door.transform.SetParent(parent, true);
            branchDoors[door] = options[i];
        }
    }

    GameObject MakeDoor(Vector3 pos, BranchNode node)
    {
        var go = new GameObject("BranchDoor_" + node.kind);
        go.transform.SetParent(root, false);
        go.transform.position = pos;
        var t = go.transform;
        var col = KindColor(node.kind);
        var stone = new Color(0.4f, 0.38f, 0.42f);
        Part(t, PrimitiveType.Cube, new Vector3(-1.4f, 1.6f, 0), new Vector3(0.45f, 3.2f, 0.45f), stone);
        Part(t, PrimitiveType.Cube, new Vector3(1.4f, 1.6f, 0), new Vector3(0.45f, 3.2f, 0.45f), stone);
        Part(t, PrimitiveType.Cube, new Vector3(0, 3.35f, 0), new Vector3(3.3f, 0.45f, 0.5f), stone);
        var glow = Part(t, PrimitiveType.Cube, new Vector3(0, 1.55f, 0), new Vector3(2.35f, 3.1f, 0.1f), col).GetComponent<Renderer>();
        glow.material.EnableKeyword("_EMISSION");
        glow.material.SetColor("_EmissionColor", col * 1.2f);

        var it = go.AddComponent<Interactable>();
        it.id = "branch_door"; it.verb = "들어가기"; it.radius = 2.2f; it.labelHeight = 1.2f;
        it.prompt = node.kind == BranchKind.FinalBoss ? "최종 보스에게 간다" : "이 길로 간다 (나머지 길은 사라진다)";

        var title = go.AddComponent<WorldLabel>();
        title.text = KindName(node.kind); title.height = 5.2f; title.color = Color.Lerp(col, Color.white, 0.3f); title.fontSize = 26; title.outline = true;
        var lines = RewardLines(node);
        for (int i = 0; i < lines.Count; i++)
        {
            var holder = new GameObject("RewardLabel");
            holder.transform.SetParent(t, false);
            var l = holder.AddComponent<WorldLabel>();
            l.text = lines[i]; l.height = 4.6f - i * 0.45f; l.fontSize = 17; l.color = new Color(1f, 0.93f, 0.75f);
        }
        return go;
    }

    void ChooseBranch(Interactable it)
    {
        if (transitioning || !branchDoors.TryGetValue(it.gameObject, out var node)) return;
        StartCoroutine(EnterBranchRoom(node));
    }

    IEnumerator EnterBranchRoom(BranchNode node)
    {
        transitioning = true;
        StoryDirector.Instance.Lock(true);
        yield return GameUI.Instance.Fade(1f);

        // 고르지 않은 문과 지나온 방은 사라진다 (되돌아갈 수 없음)
        foreach (var d in branchDoors.Keys) if (d) Destroy(d);
        branchDoors.Clear();
        branchNodes.Clear();
        chestPresets.Clear();
        if (branchRoot) Destroy(branchRoot.gameObject);
        if (LootWindow.Instance) LootWindow.Instance.Close();

        var room = BuildBranchRoom(node);
        if (node.kind != BranchKind.FinalBoss) BranchStep++;
        Teleport(room.Center + Vector3.back * (room.half.y - 3f) + Vector3.up * 0.05f, Quaternion.LookRotation(Vector3.forward));
        MapChanged?.Invoke();

        yield return GameUI.Instance.Fade(0f);
        GameUI.Instance.Toast(node.kind == BranchKind.FinalBoss ? "마지막 분기점" : $"분기 {BranchStep}/{BranchSteps} · {KindName(node.kind)}", KindColor(node.kind));
        StoryDirector.Instance.Lock(false);
        transitioning = false;
    }

    RoomController BuildBranchRoom(BranchNode node)
    {
        branchRoot = new GameObject($"Branch_{BranchStep}_{node.kind}").transform;
        branchRoot.SetParent(root, false);
        branchRoot.localPosition = BranchOffset;

        float h = node.kind == BranchKind.FinalBoss ? BossRoomHalf : BranchRoomHalf;
        var go = new GameObject("BranchRoom");
        go.transform.SetParent(branchRoot, false);
        var room = go.AddComponent<RoomController>();
        room.type = node.kind switch
        {
            BranchKind.FinalBoss => RoomType.Boss,
            BranchKind.Battle or BranchKind.Elite => RoomType.Battle,
            _ => RoomType.Treasure,
        };
        room.half = new Vector2(h, h);
        room.gridPos = new Vector2Int(-1, -1);
        room.links = new bool[4];
        branchNodes[room] = node;

        var c = room.Center;
        var floorCol = Color.Lerp(new Color(0.3f, 0.28f, 0.31f), KindColor(node.kind), 0.12f);
        Box("Floor", c + Vector3.down * 0.1f, new Vector3(h * 2 + 2, 0.2f, h * 2 + 2), null, floorCol, true).transform.SetParent(branchRoot, true);
        Wall(c + new Vector3(0, 0, h + 0.5f), new Vector3(h * 2 + 2, WallHeight, 1)).transform.SetParent(branchRoot, true);
        Wall(c + new Vector3(0, 0, -h - 0.5f), new Vector3(h * 2 + 2, WallHeight, 1)).transform.SetParent(branchRoot, true);
        Wall(c + new Vector3(h + 0.5f, 0, 0), new Vector3(1, WallHeight, h * 2 + 2)).transform.SetParent(branchRoot, true);
        Wall(c + new Vector3(-h - 0.5f, 0, 0), new Vector3(1, WallHeight, h * 2 + 2)).transform.SetParent(branchRoot, true);
        var bg = Box("Void", c + Vector3.down * 0.6f, new Vector3(120, 0.1f, 120), null, new Color(0.05f, 0.04f, 0.06f), false);
        bg.transform.SetParent(branchRoot, true);

        switch (node.kind)
        {
            case BranchKind.Treasure:
                PresetChest(c, true, node.reward);
                break;
            case BranchKind.Rest:
                // 샘물 (보기용)
                var fountain = Part(branchRoot, PrimitiveType.Cylinder, Vector3.zero, new Vector3(3.5f, 0.15f, 3.5f), new Color(0.35f, 0.7f, 1f)).GetComponent<Renderer>();
                fountain.transform.position = c + Vector3.up * 0.1f;
                fountain.material.EnableKeyword("_EMISSION");
                fountain.material.SetColor("_EmissionColor", new Color(0.2f, 0.5f, 1f));
                break;
            case BranchKind.FinalBoss:
                Box("BossMark", c + Vector3.up * 0.01f, new Vector3(6, 0.02f, 6), null, new Color(0.45f, 0.12f, 0.55f), false).transform.SetParent(branchRoot, true);
                break;
        }
        return room;
    }

    void PresetChest(Vector3 pos, bool golden, List<ItemDef> contents)
    {
        var chest = MakeChest(pos, golden);
        chest.transform.SetParent(branchRoot, true);
        chestPresets[chest] = contents;
    }

    // ───────── 분기 방 이벤트 (DungeonManager에서 넘겨받음) ─────────
    List<(string id, Vector3 pos, float mult)> BranchEnemies(RoomController room, BranchNode node)
    {
        var list = new List<(string, Vector3, float)>();
        if (node.kind == BranchKind.FinalBoss)
        {
            list.Add(("ancient_golem", room.Center + Vector3.forward * 2f, 1f));
            return list;
        }
        if (node.kind != BranchKind.Battle && node.kind != BranchKind.Elite) return list;

        bool elite = node.kind == BranchKind.Elite;
        var pool = elite ? new[] { "wolf", "goblin" } : new[] { "slime", "bat", "wolf", "goblin" };
        float mult = (elite ? 1.5f : 1f) + 0.12f * node.step;
        int count = elite ? Random.Range(3, 5) : Random.Range(4, 7);
        var player = PlayerStats.Instance.transform.position;
        for (int i = 0; i < count; i++)
        {
            Vector3 p = room.RandomPoint(2.5f);
            for (int t = 0; t < 20 && (p - player).sqrMagnitude < 6f * 6f; t++) p = room.RandomPoint(2.5f);
            list.Add((pool[Random.Range(0, pool.Length)], p, mult));
        }
        return list;
    }

    void OnBranchActivated(RoomController room)
    {
        switch (branchNodes[room].kind)
        {
            case BranchKind.Battle:
            case BranchKind.Elite:
                StoryDirector.Instance.SetObjective("마물을 모두 쓰러뜨리자");
                GameUI.Instance.Toast("마물이 나타났다!", new Color(1f, 0.6f, 0.4f));
                break;
            case BranchKind.Treasure:
                StoryDirector.Instance.SetObjective("보물 상자를 열어보자");
                break;
            case BranchKind.FinalBoss:
                StoryDirector.Instance.SetObjective("최종 보스 고대 골렘을 쓰러뜨리자!");
                GameUI.Instance.Toast("최종 보스 출현!", KindColor(BranchKind.FinalBoss));
                break;
        }
    }

    void OnBranchCleared(RoomController room)
    {
        var node = branchNodes[room];
        switch (node.kind)
        {
            case BranchKind.Battle:
            case BranchKind.Elite:
                PresetChest(room.Center, node.kind == BranchKind.Elite, node.reward);
                GameUI.Instance.Toast("방을 정리했다! 보상 상자가 나타났다", new Color(0.7f, 1f, 0.7f));
                break;
            case BranchKind.Rest:
                PlayerStats.Instance.HealFull();
                GameUI.Instance.Toast("샘물을 마시니 체력이 모두 회복됐다", KindColor(BranchKind.Rest));
                break;
            case BranchKind.FinalBoss:
                SpawnPortal(room.Center + Vector3.back * 4f, "portal_home", "귀환 포털", "마을로 돌아간다", new Color(0.4f, 0.8f, 1f));
                GameUI.Instance.Toast("던전 1층 클리어!", new Color(1f, 0.85f, 0.3f));
                StoryDirector.Instance.SetObjective("고대 골렘을 쓰러뜨렸다! 마을로 돌아가자");
                return;
        }
        SpawnDoors(room, branchRoot);
        StoryDirector.Instance.SetObjective(BranchStep >= BranchSteps
            ? "마지막 분기점이다. 최종 보스가 기다린다"
            : "보상을 챙기고, 다음 길을 고르자");
    }
}
