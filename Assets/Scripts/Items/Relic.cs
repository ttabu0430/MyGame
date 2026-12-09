using System;
using UnityEngine;

// 유물: 흡입구에 아이템을 넣으면 다른 아이템을 생성한다.
// 넣은 것들의 가치 → 등급 확률, 성질(tag) → 종류 확률.
public class Relic : MonoBehaviour
{
    public static Relic Instance { get; private set; }
    public const int InputSlots = 3;

    public bool unlocked;
    [Tooltip("확률표를 아는지. 처음엔 false라 확률이 전부 ??? 로 보인다. 나중에 스토리에서 RevealOdds()를 부르면 공개.")]
    public bool oddsKnown;
    public void RevealOdds() { oddsKnown = true; Inventory.Instance?.Notify(); }
    public readonly ItemStack[] inputs = new ItemStack[InputSlots];
    public ItemStack lastResult;

    public event Action Changed;
    public event Action<ItemStack> Crafted;
    public event Action Unlocked;
    public event Action PaperRead;   // 읽을 수 없는 종이를 넣어 확률표가 생겼을 때

    static readonly Grade[] grades = { Grade.Common, Grade.Uncommon, Grade.Rare, Grade.Unique, Grade.Legendary };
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

    static int ValueOf(ItemStack s) => s.def.category == ItemCategory.Loot ? s.def.value : 2 + 3 * (int)s.grade + s.plus;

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
        // 아무것도 안 넣었을 때 기준 60 / 25 / 10 / 4 / 1 %, 가치가 높을수록 위 등급으로 기운다
        float[] gw = { Mathf.Max(10f, 60f - 6f * v), 25f + 2f * v, 10f + 1.5f * v, 4f + 1f * v, 1f + 0.5f * v };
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

    // 읽을 수 없는 종이가 들어 있으면: 종이만 먹고 확률표로 바꾼다. 같이 넣은 물건은 돌려준다.
    bool TryReadPaper()
    {
        int p = Array.FindIndex(inputs, s => s != null && s.def.id == "odd_paper");
        if (p < 0) return false;
        inputs[p] = null;
        for (int i = 0; i < InputSlots; i++) if (inputs[i] != null) ReturnToInventory(i);
        lastResult = new ItemStack { def = ItemDatabase.Get("odds_table"), count = 1 };
        oddsKnown = true;
        PaperRead?.Invoke();
        Changed?.Invoke();
        Inventory.Instance?.Notify();
        return true;
    }

    // 생성. 실패 사유가 있으면 문자열 반환, 성공하면 null
    public string Synthesize()
    {
        if (!HasInput) return "흡입구에 아이템을 넣어주세요.";
        if (TryReadPaper()) return null;

        // 사탕수수 3개 → 사탕 (분수대 소녀와 교환용)
        int cane = 0;
        foreach (var s in inputs) if (s != null && s.def.id == "sugarcane") cane++;
        if (cane > 0)
        {
            if (cane < InputSlots) return "사탕수수 3개를 함께 넣어야 할 것 같다.";
            for (int i = 0; i < InputSlots; i++) inputs[i] = null;
            lastResult = new ItemStack { def = ItemDatabase.Get("candy"), count = 1 };
            Inventory.Instance.Add(lastResult);
            Crafted?.Invoke(lastResult);
            Changed?.Invoke();
            return null;
        }
        if (Array.IndexOf(Inventory.Instance.slots, null) < 0) return "인벤토리가 가득 찼습니다.";

        var go = new float[grades.Length]; var co = new float[3];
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
