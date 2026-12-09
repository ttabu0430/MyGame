using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class EnemyDef
{
    public string id, name;
    public int hp, damage;
    public float speed, scale = 1f, windup = 0.45f, attackRange = 1.4f;
    public PrimitiveType shape = PrimitiveType.Capsule;
    public Color color;
    public bool boss;
    public (string item, float chance)[] drops;
}

// 더미 마물: 가까워지면 추적 → 사거리 안에서 예고 동작(빨개짐) 후 공격.
public class Enemy : MonoBehaviour
{
    public static readonly List<Enemy> All = new List<Enemy>();

    public static readonly Dictionary<string, EnemyDef> Defs = new Dictionary<string, EnemyDef>
    {
        ["slime"] = new EnemyDef { id = "slime", name = "슬라임", hp = 8, damage = 3, speed = 2f, scale = 0.9f, shape = PrimitiveType.Sphere,
            color = new Color(0.35f, 0.8f, 0.45f), drops = new[] { ("slime_jelly", 1f), ("slime_jelly", 0.3f) } },
        ["wolf"] = new EnemyDef { id = "wolf", name = "늑대", hp = 10, damage = 4, speed = 4.2f, scale = 0.85f,
            color = new Color(0.55f, 0.55f, 0.6f), drops = new[] { ("wolf_fang", 1f), ("wolf_fang", 0.25f) } },
        ["goblin"] = new EnemyDef { id = "goblin", name = "고블린", hp = 12, damage = 5, speed = 3f, scale = 0.9f,
            color = new Color(0.45f, 0.6f, 0.25f), drops = new[] { ("goblin_ear", 0.8f), ("iron_scrap", 0.45f), ("gold_pouch", 0.1f) } },
        ["bat"] = new EnemyDef { id = "bat", name = "박쥐", hp = 5, damage = 2, speed = 5f, scale = 0.6f, shape = PrimitiveType.Sphere,
            color = new Color(0.4f, 0.28f, 0.5f), drops = new[] { ("bat_wing", 1f), ("mana_shard", 0.08f) } },
        ["golem"] = new EnemyDef { id = "golem", name = "골렘", hp = 80, damage = 8, speed = 1.8f, scale = 2f, windup = 0.8f, attackRange = 2.2f, boss = true,
            color = new Color(0.6f, 0.45f, 0.3f), drops = new[] { ("golem_core", 1f), ("golem_core", 1f), ("mana_shard", 1f), ("mana_shard", 0.6f), ("gold_pouch", 1f) } },
        // 1층 최종 보스 (분기 길의 마지막 분기점)
        ["ancient_golem"] = new EnemyDef { id = "ancient_golem", name = "고대 골렘", hp = 220, damage = 12, speed = 2.2f, scale = 2.6f, windup = 0.7f, attackRange = 2.7f, boss = true,
            color = new Color(0.45f, 0.35f, 0.58f), drops = new[] { ("golem_core", 1f), ("golem_core", 1f), ("mana_shard", 1f), ("mana_shard", 1f), ("gold_pouch", 1f), ("gold_pouch", 0.5f) } },
    };

    public EnemyDef def;
    public float radius = 0.5f;
    int hp, maxHp, damage;
    RoomController room;
    Renderer rend;
    WorldLabel label;
    float windupT = -1f, attackCd;
    Vector3 knockback;
    bool hitFlash;

    public static Enemy Spawn(string id, Vector3 pos, RoomController room, float mult = 1f)
    {
        var d = Defs[id];
        var go = GameObject.CreatePrimitive(d.shape);
        go.name = d.name;
        float h = d.shape == PrimitiveType.Capsule ? 1f : 0.5f;
        go.transform.position = pos + Vector3.up * h * d.scale;
        go.transform.localScale = Vector3.one * d.scale;
        var e = go.AddComponent<Enemy>();
        e.def = d; e.room = room; e.maxHp = Mathf.RoundToInt(d.hp * mult); e.hp = e.maxHp; e.damage = Mathf.RoundToInt(d.damage * mult); e.radius = 0.5f * d.scale;
        e.rend = go.GetComponent<Renderer>();
        e.rend.material.color = d.color;

        // 앞을 알 수 있게 눈 표시
        var eye = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(eye.GetComponent<Collider>());
        eye.transform.SetParent(go.transform, false);
        eye.transform.localPosition = new Vector3(0, 0.25f, 0.45f);
        eye.transform.localScale = new Vector3(0.5f, 0.12f, 0.1f);
        eye.GetComponent<Renderer>().material.color = d.boss ? new Color(1f, 0.3f, 0.1f) : Color.black;

        e.label = go.AddComponent<WorldLabel>();
        e.label.height = h + 0.6f;
        e.label.color = d.boss ? new Color(1f, 0.55f, 0.3f) : new Color(1f, 0.85f, 0.85f);
        e.UpdateLabel();
        return e;
    }

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    void UpdateLabel() => label.text = $"{def.name} {hp}/{maxHp}";

    void Update()
    {
        var ps = PlayerStats.Instance;
        if (!ps) return;
        float dt = Time.deltaTime;
        attackCd -= dt;

        // 넉백
        if (knockback.sqrMagnitude > 0.01f)
        {
            transform.position += knockback * dt;
            knockback = Vector3.Lerp(knockback, Vector3.zero, 10f * dt);
        }

        var to = ps.transform.position - transform.position;
        to.y = 0;
        float dist = to.magnitude;

        if (windupT >= 0)
        {
            windupT -= dt;
            if (!hitFlash) rend.material.color = Color.Lerp(def.color, new Color(1f, 0.2f, 0.15f), 1f - windupT / def.windup);
            if (windupT < 0)
            {
                if (!ps.Dead && dist <= def.attackRange + 0.4f) ps.TakeDamage(damage);
                attackCd = def.boss ? 1.4f : 1f;
                if (!hitFlash) rend.material.color = def.color;
            }
        }
        else if (!ps.Dead)
        {
            if (dist > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), 10f * dt);
            if (dist <= def.attackRange)
            {
                if (attackCd <= 0) windupT = def.windup;
            }
            else transform.position += to / dist * def.speed * dt;
        }

        // 다른 마물과 겹치지 않게
        foreach (var o in All)
        {
            if (o == this) continue;
            var d = transform.position - o.transform.position; d.y = 0;
            float min = radius + o.radius;
            if (d.sqrMagnitude < min * min && d.sqrMagnitude > 0.0001f) transform.position += d.normalized * (min - d.magnitude) * 0.5f;
        }
        if (room) transform.position = room.ClampInside(transform.position, radius);
    }

    public void Hit(int damage, Vector3 dir)
    {
        if (hp <= 0) return;
        hp -= damage;
        knockback = dir * (def.boss ? 1.5f : 7f);
        UpdateLabel();
        StartCoroutine(HitFlash());
        if (hp <= 0) Die();
    }

    IEnumerator HitFlash()
    {
        hitFlash = true;
        rend.material.color = Color.white;
        yield return new WaitForSeconds(0.08f);
        rend.material.color = def.color;
        hitFlash = false;
    }

    void Die()
    {
        foreach (var (item, chance) in def.drops)
            if (Random.value <= chance)
                ItemPickup.Spawn(ItemDatabase.Get(item), transform.position);
        if (room) room.OnEnemyDied(this);
        Destroy(gameObject);
    }
}
