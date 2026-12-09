using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum RoomType { Start, Battle, Treasure, Boss }

// 넓은 던전 맵 안의 한 구역 (지도에서는 '방' 하나로 표시).
// DungeonManager가 바닥·벽·통로를 코드로 만들고, 이 컴포넌트가 구역의 상태를 관리한다.
// 전투 구역에 들어서면 통로 입구가 막히고(봉쇄), 마물을 모두 쓰러뜨리면 다시 열린다.
public class RoomController : MonoBehaviour
{
    // 방향: 0 북(+z), 1 동(+x), 2 남(-z), 3 서(-x)
    public static readonly Vector2Int[] DirOffset = { new Vector2Int(0, 1), new Vector2Int(1, 0), new Vector2Int(0, -1), new Vector2Int(-1, 0) };

    public RoomType type;
    public Vector2 half;                 // 구역 안쪽 크기의 절반 (x, z)
    public readonly List<GameObject> gates = new List<GameObject>();

    [System.NonSerialized] public bool activated, cleared;
    [System.NonSerialized] public Vector2Int gridPos;
    [System.NonSerialized] public bool[] links = new bool[4];
    readonly List<Enemy> alive = new List<Enemy>();

    public bool InBattle => activated && !cleared;
    public Vector3 Center => transform.position;

    // margin > 0 이면 벽에서 그만큼 안쪽에 있어야 '안'으로 본다
    public bool Contains(Vector3 world, float margin = 0f)
    {
        var p = world - transform.position;
        return Mathf.Abs(p.x) < half.x - margin && Mathf.Abs(p.z) < half.y - margin;
    }

    void Update()
    {
        var ps = PlayerStats.Instance;
        if (!ps || ps.Dead || activated) return;
        // 통로 입구(봉쇄문 위치)를 확실히 지나서 들어왔을 때 시작
        if (Contains(ps.transform.position, 1.6f)) Activate();
    }

    void Activate()
    {
        activated = true;
        if (type == RoomType.Battle || type == RoomType.Boss)
            foreach (var sp in DungeonManager.Instance.PickEnemies(this))
                alive.Add(Enemy.Spawn(sp.id, sp.pos, this, sp.mult));
        if (alive.Count > 0)
            foreach (var g in gates) StartCoroutine(MoveGate(g, true));
        DungeonManager.Instance.OnRoomActivated(this);
        if (alive.Count == 0) Clear();
    }

    public void OnEnemyDied(Enemy e)
    {
        alive.Remove(e);
        if (alive.Count == 0 && !cleared) Clear();
    }

    void Clear()
    {
        cleared = true;
        foreach (var g in gates) if (g.activeSelf) StartCoroutine(MoveGate(g, false));
        DungeonManager.Instance.OnRoomCleared(this);
    }

    // 봉쇄문: 바닥에서 솟아오르거나(닫힘) 가라앉는다(열림)
    IEnumerator MoveGate(GameObject gate, bool close)
    {
        var p = gate.transform.position;
        float h = gate.transform.localScale.y;
        float from = close ? -h / 2 : h / 2, to = close ? h / 2 : -h / 2;
        gate.SetActive(true);
        for (float t = 0; t < 1f; t += Time.deltaTime / 0.35f)
        {
            gate.transform.position = new Vector3(p.x, Mathf.Lerp(from, to, t), p.z);
            yield return null;
        }
        gate.transform.position = new Vector3(p.x, to, p.z);
        if (!close) gate.SetActive(false);
    }

    public Vector3 ClampInside(Vector3 world, float margin)
    {
        var p = world - transform.position;
        float hx = half.x - 0.3f - margin, hz = half.y - 0.3f - margin;
        p.x = Mathf.Clamp(p.x, -hx, hx);
        p.z = Mathf.Clamp(p.z, -hz, hz);
        return transform.position + p;
    }

    // 구역 안의 무작위 지점 (벽에서 margin 만큼 안쪽)
    public Vector3 RandomPoint(float margin)
    {
        return transform.position + new Vector3(Random.Range(-half.x + margin, half.x - margin), 0, Random.Range(-half.y + margin, half.y - margin));
    }
}
