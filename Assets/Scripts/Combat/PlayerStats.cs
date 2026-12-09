using System;
using System.Collections;
using UnityEngine;

// 주인공 체력과 장비로 계산되는 능력치
public class PlayerStats : MonoBehaviour
{
    public static PlayerStats Instance { get; private set; }

    public int baseMaxHp = 30;
    public int hp;
    public event Action Changed, Died;

    float invuln;
    Renderer body;
    Color bodyColor;

    public int MaxHp => baseMaxHp + ItemDatabase.Power(Inventory.Instance?.Accessory);
    public int Attack => Inventory.Instance?.Weapon != null ? ItemDatabase.Power(Inventory.Instance.Weapon) : 1;
    public int Defense => ItemDatabase.Power(Inventory.Instance?.Armor) + ItemDatabase.Power(Inventory.Instance?.Shield);
    public bool Dead => hp <= 0;

    void Awake()
    {
        Instance = this;
        hp = baseMaxHp;
        var b = transform.Find("Body");
        if (b) { body = b.GetComponent<Renderer>(); bodyColor = body.material.color; }
    }

    void Start() => Inventory.Instance.Changed += () => { hp = Mathf.Min(hp, MaxHp); Changed?.Invoke(); };

    void Update() => invuln -= Time.deltaTime;

    public void TakeDamage(int raw)
    {
        if (Dead || invuln > 0) return;
        int dmg = Mathf.Max(1, raw - Defense);
        hp = Mathf.Max(0, hp - dmg);
        invuln = 0.6f;
        if (body) StartCoroutine(Flash());
        Changed?.Invoke();
        if (hp == 0) Died?.Invoke();
    }

    public void HealFull()
    {
        hp = MaxHp;
        Changed?.Invoke();
    }

    IEnumerator Flash()
    {
        for (int i = 0; i < 3; i++)
        {
            body.material.color = new Color(1f, 0.3f, 0.3f);
            yield return new WaitForSeconds(0.08f);
            body.material.color = bodyColor;
            yield return new WaitForSeconds(0.08f);
        }
    }
}
