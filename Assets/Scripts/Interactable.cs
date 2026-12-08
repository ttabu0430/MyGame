using System.Collections.Generic;
using UnityEngine;

// E키로 상호작용할 수 있는 지점. 처리는 StoryDirector(마을) / DungeonManager(던전)가 id로 분기한다.
public class Interactable : MonoBehaviour
{
    public static readonly List<Interactable> All = new List<Interactable>();

    public string id;
    public string prompt;
    public float radius = 2.5f;

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);
}
