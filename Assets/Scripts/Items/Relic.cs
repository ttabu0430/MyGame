using System;
using UnityEngine;

// 유물: 흡입구에 아이템을 넣으면 다른 아이템을 생성한다.
// 넣은 것들의 가치 → 등급 확률, 성질(tag) → 종류 확률.
public class Relic : MonoBehaviour
{
    public static Relic Instance { get; private set; }
    public const int InputSlots = 3;

    public bool unlocked;
    public readonly ItemStack[] inputs = new ItemStack[InputSlots];
    public ItemStack lastResult;

    public event Action Changed;
    public event Action<ItemStack> Crafted;
    public event Action Unlocked;

    static readonly Grade[] grades = { Grade.Common, Grade.Uncommon, Grade.Rare, Grade.Legendary };
    static readonly ItemCategory[] outCats = { ItemCategory.Weapon, ItemCategory.Armor, ItemCategory.Accessory };

    void Awake() => Instance = this;

    public void Unlock()
    {
        unlocked = true;
        Unlocked?.Invoke();
        Changed?.Invoke();
    }

    public bool HasInput { get { foreach (var s in inputs) if (s != null) return true; return false; } }

    // 인벤토리 칸 → 흡입구 칸 (slot < 0 이면 빈 칸 아무데나)
    public bool PutFromInventory(int invIndex, int slot = -1)
    {
        var inv = Inventory.Instance;
        if (inv.slots[invIndex] == null) return false;
        if (slot < 0) slot = Array.IndexOf(inputs, null);
        if (slot < 0) return false;
        if (inputs[slot] != null) ReturnToInventory(slot);
        inputs[slot] = inv.TakeOne(invIndex);
        Changed?.Invoke();
        return true;
    }

    public void ReturnToInventory(int slot)
    {
        if (inputs[slot] == null) return;
        if (Inventory.Instance.Add(inputs[slot])) inputs[slot] = null;
        Changed?.Invoke();
    }

    static int ValueOf(ItemStack s) => s.def.category == ItemCategory.Loot ? s.def.value : 2 + 3 * (int)s.grade;

    // 현재 투입물 기준 확률 (합 = 1). 확률 공개용으로 그대로 UI에 표시한다.
    public void GetOdds(float[] gradeOdds, float[] catOdds)
    {
        int v = 0;
        float w = 1, a = 1, acc = 1;
        foreach (var s in inputs)
        {
            if (s == null) continue;
            v += ValueOf(s);
            var tag = s.def.tag;
            if (s.def.category == ItemCategory.Weapon || tag == ItemTag.Sharp) w += 2;
            if (s.def.category == ItemCategory.Armor || tag == ItemTag.Hard) a += 2;
            if (s.def.category == ItemCategory.Accessory || tag == ItemTag.Magic) acc += 2;
        }
        float[] gw = { Mathf.Max(10f, 70f - 6f * v), 22f + 2.5f * v, 7f + 1.5f * v, 1f + 0.6f * v };
        Normalize(gw, gradeOdds);
        Normalize(new[] { w, a, acc }, catOdds);
    }

    static void Normalize(float[] src, float[] dst)
    {
        float sum = 0;
        foreach (var x in src) sum += x;
        for (int i = 0; i < src.Length; i++) dst[i] = src[i] / sum;
    }

    static int Pick(float[] odds)
    {
        float r = UnityEngine.Random.value;
        for (int i = 0; i < odds.Length; i++) { r -= odds[i]; if (r <= 0) return i; }
        return odds.Length - 1;
    }

    // 생성. 실패 사유가 있으면 문자열 반환, 성공하면 null
    public string Synthesize()
    {
        if (!HasInput) return "흡입구에 아이템을 넣어주세요.";
        if (Array.IndexOf(Inventory.Instance.slots, null) < 0) return "인벤토리가 가득 찼습니다.";

        var go = new float[4]; var co = new float[3];
        GetOdds(go, co);
        var grade = grades[Pick(go)];
        var cat = outCats[Pick(co)];
        var pool = ItemDatabase.All.FindAll(d => d.category == cat);
        var def = pool[UnityEngine.Random.Range(0, pool.Count)];

        for (int i = 0; i < InputSlots; i++) inputs[i] = null;
        lastResult = new ItemStack { def = def, grade = grade, count = 1 };
        Inventory.Instance.Add(lastResult);
        Crafted?.Invoke(lastResult);
        Changed?.Invoke();
        return null;
    }
}
