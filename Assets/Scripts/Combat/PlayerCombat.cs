using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

// 던전 안에서만 공격: 마우스 왼쪽(마우스 방향) 또는 J(바라보는 방향).
// 앞쪽 부채꼴 범위의 적을 모두 벤다.
public class PlayerCombat : MonoBehaviour
{
    public float range = 2.2f;
    public float arc = 120f;
    public float cooldown = 0.35f;

    float cd;
    PlayerController pc;
    Transform sword;
    bool swinging;

    void Awake() => pc = GetComponent<PlayerController>();

    void Update()
    {
        cd -= Time.deltaTime;
        if (GameUI.Paused || !pc.canMove || PlayerStats.Instance.Dead) return;
        if (!DungeonManager.Instance || !DungeonManager.Instance.InDungeon) return;

        var m = Mouse.current; var kb = Keyboard.current;
        bool click = m != null && m.leftButton.wasPressedThisFrame && !(EventSystem.current && EventSystem.current.IsPointerOverGameObject());
        bool key = kb != null && kb.jKey.wasPressedThisFrame;
        if ((click || key) && cd <= 0)
        {
            if (click) FaceMouse();
            Attack();
        }
    }

    void FaceMouse()
    {
        var cam = Camera.main;
        if (!cam) return;
        var ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
        var plane = new Plane(Vector3.up, transform.position);
        if (!plane.Raycast(ray, out float d)) return;
        var dir = ray.GetPoint(d) - transform.position;
        dir.y = 0;
        if (dir.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(dir);
    }

    void Attack()
    {
        cd = cooldown;
        if (!sword) sword = transform.Find("Sword");
        if (sword && !swinging) StartCoroutine(Swing());

        int atk = PlayerStats.Instance.Attack;
        var fwd = transform.forward;
        foreach (var e in Enemy.All.ToArray())
        {
            var to = e.transform.position - transform.position;
            to.y = 0;
            if (to.magnitude > range + e.radius) continue;
            if (to.sqrMagnitude > 0.01f && Vector3.Angle(fwd, to) > arc / 2f) continue;
            e.Hit(atk, to.normalized);
        }
    }

    // 더미 검을 좌→우로 휘두른다
    IEnumerator Swing()
    {
        swinging = true;
        Vector3 p0 = sword.localPosition; Quaternion r0 = sword.localRotation;
        for (float t = 0; t < 1f; t += Time.deltaTime / 0.15f)
        {
            var yaw = Quaternion.Euler(0, Mathf.Lerp(-70f, 70f, t), 0);
            sword.localPosition = yaw * new Vector3(0, 0.9f, 0.5f);
            sword.localRotation = yaw * Quaternion.Euler(10, 0, 0);
            yield return null;
        }
        sword.localPosition = p0; sword.localRotation = r0;
        swinging = false;
    }
}
