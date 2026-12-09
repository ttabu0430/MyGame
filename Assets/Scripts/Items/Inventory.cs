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
    public bool Add(ItemDef def, Grade grade = Grade.Common, int count = 1, int plus = 0)
    {
        if (def.category == ItemCategory.Loot)
            for (int i = 0; i < Capacity; i++)
                if (slots[i] != null && slots[i].def == def) { slots[i].count += count; Changed?.Invoke(); return true; }

        for (int i = 0; i < Capacity; i++)
            if (slots[i] == null)
            {
                slots[i] = new ItemStack { def = def, grade = grade, count = count, plus = plus };
                Changed?.Invoke();
                return true;
            }
        return false;
    }

    public bool Add(ItemStack s) => Add(s.def, s.grade, s.count, s.plus);

    public int CountOf(ItemDef def)
    {
        int n = 0;
        foreach (var s in slots) if (s != null && s.def == def) n += s.count;
        return n;
    }

    // 재료 소모 (제작용). 모자라면 아무것도 안 하고 false
    public bool Remove(ItemDef def, int n)
    {
        if (CountOf(def) < n) return false;
        for (int i = 0; i < Capacity && n > 0; i++)
        {
            var s = slots[i];
            if (s == null || s.def != def) continue;
            int take = Mathf.Min(n, s.count);
            s.count -= take; n -= take;
            if (s.count <= 0) slots[i] = null;
        }
        Changed?.Invoke();
        return true;
    }

    public void Notify() => Changed?.Invoke();

    // index 칸에서 하나를 꺼낸다
    public ItemStack TakeOne(int index)
    {
        var s = slots[index];
        if (s == null) return null;
        var one = new ItemStack { def = s.def, grade = s.grade, count = 1, plus = s.plus };
        if (--s.count <= 0) slots[index] = null;
        Changed?.Invoke();
        return one;
    }

    public void Swap(int a, int b)
    {
        (slots[a], slots[b]) = (slots[b], slots[a]);
        Changed?.Invoke();
    }

    // ───────── 장비 (0 무기, 1 방어구, 2 장신구, 3 방패) ─────────
    public const int ShieldSlot = 3;
    public readonly ItemStack[] equipped = new ItemStack[4];
    public ItemStack Weapon => equipped[0];
    public ItemStack Armor => equipped[1];
    public ItemStack Accessory => equipped[2];
    public ItemStack Shield => equipped[ShieldSlot];

    public static int EquipIndex(ItemDef d) => ItemDatabase.IsShield(d) ? ShieldSlot : d.category switch
    {
        ItemCategory.Weapon => 0, ItemCategory.Armor => 1, ItemCategory.Accessory => 2, _ => -1
    };

    // 이 무기로 바꾸면 방패를 벗어야 하는지
    bool ShieldMustComeOff(ItemDef newWeapon) => Shield != null && !ItemDatabase.CanHoldShield(newWeapon);

    // 인벤토리 칸의 장비를 장착. 원래 장착하던 건 그 칸으로 돌아간다.
    // 성공하면 null, 못 하면 사용자에게 보여 줄 이유를 돌려준다.
    public string Equip(int invIndex)
    {
        var s = slots[invIndex];
        if (s == null) return "";
        int e = EquipIndex(s.def);
        if (e < 0) return "장착할 수 없는 아이템입니다.";
        if (e == ShieldSlot && !ItemDatabase.CanHoldShield(Weapon?.def)) return "방패는 숏소드를 들었을 때만 장착할 수 있습니다.";

        // 숏소드가 아닌 무기로 바꾸면 방패는 인벤토리로 돌아간다
        int shieldTo = -1;
        if (e == 0 && ShieldMustComeOff(s.def))
        {
            for (int i = 0; i < Capacity; i++)
                if (i != invIndex && slots[i] == null) { shieldTo = i; break; }
            if (shieldTo < 0) return "인벤토리가 가득 차서 방패를 내려놓을 수 없습니다.";
        }

        slots[invIndex] = equipped[e];
        equipped[e] = s;
        if (shieldTo >= 0) { slots[shieldTo] = Shield; equipped[ShieldSlot] = null; }
        Changed?.Invoke();
        return null;
    }

    public bool Unequip(int e)
    {
        if (equipped[e] == null) return false;
        // 무기를 벗으면 방패도 함께 벗는다 (빈 칸 2개 필요)
        bool withShield = e == 0 && Shield != null;
        int free = Array.IndexOf(slots, null);
        int free2 = withShield && free >= 0 ? Array.IndexOf(slots, null, free + 1) : -1;
        if (free < 0 || (withShield && free2 < 0)) return false;
        slots[free] = equipped[e];
        equipped[e] = null;
        if (withShield) { slots[free2] = Shield; equipped[ShieldSlot] = null; }
        Changed?.Invoke();
        return true;
    }

    public void EquipNew(ItemDef def, Grade grade = Grade.Common)
    {
        int e = EquipIndex(def);
        if (e == ShieldSlot && !ItemDatabase.CanHoldShield(Weapon?.def)) return;
        if (e == 0 && ShieldMustComeOff(def))
        {
            if (!Add(Shield)) return;
            equipped[ShieldSlot] = null;
        }
        if (equipped[e] != null && !Add(equipped[e])) return;
        equipped[e] = new ItemStack { def = def, grade = grade, count = 1 };
        Changed?.Invoke();
    }
}
