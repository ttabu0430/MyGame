using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

// 던전 안에서만 공격: 마우스 왼쪽(마우스 방향) 또는 J(바라보는 방향).
// 장착한 무기 종류(WeaponKind)마다 공격 방식이 다르다. 숫자는 모두 임시값. 기획/아이템_종류.md
public class PlayerCombat : MonoBehaviour
{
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
        var w = Inventory.Instance ? Inventory.Instance.Weapon : null;
        var kind = w != null ? ItemDatabase.KindOf(w.def) : WeaponKind.SwordShield;
        int atk = PlayerStats.Instance.Attack;
        var fwd = transform.forward;
        var shot = transform.position + Vector3.up * 0.9f + fwd * 0.6f;

        switch (kind)
        {
            case WeaponKind.SwordShield: // 기준: 앞쪽 부채꼴 베기
                cd = 0.35f;
                Slash(atk, 2.2f, 120f, 1f);
                Animate(Swing(-70f, 70f, 0.15f));
                break;

            case WeaponKind.Greatsword: // 느리지만 주변 360°를 베고 멀리 밀어냄
                cd = 0.7f;
                Slash(atk, 2.8f, 360f, 1.8f);
                Animate(Swing(0f, 360f, 0.25f));
                break;

            case WeaponKind.Spear: // 앞으로 길게 찔러 일직선의 적을 모두 꿰뚫음
                cd = 0.45f;
                Thrust(atk, 3.6f, 0.7f);
                Animate(Poke(1.4f, 0.15f));
                break;

            case WeaponKind.Staff: // 마법탄: 처음 맞은 곳 주변이 폭발
                cd = 0.6f;
                Projectile.Fire(shot, fwd, atk, 11f, 9f, false, 1.8f, new Color(0.65f, 0.4f, 1f), Vector3.one * 0.4f, PrimitiveType.Sphere);
                break;

            case WeaponKind.Bow: // 약한 화살을 빠르게 계속 쏨
                cd = 0.4f;
                Projectile.Fire(shot, fwd, atk, 22f, 12f, false, 0f, new Color(0.85f, 0.75f, 0.5f), new Vector3(0.08f, 0.08f, 0.7f));
                break;

            case WeaponKind.Crossbow: // 느리지만 한 방이 강하고 적을 꿰뚫음
                cd = 0.8f;
                Projectile.Fire(shot, fwd, Mathf.RoundToInt(atk * 1.5f), 28f, 12f, true, 0f, new Color(0.4f, 0.4f, 0.45f), new Vector3(0.12f, 0.12f, 0.6f));
                break;

            case WeaponKind.Throwing: // 표창 3개를 부채꼴로 흩뿌림
                cd = 0.4f;
                foreach (float yaw in new[] { -15f, 0f, 15f })
                    Projectile.Fire(shot, Quaternion.Euler(0, yaw, 0) * fwd, atk, 16f, 7f, false, 0f, new Color(0.75f, 0.78f, 0.85f), new Vector3(0.3f, 0.05f, 0.3f));
                break;
        }
    }

    // 앞쪽 arc° 부채꼴, range 안의 적을 모두 벤다. push: 넉백 세기 배율
    void Slash(int atk, float range, float arc, float push)
    {
        var fwd = transform.forward;
        foreach (var e in Enemy.All.ToArray())
        {
            var to = e.transform.position - transform.position;
            to.y = 0;
            if (to.magnitude > range + e.radius) continue;
            if (arc < 360f && to.sqrMagnitude > 0.01f && Vector3.Angle(fwd, to) > arc / 2f) continue;
            e.Hit(atk, (to.sqrMagnitude > 0.01f ? to.normalized : fwd) * push);
        }
    }

    // 앞으로 길이 length, 폭 width인 직선 안의 적을 모두 찌른다
    void Thrust(int atk, float length, float width)
    {
        var fwd = transform.forward;
        foreach (var e in Enemy.All.ToArray())
        {
            var to = e.transform.position - transform.position;
            to.y = 0;
            float along = Vector3.Dot(to, fwd);
            if (along < -e.radius || along > length + e.radius) continue;
            if ((to - fwd * along).magnitude > width / 2f + e.radius) continue;
            e.Hit(atk, fwd);
        }
    }

    // ───── 더미 무기 모형 동작 ─────
    void Animate(IEnumerator anim)
    {
        if (!sword) sword = transform.Find("Sword");
        if (sword && !swinging) StartCoroutine(anim);
    }

    // 좌→우로 휘두른다 (0→360이면 한 바퀴 돈다)
    IEnumerator Swing(float fromYaw, float toYaw, float dur)
    {
        swinging = true;
        Vector3 p0 = sword.localPosition; Quaternion r0 = sword.localRotation;
        for (float t = 0; t < 1f; t += Time.deltaTime / dur)
        {
            var yaw = Quaternion.Euler(0, Mathf.Lerp(fromYaw, toYaw, t), 0);
            sword.localPosition = yaw * new Vector3(0, 0.9f, 0.5f);
            sword.localRotation = yaw * Quaternion.Euler(10, 0, 0);
            yield return null;
        }
        sword.localPosition = p0; sword.localRotation = r0;
        swinging = false;
    }

    // 앞으로 찔렀다가 돌아온다
    IEnumerator Poke(float reach, float dur)
    {
        swinging = true;
        Vector3 p0 = sword.localPosition; Quaternion r0 = sword.localRotation;
        sword.localRotation = Quaternion.identity; // 칼날이 앞(+z)을 향한다
        for (float t = 0; t < 1f; t += Time.deltaTime / dur)
        {
            sword.localPosition = new Vector3(0, 0.9f, 0.4f + reach * Mathf.Sin(t * Mathf.PI));
            yield return null;
        }
        sword.localPosition = p0; sword.localRotation = r0;
        swinging = false;
    }
}
