using UnityEngine;

// 바닥에 떨어진 전리품. 튀어나온 뒤 주인공이 가까이 오면 빨려 들어가 인벤토리로.
public class ItemPickup : MonoBehaviour
{
    public ItemDef def;
    Vector3 velocity;
    float age;

    public static ItemPickup Spawn(ItemDef def, Vector3 pos)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(go.GetComponent<Collider>());
        go.name = "Pickup_" + def.name;
        go.transform.position = pos + Vector3.up * 0.5f;
        go.transform.localScale = Vector3.one * 0.35f;
        go.GetComponent<Renderer>().material.color = def.color;
        var p = go.AddComponent<ItemPickup>();
        p.def = def;
        var r = Random.insideUnitCircle * 2.5f;
        p.velocity = new Vector3(r.x, 4f, r.y);
        return p;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        age += dt;
        transform.Rotate(0, 180f * dt, 0, Space.World);

        // 튀어 오르기
        if (age < 0.6f)
        {
            velocity.y -= 14f * dt;
            transform.position += velocity * dt;
            if (transform.position.y < 0.3f) { var p = transform.position; p.y = 0.3f; transform.position = p; velocity.y = 0; }
            return;
        }

        var ps = PlayerStats.Instance;
        if (!ps || ps.Dead) return;
        var target = ps.transform.position + Vector3.up * 0.8f;
        float dist = Vector3.Distance(transform.position, target);
        if (dist < 3.5f) transform.position = Vector3.MoveTowards(transform.position, target, (12f - dist * 2f) * dt);
        else transform.position = new Vector3(transform.position.x, 0.3f + Mathf.Sin(age * 3f) * 0.08f, transform.position.z);

        if (dist < 0.7f && Inventory.Instance.Add(def))
        {
            GameUI.Instance.Toast($"획득: {def.name}", Color.white);
            Destroy(gameObject);
        }
    }
}
