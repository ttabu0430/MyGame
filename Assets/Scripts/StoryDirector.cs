using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// 프롤로그 진행: 인트로 → 무기점(비쌈) → 고물상(수상한 물건 구매) → 집(검이 튀어나옴) → 던전 입구.
// UI는 전부 임시 OnGUI.
public class StoryDirector : MonoBehaviour
{
    public enum Stage { Intro, FindSword, GoHome, GoToDungeon }

    [Header("References")]
    public PlayerController player;
    public TopDownCamera cam;
    public Transform device;          // 수상한 물건
    public Transform deviceInput;     // 넣는 쪽
    public Transform deviceOutput;    // 나오는 쪽
    public Renderer deviceCore;
    public Light deviceLight;
    public Transform devicePlaceSpot; // 집 안 탁자 위
    public Transform guard;
    public Transform guardMoveTo;

    [Header("State")]
    public int gold = 50;
    public Stage stage = Stage.Intro;

    struct Line { public string speaker, text; public Action onShow; }

    public static StoryDirector Instance { get; private set; }

    readonly Queue<Line> lines = new Queue<Line>();
    Line current;
    bool inDialogue, busy, enteredDungeonOnce;
    string objective = "";
    Interactable nearest;
    Transform sword;
    Vector3 deviceScale;
    float corePulse = 0f;
    GUIStyle boxStyle, textStyle, nameStyle, hudStyle;

    static Line L(string speaker, string text, Action onShow = null) => new Line { speaker = speaker, text = text, onShow = onShow };
    const string Me = "주인공", Narr = "";

    void Awake() => Instance = this;

    // 던전 전환 등 외부 연출 중 조작 잠금
    public void Lock(bool locked) => busy = locked;
    public void SetObjective(string text) => objective = text;

    void Start()
    {
        deviceScale = device.localScale;
        Relic.Instance.Crafted += s => StartCoroutine(CraftFx(s));
        StartCoroutine(IntroSequence());
    }

    // UI에서 생성할 때 등에 진 유물이 빛나며 결과물이 튀어나와 주인공에게 들어간다
    IEnumerator CraftFx(ItemStack s)
    {
        float prev = corePulse;
        corePulse = 4f;
        var orb = Dummy(PrimitiveType.Sphere, deviceOutput.position, Vector3.one * 0.3f, s.def.color);
        Vector3 from = deviceOutput.position;
        for (float t = 0; t < 1f; t += Time.deltaTime / 0.6f)
        {
            var to = player.transform.position + Vector3.up * 1.2f;
            orb.transform.position = Vector3.Lerp(from, to, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 1.5f;
            yield return null;
        }
        Destroy(orb);
        corePulse = prev;
    }

    // ───────── 진행 ─────────
    IEnumerator IntroSequence()
    {
        busy = true;
        yield return new WaitForSeconds(0.5f);
        yield return Say(
            L(Narr, "던전이 있는 작은 마을."),
            L(Narr, "이 마을에 사는 주인공은... 평범하다."),
            L(Narr, "돈도 없고, 던전에 들어갈 능력도 없다."),
            L(Me, "남은 돈은 50G... 검이라도 한 자루 사서 던전에서 돈을 벌어보자."));
        stage = Stage.FindSword;
        objective = "검을 구하자  (무기점 / 고물상)";
        busy = false;
    }

    void Interact(string id)
    {
        switch (id)
        {
            case "weaponshop":
                if (stage == Stage.FindSword)
                {
                    StartCoroutine(Run(Say(
                        L("무기점 주인", "어서 오게. 제일 싼 검이 300G일세."),
                        L(Me, "(50G로는 어림도 없다...)"),
                        L(Me, "고물상이라면... 싸게 구할 수 있을지도 몰라.")),
                        () => objective = "고물상에서 검을 찾아보자"));
                }
                else if (stage == Stage.GoToDungeon)
                    StartCoroutine(Run(Say(L("무기점 주인", "자네, 그 검은 어디서 났나? 꽤 쓸만해 보이는데."))));
                else
                    StartCoroutine(Run(Say(L("무기점 주인", "돈이 생기면 다시 오게."))));
                break;

            case "junkshop":
                if (stage == Stage.FindSword) StartCoroutine(JunkShopSequence());
                else StartCoroutine(Run(Say(L("고물상 주인", "또 왔나? 이제 거지한테 팔 건 없어."))));
                break;

            case "home":
                if (stage == Stage.GoHome) StartCoroutine(CraftSequence());
                else StartCoroutine(Run(Say(L(Me, "낡았지만 정든 내 집이다."))));
                break;

            case "dungeon":
                if (stage == Stage.GoToDungeon) StartCoroutine(EnterDungeonSequence());
                else StartCoroutine(Run(Say(
                    L("경비병", "멈춰! 맨손으로 던전에 들어가겠다고?"),
                    L("경비병", "무기라도 챙겨 오게. 죽고 싶지 않으면."))));
                break;

            case "inn":
                StartCoroutine(Run(Say(L("여관 주인", "던전에서 돌아온 모험가들로 늘 북적이지. 자네도 언젠간 오겠지?"))));
                break;

            case "monastery":
                if (stage == Stage.GoToDungeon)
                    StartCoroutine(Run(Say(
                        L("수도사", "던전에 들어가는 이에게 신의 가호가 함께하길."),
                        L("수도사", "...그런데 등에 멘 그건 무엇인가? 묘한 기운이 느껴지는군."))));
                else
                    StartCoroutine(Run(Say(L("수도사", "조용히 해주게. 이곳은 기도하는 곳이라네."))));
                break;

            default: // 던전 안의 상자, 포털 등
                DungeonManager.Instance?.Interact(nearest);
                break;
        }
    }

    IEnumerator JunkShopSequence()
    {
        busy = true;
        yield return Say(
            L("고물상 주인", "어서 와. 뭘 찾나?"),
            L(Me, "검을... 싸게 살 수 있을까요? 가진 건 50G뿐이에요."),
            L("고물상 주인", "그 돈으로? 녹슨 칼날 하나도 못 사."),
            L(Narr, "(그때, 가게 구석의 이상한 물건이 눈에 들어온다...)", () => { cam.focus = device; corePulse = 1f; }),
            L(Narr, "한쪽은 무언가를 집어넣을 수 있는 입구, 반대쪽은 무언가가 나올 것 같은 출구."),
            L(Me, "...저건 얼마예요?"),
            L("고물상 주인", "그거? 아무도 안 사가는 고물이야. 가진 거 다 내면 주지."),
            L(Narr, "(홀린 듯이, 전 재산 50G를 내밀었다.)", () => gold = 0));

        // 물건을 등에 짊어진다
        cam.focus = null;
        corePulse = 0.3f;
        device.SetParent(player.transform, true);
        yield return MoveTo(device, new Vector3(0, 1.4f, -0.55f), deviceScale * 0.45f, 0.5f, local: true);

        stage = Stage.GoHome;
        objective = "집으로 돌아가 물건을 살펴보자";
        busy = false;
    }

    IEnumerator CraftSequence()
    {
        busy = true;
        player.canMove = false;

        device.SetParent(null, true);
        yield return MoveTo(device, devicePlaceSpot.position, deviceScale, 0.5f, local: false);
        device.rotation = devicePlaceSpot.rotation;
        cam.focus = device;

        yield return Say(
            L(Me, "대체 뭐에 쓰는 물건이지..."),
            L(Me, "주머니에 남은 건... 고물상 바닥에서 주운 녹슨 못 하나."),
            L(Narr, "(녹슨 못을 입구에 넣어보았다.)"));

        // 못 투입
        var nail = Dummy(PrimitiveType.Cylinder, player.transform.position + Vector3.up * 1.2f, new Vector3(0.08f, 0.2f, 0.08f), new Color(0.45f, 0.3f, 0.2f));
        yield return MoveTo(nail.transform, deviceInput.position, nail.transform.localScale * 0.5f, 0.6f, local: false);
        Destroy(nail);

        // 물건이 흔들리며 빛남
        var basePos = device.position;
        for (float t = 0; t < 1.2f; t += Time.deltaTime)
        {
            corePulse = 1f + t * 3f;
            device.position = basePos + UnityEngine.Random.insideUnitSphere * 0.06f * (t + 0.3f);
            yield return null;
        }
        device.position = basePos;

        // 검이 튀어나옴
        sword = MakeSword().transform;
        Vector3 from = deviceOutput.position;
        Vector3 to = from + deviceOutput.forward * 2.5f;
        to.y = 0.15f;
        if (deviceLight) deviceLight.intensity = 30f;
        for (float t = 0; t < 1f; t += Time.deltaTime / 0.7f)
        {
            sword.position = Vector3.Lerp(from, to, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 2.5f;
            sword.rotation = Quaternion.Euler(t * 720f, 0, 0);
            if (deviceLight) deviceLight.intensity = Mathf.Lerp(30f, 2f, t);
            yield return null;
        }
        sword.position = to;
        sword.rotation = Quaternion.Euler(90, 30, 0);
        corePulse = 0.3f;
        cam.focus = sword;

        yield return Say(
            L(Me, "거, 검이... 튀어나왔다?!"),
            L(Me, "넣은 것과 전혀 다른 게 나오는 물건...?"),
            L(Me, "이건 평범한 고물이 아니야... '유물'이다!"),
            L(Me, "마물의 전리품이나 돈을 넣으면... 무기, 방어구, 장신구 같은 게 나올지도 몰라!"),
            L(Me, "이거라면... 던전에 갈 수 있어!"));

        // 검 장착
        sword.SetParent(player.transform, true);
        yield return MoveTo(sword, new Vector3(0.45f, 0.9f, 0.3f), sword.localScale, 0.35f, local: true);
        sword.localRotation = Quaternion.Euler(70, 0, 0);
        Inventory.Instance.EquipNew(ItemDatabase.Get("short_sword"));

        // 유물은 집에 두지 않고 다시 짊어진다 (던전에서 즉석 생성용)
        cam.focus = null;
        device.SetParent(player.transform, true);
        yield return MoveTo(device, new Vector3(0, 1.4f, -0.55f), deviceScale * 0.45f, 0.5f, local: true);
        var label = device.GetComponent<WorldLabel>();
        if (label) label.text = "";
        Relic.Instance.Unlock();

        yield return Say(
            L(Me, "이 유물만 있으면, 던전 안에서도 바로바로 장비를 만들어낼 수 있겠어."),
            L(Narr, "(화면 오른쪽에 [유물] 메뉴가 열렸다.)"),
            L(Narr, "([I] 키로 인벤토리를 열고, 아이템을 유물의 흡입구로 끌어다 넣은 뒤 [생성]을 누르면 새 아이템이 나온다.)"));

        stage = Stage.GoToDungeon;
        objective = "마을 북쪽의 던전으로 향하자";
        if (guard) StartCoroutine(MoveTo(guard, guardMoveTo.position, guard.localScale, 1f, local: false));
        busy = false;
    }

    IEnumerator EnterDungeonSequence()
    {
        busy = true;
        if (!enteredDungeonOnce)
            yield return Say(
                L("경비병", "신입인가? 행운을 비네."),
                L(Narr, "던전 깊은 곳에서 마물의 기척이 느껴진다."),
                L(Me, "가보자. 이 유물과 함께라면...!"),
                L(Narr, "(마우스 왼쪽 클릭 또는 [J]: 공격 / 던전에서 인벤토리를 열면 시간이 느려진다)"));
        else
            yield return Say(L("경비병", "또 가나? 무리하지 말게."));
        enteredDungeonOnce = true;

        // 층 선택 (닫으면 입장 취소)
        int floor = 0;
        yield return GameUI.Instance.ChooseFloor(f => floor = f);
        busy = false;
        if (floor <= 0) yield break;
        yield return DungeonManager.Instance.Enter(floor);
    }

    // ───────── 대화 ─────────
    IEnumerator Say(params Line[] ls)
    {
        foreach (var l in ls) lines.Enqueue(l);
        inDialogue = true;
        Next();
        yield return new WaitUntil(() => !inDialogue);
    }

    IEnumerator Run(IEnumerator routine, Action then = null)
    {
        busy = true;
        yield return routine;
        then?.Invoke();
        busy = false;
    }

    void Next()
    {
        if (lines.Count > 0)
        {
            current = lines.Dequeue();
            current.onShow?.Invoke();
        }
        else inDialogue = false;
    }

    void Update()
    {
        if (GameUI.Paused) return;
        player.canMove = !busy && !inDialogue;

        if (deviceCore)
        {
            float e = corePulse * (0.6f + 0.4f * Mathf.Sin(Time.time * 4f));
            deviceCore.material.SetColor("_EmissionColor", new Color(0.7f, 0.3f, 1f) * (0.5f + e * 3f));
            if (deviceLight && !busy) deviceLight.intensity = 1f + e * 2f;
        }

        var kb = Keyboard.current;
        if (kb == null) return;

        if (inDialogue)
        {
            if (kb.spaceKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame) Next();
            return;
        }

        nearest = null;
        if (busy) return;
        float best = float.MaxValue;
        foreach (var it in Interactable.All)
        {
            if (!it || !it.isActiveAndEnabled) continue;
            var d = Vector3.Distance(Flat(it.transform.position), Flat(player.transform.position));
            if (d < it.radius && d < best) { best = d; nearest = it; }
        }
        if (nearest && kb.eKey.wasPressedThisFrame) Interact(nearest.id);
    }

    // ───────── 유틸 ─────────
    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

    IEnumerator MoveTo(Transform tr, Vector3 pos, Vector3 scale, float dur, bool local)
    {
        Vector3 p0 = local ? tr.localPosition : tr.position, s0 = tr.localScale;
        for (float t = 0; t < 1f; t += Time.deltaTime / dur)
        {
            var k = Mathf.SmoothStep(0, 1, t);
            if (local) tr.localPosition = Vector3.Lerp(p0, pos, k); else tr.position = Vector3.Lerp(p0, pos, k);
            tr.localScale = Vector3.Lerp(s0, scale, k);
            yield return null;
        }
        if (local) tr.localPosition = pos; else tr.position = pos;
        tr.localScale = scale;
    }

    static GameObject Dummy(PrimitiveType type, Vector3 pos, Vector3 scale, Color color, Transform parent = null)
    {
        var go = GameObject.CreatePrimitive(type);
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().material.color = color;
        return go;
    }

    static GameObject MakeSword()
    {
        var root = new GameObject("Sword");
        Dummy(PrimitiveType.Cube, new Vector3(0, 0, 0.55f), new Vector3(0.12f, 0.04f, 1.0f), new Color(0.85f, 0.88f, 0.95f), root.transform);
        Dummy(PrimitiveType.Cube, new Vector3(0, 0, 0f), new Vector3(0.45f, 0.08f, 0.08f), new Color(0.8f, 0.65f, 0.2f), root.transform);
        Dummy(PrimitiveType.Cube, new Vector3(0, 0, -0.2f), new Vector3(0.08f, 0.08f, 0.32f), new Color(0.35f, 0.2f, 0.1f), root.transform);
        return root;
    }

    // ───────── 임시 UI ─────────
    void OnGUI()
    {
        // OnGUI는 uGUI보다 위에 그려지므로 일시정지 메뉴를 가리지 않게 숨긴다
        if (GameUI.Paused) return;
        if (boxStyle == null)
        {
            boxStyle = new GUIStyle(GUI.skin.box);
            textStyle = new GUIStyle(GUI.skin.label) { wordWrap = true };
            nameStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
            nameStyle.normal.textColor = new Color(1f, 0.85f, 0.4f);
            hudStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
        }
        int fs = Mathf.Max(14, Screen.height / 34);
        textStyle.fontSize = nameStyle.fontSize = hudStyle.fontSize = fs;
        float W = Screen.width, H = Screen.height;

        // 목표 (소지금은 인벤토리 창 아래에 표시)
        if (!string.IsNullOrEmpty(objective))
        {
            var r = new Rect(W / 2 - fs * 12, 12, fs * 24, fs * 1.8f);
            GUI.Box(r, GUIContent.none);
            GUI.Label(new Rect(r.x, r.y + fs * 0.3f, r.width, r.height), "▶ " + objective, new GUIStyle(hudStyle) { alignment = TextAnchor.UpperCenter });
        }

        // 상호작용 안내
        if (nearest && !inDialogue)
        {
            var r = new Rect(W / 2 - fs * 8, H * 0.72f, fs * 16, fs * 1.8f);
            GUI.Box(r, GUIContent.none);
            GUI.Label(new Rect(r.x, r.y + fs * 0.3f, r.width, r.height), $"[E] {nearest.prompt}", new GUIStyle(hudStyle) { alignment = TextAnchor.UpperCenter });
        }

        // 대화창
        if (inDialogue)
        {
            var r = new Rect(W * 0.1f, H * 0.74f, W * 0.8f, H * 0.22f);
            GUI.Box(r, GUIContent.none); GUI.Box(r, GUIContent.none);
            float y = r.y + fs * 0.6f;
            if (!string.IsNullOrEmpty(current.speaker))
            {
                GUI.Label(new Rect(r.x + fs, y, r.width, fs * 1.5f), current.speaker, nameStyle);
                y += fs * 1.6f;
            }
            GUI.Label(new Rect(r.x + fs, y, r.width - fs * 2, r.height - (y - r.y)), current.text, textStyle);
            GUI.Label(new Rect(r.xMax - fs * 7, r.yMax - fs * 1.8f, fs * 7, fs * 1.5f), "▼ Space", textStyle);
        }
    }
}
