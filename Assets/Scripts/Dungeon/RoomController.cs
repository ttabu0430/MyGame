using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum RoomType { Start, Battle, Treasure, Boss }

// 방 프리팹의 루트. 방 크기는 x -8~8, z 0~16 (로컬). 상하좌우 4방향에 문이 있다.
// 연결된 방향의 문만 클리어 후 열리고, 연결이 없는 방향은 벽으로 막힌다.
// 열린 문 밖으로 걸어 나가면 DungeonManager가 옆 방으로 이동시킨다.
public class RoomController : MonoBehaviour
{
    public const float Size = 16f;
    // 방향: 0 북(+z), 1 동(+x), 2 남(-z), 3 서(-x)
    public static readonly Vector2Int[] DirOffset = { new Vector2Int(0, 1), new Vector2Int(1, 0), new Vector2Int(0, -1), new Vector2Int(-1, 0) };

    public RoomType type;
    public GameObject[] doors = new GameObject[4];
    public Transform[] enemySpawns;

    [System.NonSerialized] public bool activated, cleared;
    [System.NonSerialized] public Vector2Int gridPos;
    [System.NonSerialized] public bool[] links = new bool[4];
    readonly List<Enemy> alive = new List<Enemy>();

    // 연결 정보 반영: 연결 없는 문은 벽 재질로 바꿔 막힌 벽처럼 보이게
    public void SetupLinks(bool[] l, Material sealedMat)
    {
        links = l;
        string[] side = { "N", "E", "S", "W" };
        for (int d = 0; d < 4; d++)
        {
            if (links[d]) continue;
            if (doors[d]) doors[d].GetComponent<Renderer>().sharedMaterial = sealedMat;
            var threshold = transform.Find("Threshold_" + side[d]);
            if (threshold) threshold.gameObject.SetActive(false); // 막힌 쪽은 문밖 바닥도 숨김
        }
    }

    // 방에 도착할 때 서는 위치 (from = 들어오는 문 방향)
    public Vector3 ArrivalPoint(int fromDir)
    {
        Vector3 local = fromDir switch
        {
            0 => new Vector3(0, 0.05f, Size - 2f),
            1 => new Vector3(Size / 2 - 2f, 0.05f, Size / 2),
            2 => new Vector3(0, 0.05f, 2f),
            3 => new Vector3(-Size / 2 + 2f, 0.05f, Size / 2),
            _ => new Vector3(0, 0.05f, Size / 2)
        };
        return transform.TransformPoint(local);
    }

    void Update()
    {
        var ps = PlayerStats.Instance;
        if (!ps || ps.Dead) return;
        var p = transform.InverseTransformPoint(ps.transform.position);
        bool inside = Mathf.Abs(p.x) < Size / 2 - 0.5f && p.z > 0.5f && p.z < Size - 0.5f;

        if (!activated && inside) Activate();
        // 출구 판정은 지금 있는 방만 (다른 방 기준으로는 플레이어가 항상 '문 밖'에 있다)
        if (!cleared || DungeonManager.Instance.Current != this) return;

        // 열린 문 밖으로 나가면 옆 방으로
        int exit = -1;
        if (p.z > Size + 0.3f && Mathf.Abs(p.x) < 2f) exit = 0;
        else if (p.x > Size / 2 + 0.3f && Mathf.Abs(p.z - Size / 2) < 2f) exit = 1;
        else if (p.z < -0.3f && Mathf.Abs(p.x) < 2f) exit = 2;
        else if (p.x < -Size / 2 - 0.3f && Mathf.Abs(p.z - Size / 2) < 2f) exit = 3;
        if (exit >= 0 && links[exit]) DungeonManager.Instance.Travel(this, exit);
    }

    void Activate()
    {
        activated = true;
        if (type == RoomType.Battle || type == RoomType.Boss)
            foreach (var sp in DungeonManager.Instance.PickEnemies(this))
                alive.Add(Enemy.Spawn(sp.id, sp.pos, this, sp.mult));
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
        for (int d = 0; d < 4; d++)
            if (links[d] && doors[d]) StartCoroutine(OpenDoor(doors[d]));
        DungeonManager.Instance.OnRoomCleared(this);
    }

    IEnumerator OpenDoor(GameObject door)
    {
        var t0 = door.transform.localPosition;
        for (float t = 0; t < 1f; t += Time.deltaTime / 0.5f)
        {
            door.transform.localPosition = t0 + Vector3.down * 3.1f * t;
            yield return null;
        }
        door.SetActive(false);
    }

    public Vector3 ClampInside(Vector3 world, float margin)
    {
        var p = transform.InverseTransformPoint(world);
        float half = Size / 2 - 0.3f - margin;
        p.x = Mathf.Clamp(p.x, -half, half);
        p.z = Mathf.Clamp(p.z, 0.3f + margin, Size - 0.3f - margin);
        return transform.TransformPoint(p);
    }
}
