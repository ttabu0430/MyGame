using System.Collections.Generic;
using UnityEngine;

// F키로 상호작용할 수 있는 지점. 처리는 StoryDirector(마을) / DungeonManager(던전)가 id로 분기한다.
// 가까이 가면 anchor(없으면 자기 자신) 위에 "대화 [F]" 같은 안내가 뜬다.
public class Interactable : MonoBehaviour
{
    public static readonly List<Interactable> All = new List<Interactable>();

    public string id;
    public string prompt;
    public float radius = 2.5f;

    [Header("머리 위 안내")]
    public string verb;               // 비우면 id로 자동 (대화, 들어가기, 열기 ...)
    public Transform anchor;          // 안내를 띄울 물체 (NPC, 문 등). 비우면 자기 위치
    public float labelHeight = 2.0f;  // anchor에 이름표가 있으면 그 위에 자동으로 띄움

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    public string Verb => !string.IsNullOrEmpty(verb) ? verb : id switch
    {
        "home_door" => "들어가기",
        "home_exit" or "shop_exit" => "나가기",
        "home" or "bed" or "farm" => "살펴보기",
        "weaponshop" => "들어가기",
        "chest" => "열기",
        "corpse" => "뒤지기",
        "portal_home" => "이동",
        _ => "대화",
    };

    public Vector3 LabelPosition
    {
        get
        {
            var a = anchor ? anchor : transform;
            var nameTag = a.GetComponent<WorldLabel>();
            float h = nameTag && !string.IsNullOrEmpty(nameTag.text) ? nameTag.height + 0.6f : labelHeight;
            return a.position + Vector3.up * h;
        }
    }
}
