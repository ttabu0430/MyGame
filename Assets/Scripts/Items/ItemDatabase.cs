using System.Collections.Generic;
using UnityEngine;

public enum ItemCategory { Loot, Weapon, Armor, Accessory }
// 등급: 일반 → 고급 → 희귀 → 유니크 → 레전더리 (기획/아이템_등급.md)
public enum Grade { Common, Uncommon, Rare, Unique, Legendary }
// 무기 종류: 종류마다 싸우는 방식이 다르다 (PlayerCombat). 기획/아이템_종류.md
public enum WeaponKind { SwordShield, Greatsword, Staff, Spear, Bow, Crossbow, Throwing }
// 전리품의 성질. 유물에 넣으면 결과 종류가 이쪽으로 기운다.
public enum ItemTag { None, Sharp, Hard, Magic }

public class ItemDef
{
    public string id, name;
    public ItemCategory category;
    public int value;      // 전리품: 가치(높을수록 상위 등급 확률↑) / 장비: 기본 성능
    public ItemTag tag;
    public Color color;    // 더미 아이콘 색
}

public class ItemStack
{
    public ItemDef def;
    public Grade grade;
    public int count = 1;
    public int plus;       // 무기점 강화 단계 (+1, +2 ...)
    public bool Stackable => def.category == ItemCategory.Loot;
    public string DisplayName => def.category == ItemCategory.Loot ? def.name
        : $"[{ItemDatabase.GradeName(grade)}] {def.name}" + (plus > 0 ? $" +{plus}" : "");
}

// 프로토타입용 하드코딩 데이터. 출시 전에는 ScriptableObject/테이블로 옮긴다.
public static class ItemDatabase
{
    public static readonly List<ItemDef> All = new List<ItemDef>();
    static readonly Dictionary<string, ItemDef> byId = new Dictionary<string, ItemDef>();

    static ItemDatabase()
    {
        // 전리품
        Add("rusty_nail", "녹슨 못", ItemCategory.Loot, 0, ItemTag.None, new Color(0.55f, 0.35f, 0.2f));
        Add("slime_jelly", "슬라임 젤리", ItemCategory.Loot, 1, ItemTag.Magic, new Color(0.4f, 0.85f, 0.5f));
        Add("wolf_fang", "늑대 이빨", ItemCategory.Loot, 2, ItemTag.Sharp, new Color(0.92f, 0.9f, 0.8f));
        Add("goblin_ear", "고블린 귀", ItemCategory.Loot, 1, ItemTag.Sharp, new Color(0.45f, 0.6f, 0.25f));
        Add("bat_wing", "박쥐 날개", ItemCategory.Loot, 1, ItemTag.Magic, new Color(0.35f, 0.25f, 0.4f));
        Add("iron_scrap", "철 조각", ItemCategory.Loot, 2, ItemTag.Hard, new Color(0.6f, 0.62f, 0.68f));
        Add("golem_core", "골렘 핵", ItemCategory.Loot, 5, ItemTag.Hard, new Color(0.75f, 0.55f, 0.3f));
        Add("mana_shard", "마석 조각", ItemCategory.Loot, 4, ItemTag.Magic, new Color(0.5f, 0.6f, 1f));
        Add("gold_pouch", "금화 주머니", ItemCategory.Loot, 3, ItemTag.None, new Color(1f, 0.82f, 0.25f));
        Add("herb", "약초", ItemCategory.Loot, 1, ItemTag.Magic, new Color(0.35f, 0.75f, 0.35f));
        // 이야기용 물건 (팔 수 없음)
        Add("odd_paper", "읽을 수 없는 종이", ItemCategory.Loot, 0, ItemTag.None, new Color(0.93f, 0.86f, 0.66f));
        Add("odds_table", "확률표", ItemCategory.Loot, 0, ItemTag.None, new Color(1f, 0.95f, 0.8f));
        Add("sugarcane", "사탕수수", ItemCategory.Loot, 0, ItemTag.None, new Color(0.55f, 0.8f, 0.35f));
        Add("candy", "사탕", ItemCategory.Loot, 0, ItemTag.None, new Color(1f, 0.45f, 0.7f));

        // 장비의 value = 기본 성능 (무기: 공격력, 방어구: 방어력, 장신구: 최대 체력)
        // 무기
        Add("short_sword", "숏소드", ItemCategory.Weapon, 4, ItemTag.Sharp, new Color(0.8f, 0.82f, 0.9f));
        Add("long_sword", "대검", ItemCategory.Weapon, 6, ItemTag.Sharp, new Color(0.85f, 0.88f, 0.95f));
        Add("magic_staff", "지팡이", ItemCategory.Weapon, 5, ItemTag.Magic, new Color(0.6f, 0.4f, 0.9f));
        // 공격력은 임시값. 종류별 싸우는 방식은 아직 정하지 않아서 지금은 모두 같은 근접 베기로 싸운다.
        Add("spear", "창", ItemCategory.Weapon, 5, ItemTag.Sharp, new Color(0.7f, 0.6f, 0.45f));
        Add("bow", "활", ItemCategory.Weapon, 4, ItemTag.Sharp, new Color(0.55f, 0.4f, 0.25f));
        Add("crossbow", "석궁", ItemCategory.Weapon, 6, ItemTag.Hard, new Color(0.45f, 0.35f, 0.3f));
        Add("throwing_star", "아대", ItemCategory.Weapon, 3, ItemTag.Sharp, new Color(0.3f, 0.3f, 0.35f));
        // 방어구
        Add("leather_armor", "가죽 갑옷", ItemCategory.Armor, 1, ItemTag.Hard, new Color(0.55f, 0.38f, 0.22f));
        Add("chain_mail", "사슬 갑옷", ItemCategory.Armor, 2, ItemTag.Hard, new Color(0.6f, 0.62f, 0.65f));
        Add("wood_shield", "나무 방패", ItemCategory.Armor, 2, ItemTag.Hard, new Color(0.6f, 0.45f, 0.25f));
        Add("iron_helm", "철 투구", ItemCategory.Armor, 1, ItemTag.Hard, new Color(0.5f, 0.52f, 0.58f));
        // 장신구
        Add("fang_necklace", "송곳니 목걸이", ItemCategory.Accessory, 8, ItemTag.Sharp, new Color(0.95f, 0.9f, 0.75f));
        Add("mana_ring", "마력 반지", ItemCategory.Accessory, 10, ItemTag.Magic, new Color(0.4f, 0.55f, 1f));
        Add("swift_boots", "질풍 장화", ItemCategory.Accessory, 6, ItemTag.None, new Color(0.3f, 0.7f, 0.65f));
    }

    static void Add(string id, string name, ItemCategory c, int value, ItemTag tag, Color color)
    {
        var d = new ItemDef { id = id, name = name, category = c, value = value, tag = tag, color = color };
        All.Add(d);
        byId[id] = d;
    }

    public static ItemDef Get(string id) => byId[id];

    public static WeaponKind KindOf(ItemDef d) => d.id switch
    {
        "long_sword" => WeaponKind.Greatsword,
        "magic_staff" => WeaponKind.Staff,
        "spear" => WeaponKind.Spear,
        "bow" => WeaponKind.Bow,
        "crossbow" => WeaponKind.Crossbow,
        "throwing_star" => WeaponKind.Throwing,
        _ => WeaponKind.SwordShield // 숏소드, 맨손
    };

    // 방패: 방어구지만 갑옷과 따로 방패 칸에 장착한다. 숏소드를 들었을 때만 장착 가능.
    public static bool IsShield(ItemDef d) => d.id is "wood_shield";
    public static bool CanHoldShield(ItemDef weapon) => weapon != null && weapon.id == "short_sword";
    public static bool IsKeyItem(ItemDef d) => d.id is "odd_paper" or "odds_table" or "sugarcane" or "candy";

    public static string GradeName(Grade g) => g switch
    {
        Grade.Common => "일반", Grade.Uncommon => "고급", Grade.Rare => "희귀",
        Grade.Unique => "유니크", _ => "레전더리"
    };

    public static Color GradeColor(Grade g) => g switch
    {
        Grade.Common => Hex(0x9D9D9D),    // 회색
        Grade.Uncommon => Hex(0x3FCB4C),  // 초록색
        Grade.Rare => Hex(0x3D8BFF),      // 파란색
        Grade.Unique => Hex(0xE0A526),    // 황금색
        _ => Hex(0xF03E3E)                // 빨간색
    };

    static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

    // 장비 성능 = 기본 성능 + 등급 보너스 + 강화 보너스
    public static int Power(ItemStack s) => s == null ? 0 : s.def.category switch
    {
        ItemCategory.Weapon => s.def.value + 3 * (int)s.grade + s.plus,
        ItemCategory.Armor => s.def.value + 2 * (int)s.grade + s.plus,
        ItemCategory.Accessory => s.def.value + 6 * (int)s.grade + 3 * s.plus,
        _ => 0
    };

    public static string StatLine(ItemStack s) => s.def.category switch
    {
        ItemCategory.Weapon => $"공격력 +{Power(s)}",
        ItemCategory.Armor => $"방어력 +{Power(s)}",
        ItemCategory.Accessory => $"최대 체력 +{Power(s)}",
        _ => $"가치 {s.def.value}"
    };

    public static string CategoryName(ItemCategory c) => c switch
    {
        ItemCategory.Loot => "전리품", ItemCategory.Weapon => "무기", ItemCategory.Armor => "방어구", _ => "장신구"
    };
}
