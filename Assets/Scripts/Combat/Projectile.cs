using System.Collections.Generic;
using UnityEngine;

// 원거리 무기(스태프, 활, 석궁, 아대)가 쏘는 발사체. 더미 도형으로 날아가며 적과 거리로 충돌을 판정한다.
public class Projectile : MonoBehaviour
{
    int damage;
    Vector3 dir;
    float speed, life, explode;
    bool pierce;
    readonly List<Enemy> hitList = new List<Enemy>();

    // pierce: 적을 꿰뚫고 계속 날아감 / explode > 0: 처음 맞은 곳에서 그 반경만큼 폭발
    public static void Fire(Vector3 pos, Vector3 dir, int damage, float speed, float range,
        bool pierce, float explode, Color color, Vector3 scale, PrimitiveType shape = PrimitiveType.Cube)
    {
        var go = GameObject.CreatePrimitive(shape);
        Destroy(go.GetComponent<Collider>());
        go.name = "Projectile";
        go.transform.position = pos;
        go.transform.rotation = Quaternion.LookRotation(dir);
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().material.color = color;
        var p = go.AddComponent<Projectile>();
        p.damage = damage; p.dir = dir; p.speed = speed; p.life = range / speed;
        p.pierce = pierce; p.explode = explode;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0) return;
        Vector3 a = transform.position, b = a + dir * speed * dt;
        transform.position = b;
        life -= dt;

        foreach (var e in Enemy.All.ToArray())
        {
            if (!e || hitList.Contains(e)) continue;
            if (DistToSegment(e.transform.position, a, b) > e.radius + 0.25f) continue;
            if (explode > 0) { Explode(); return; }
            hitList.Add(e);
            e.Hit(damage, dir);
            if (!pierce) { Destroy(gameObject); return; }
        }

        // 사거리 끝이나 방 벽에 닿으면 사라진다
        var room = DungeonManager.Instance ? DungeonManager.Instance.Current : null;
        bool hitWall = room && (room.ClampInside(b, 0f) - b).sqrMagnitude > 0.01f;
        if (life <= 0 || hitWall)
        {
            if (explode > 0) Explode();
            else Destroy(gameObject);
        }
    }

    static float DistToSegment(Vector3 p, Vector3 a, Vector3 b)
    {
        p.y = a.y = b.y = 0;
        var ab = b - a;
        float t = ab.sqrMagnitude > 0 ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0;
        return Vector3.Distance(p, a + ab * t);
    }

    void Explode()
    {
        var c = transform.position;
        foreach (var e in Enemy.All.ToArray())
        {
            if (!e) continue;
            var to = e.transform.position - c; to.y = 0;
            if (to.magnitude <= explode + e.radius)
                e.Hit(damage, to.sqrMagnitude > 0.01f ? to.normalized : dir);
        }

        // 폭발 표시: 폭발 범위만 한 구가 잠깐 나타났다 사라진다
        var fx = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(fx.GetComponent<Collider>());
        fx.name = "Explosion";
        fx.transform.position = c;
        fx.transform.localScale = Vector3.one * explode * 2f;
        fx.GetComponent<Renderer>().material.color = GetComponent<Renderer>().material.color;
        Destroy(fx, 0.12f);
        Destroy(gameObject);
    }
}
