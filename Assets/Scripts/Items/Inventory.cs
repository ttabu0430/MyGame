using System;
using UnityEngine;

public class Inventory : MonoBehaviour
{
    public static Inventory Instance { get; private set; }
    public const int Capacity = 24;

    public readonly ItemStack[] slots = new ItemStack[Capacity];
    public event Action Changed;

    void Awake() => Instance = this;

    // 넣을 자리가 없으면 false
    public bool Add(ItemDef def, Grade grade = Grade.Common, int count = 1)
    {
        if (def.category == ItemCategory.Loot)
            for (int i = 0; i < Capacity; i++)
                if (slots[i] != null && slots[i].def == def) { slots[i].count += count; Changed?.Invoke(); return true; }

        for (int i = 0; i < Capacity; i++)
            if (slots[i] == null)
            {
                slots[i] = new ItemStack { def = def, grade = grade, count = count };
                Changed?.Invoke();
                return true;
            }
        return false;
    }

    public bool Add(ItemStack s) => Add(s.def, s.grade, s.count);

    // index 칸에서 하나를 꺼낸다
    public ItemStack TakeOne(int index)
    {
        var s = slots[index];
        if (s == null) return null;
        var one = new ItemStack { def = s.def, grade = s.grade, count = 1 };
        if (--s.count <= 0) slots[index] = null;
        Changed?.Invoke();
        return one;
    }

    public void Swap(int a, int b)
    {
        (slots[a], slots[b]) = (slots[b], slots[a]);
        Changed?.Invoke();
    }

    // ───────── 장비 (0 무기, 1 방어구, 2 장신구) ─────────
    public readonly ItemStack[] equipped = new ItemStack[3];
    public ItemStack Weapon => equipped[0];
    public ItemStack Armor => equipped[1];
    public ItemStack Accessory => equipped[2];

    public static int EquipIndex(ItemCategory c) => c switch
    {
        ItemCategory.Weapon => 0, ItemCategory.Armor => 1, ItemCategory.Accessory => 2, _ => -1
    };

    // 인벤토리 칸의 장비를 장착. 원래 장착하던 건 그 칸으로 돌아간다.
    public bool Equip(int invIndex)
    {
        var s = slots[invIndex];
        if (s == null) return false;
        int e = EquipIndex(s.def.category);
        if (e < 0) return false;
        slots[invIndex] = equipped[e];
        equipped[e] = s;
        Changed?.Invoke();
        return true;
    }

    public bool Unequip(int e)
    {
        if (equipped[e] == null) return false;
        int free = Array.IndexOf(slots, null);
        if (free < 0) return false;
        slots[free] = equipped[e];
        equipped[e] = null;
        Changed?.Invoke();
        return true;
    }

    public void EquipNew(ItemDef def, Grade grade = Grade.Common)
    {
        int e = EquipIndex(def.category);
        if (equipped[e] != null && !Add(equipped[e])) return;
        equipped[e] = new ItemStack { def = def, grade = grade, count = 1 };
        Changed?.Invoke();
    }
}
