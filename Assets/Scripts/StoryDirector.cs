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
    public Transform homeInsidePoint;  // 집 안 (문 앞)
    public Transform homeOutsidePoint; // 집 밖 (문 앞)
    public Transform shopInsidePoint;  // 무기점 안 (문 앞)
    public Transform shopOutsidePoint; // 무기점 밖 (문 앞)

    [Header("State")]
    public int gold = 50;
    public Stage stage = Stage.Intro;

    struct Line { public string speaker, text; public Action onShow; }

    public static StoryDirector Instance { get; private set; }

    readonly Queue<Line> lines = new Queue<Line>();
    Line current;
    bool inDialogue, busy, enteredDungeonOnce;
    public bool InDialogue => inDialogue;
    int deaths;
    bool leftHomeWithRelic;   // 검을 만든 뒤 처음 집을 나설 때 혼잣말 컷신을 봤는지
    bool heardPaper, gotPaper;   // 분수대 소녀에게 종이 이야기를 들었는지 / 사탕과 바꿔 받았는지
    bool metSmithWithSword;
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
        Inventory.Instance.Add(ItemDatabase.Get("sugarcane"), Grade.Common, 3); // 시작 소지품: 50G + 사탕수수 3개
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
            L(Me, "가진 거라곤 50G와 사탕수수 3개..."),
            L(Me, "검이라도 한 자루 사서 던전에서 돈을 벌어보자."));
        stage = Stage.FindSword;
        objective = "검을 구하자  (무기점 / 고물상)";
        busy = false;
        GameUI.Instance.ShowMoveHint();
    }

    void Interact(string id)
    {
        switch (id)
        {
            case "weaponshop": // 무기점 문 → 안으로
                StartCoroutine(MovePlayer(shopInsidePoint));
                break;

            case "shop_exit":
                StartCoroutine(MovePlayer(shopOutsidePoint));
                break;

            case "smith": // 무기점 주인: 검을 얻은 뒤부터 구매/판매/강화/제작
                if (stage == Stage.FindSword)
                {
                    StartCoroutine(Run(Say(
                        L("무기점 주인", "어서 오게. 제일 싼 검이 300G일세."),
                        L(Me, "(50G로는 어림도 없다...)"),
                        L(Me, "고물상이라면... 싸게 구할 수 있을지도 몰라.")),
                        () => objective = "고물상에서 검을 찾아보자"));
                }
                else if (stage == Stage.GoToDungeon)
                    StartCoroutine(SmithShop());
                else
                    StartCoroutine(Run(Say(L("무기점 주인", "돈이 생기면 다시 오게."))));
                break;

            case "farm":
                StartCoroutine(Run(Say(L(Me, "집 앞의 작은 밭이다. 지금은 아무것도 심겨 있지 않다."))));
                break;

            case "junkshop":
                if (stage == Stage.FindSword) StartCoroutine(JunkShopSequence());
                else StartCoroutine(Run(Say(L("고물상 주인", "또 왔나? 이제 거지한테 팔 건 없어."))));
                break;

            case "home_door": // 집 밖 문 → 집 안 (물건을 들고 처음 들어오면 컷신)
                if (stage == Stage.GoHome) StartCoroutine(HomeCutscene());
                else StartCoroutine(MovePlayer(homeInsidePoint));
                break;

            case "home_exit": // 집 안 문 → 집 밖
                if (stage == Stage.GoToDungeon && !leftHomeWithRelic) StartCoroutine(LeaveHomeCutscene());
                else
                    StartCoroutine(MovePlayer(homeOutsidePoint, () =>
                    {
                        if (stage == Stage.GoHome) objective = "집으로 돌아가 물건을 살펴보자";
                    }));
                break;

            case "home": // 집 안 탁자
                if (stage == Stage.GoHome) StartCoroutine(CraftSequence());
                else if (stage == Stage.GoToDungeon) StartCoroutine(Run(Say(L(Me, "낡은 탁자다. 이 위에서 유물이 처음으로 검을 토해냈지."))));
                else StartCoroutine(Run(Say(L(Me, "낡았지만 정든 내 집이다. 탁자 위엔 아무것도 없다."))));
                break;

            case "bed":
                StartCoroutine(Run(Say(L(Me, "삐걱거리는 침대다. ...지금은 잘 때가 아니야."))));
                break;

            case "nun":
                if (deaths == 0)
                    StartCoroutine(Run(Say(
                        L("수녀", "어서 오세요. 던전에서 쓰러진 분들은 이곳으로 모셔 와 치료해 드린답니다."),
                        L("수녀", "부디 그럴 일이 없기를 기도할게요."))));
                else
                    StartCoroutine(Run(Say(L("수녀", "몸은 좀 괜찮으세요? 쓰러지면 언제든 제가 모셔 올게요."))));
                break;

            case "kid_a":
                StartCoroutine(Run(Say(L("소년", "나도 크면 던전에 들어가서 보스를 잡을 거야!"))));
                break;

            case "kid_b":
                if (!gotPaper) StartCoroutine(Run(GirlPaperTalk()));
                else if (!Relic.Instance.oddsKnown)
                    StartCoroutine(Run(Say(L("소녀", "그 종이 읽었어? 무슨 내용이야? 보물 지도야?"))));
                else
                    StartCoroutine(Run(Say(
                        L("소녀", "분수에 동전을 던지면 소원이 이뤄진대!"),
                        L(Me, "(...던질 동전이 없다.)"))));
                break;

            case "kid_c":
                if (stage == Stage.Intro || stage == Stage.FindSword)
                    StartCoroutine(Run(Say(L("꼬마", "술래잡기 할 사람~? ...너무 느려 보여서 안 끼워 줄래!"))));
                else
                    StartCoroutine(Run(Say(L("꼬마", "등에 멘 거 뭐야? 고물 같아! 히히."))));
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

    // 물건을 들고 처음 집에 들어오면: 자동으로 탁자 앞까지 걸어가 물건을 올려놓는다
    IEnumerator HomeCutscene()
    {
        busy = true;
        yield return MovePlayer(homeInsidePoint);
        busy = true;
        objective = "";
        var room = devicePlaceSpot.parent;
        yield return WalkTo(room.TransformPoint(new Vector3(2f, 0, -1.0f)));
        yield return Face(room.forward);
        yield return CraftSequence();
    }

    // 컷신용: 주인공을 목표 지점까지 걷게 한다
    IEnumerator WalkTo(Vector3 target, float speed = 3.2f)
    {
        var cc = player.GetComponent<CharacterController>();
        for (float timeout = 0; timeout < 5f; timeout += Time.deltaTime)
        {
            var d = target - player.transform.position; d.y = 0;
            if (d.magnitude < 0.08f) break;
            player.transform.rotation = Quaternion.Slerp(player.transform.rotation, Quaternion.LookRotation(d), Time.deltaTime * 12f);
            cc.Move(d.normalized * Mathf.Min(speed * Time.deltaTime, d.magnitude) + Vector3.down * 0.01f);
            yield return null;
        }
    }

    IEnumerator Face(Vector3 dir, float dur = 0.2f)
    {
        dir.y = 0;
        var q0 = player.transform.rotation; var q1 = Quaternion.LookRotation(dir);
        for (float t = 0; t < 1f; t += Time.deltaTime / dur)
        {
            player.transform.rotation = Quaternion.Slerp(q0, q1, t);
            yield return null;
        }
        player.transform.rotation = q1;
    }

    // 검이 스쳐 날아갈 때 깜짝 놀라 뒤로 펄쩍 뛰며 덜덜 떤다
    IEnumerator Flinch(Vector3 swordDir)
    {
        var tr = player.transform;
        var body = tr.Find("Body");
        var cc = player.GetComponent<CharacterController>();
        FloatText(tr.position + Vector3.up * 2.4f, "!!", new Color(1f, 0.4f, 0.3f), 1.6f);
        var away = -tr.forward; away.y = 0; away.Normalize();
        Vector3 bodyBase = body ? body.localPosition : Vector3.zero;
        for (float t = 0; t < 1f; t += Time.deltaTime / 0.25f)
        {
            cc.Move(away * 2.4f * Time.deltaTime);
            if (body) body.localPosition = bodyBase + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.5f;
            yield return null;
        }
        for (float t = 0; t < 1.2f; t += Time.deltaTime)
        {
            if (body) body.localPosition = bodyBase + new Vector3(Mathf.Sin(t * 80f) * 0.06f * (1.2f - t), 0, 0);
            yield return null;
        }
        if (body) body.localPosition = bodyBase;
    }

    // 잠깐 떠 있는 글자 (효과음 대신)
    static void FloatText(Vector3 pos, string text, Color color, float life)
    {
        var go = new GameObject("FX_Text");
        go.transform.position = pos;
        var wl = go.AddComponent<WorldLabel>();
        wl.text = text; wl.height = 0f; wl.color = color;
        Destroy(go, life);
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
            L(Me, "넣을 만한 거라곤... 부엌에 굴러다니는 낡은 냄비 정도인가."),
            L(Narr, "(낡은 냄비를 입구에 넣어보았다.)"));

        // 냄비 투입 (손잡이 달린 납작한 원통)
        var pot = Dummy(PrimitiveType.Cylinder, player.transform.position + Vector3.up * 1.2f, new Vector3(0.4f, 0.13f, 0.4f), new Color(0.32f, 0.32f, 0.36f));
        Dummy(PrimitiveType.Cube, new Vector3(0.75f, 0.3f, 0), new Vector3(0.6f, 0.4f, 0.25f), new Color(0.2f, 0.15f, 0.1f), pot.transform);
        yield return MoveTo(pot.transform, deviceInput.position, pot.transform.localScale * 0.3f, 0.6f, local: false);
        Destroy(pot);

        // 물건이 흔들리며 빛남
        var basePos = device.position;
        for (float t = 0; t < 1.2f; t += Time.deltaTime)
        {
            corePulse = 1f + t * 3f;
            device.position = basePos + UnityEngine.Random.insideUnitSphere * 0.06f * (t + 0.3f);
            yield return null;
        }
        device.position = basePos;

        // 검이 "슉" 하고 튀어나와 벽에 박힌다
        Vector3 dir = deviceOutput.forward; dir.y = 0; dir.Normalize();
        Vector3 from = deviceOutput.position;
        Vector3 hitPoint = from + dir * 3f;
        float nearest = float.MaxValue;
        foreach (var h in Physics.RaycastAll(from, dir, 20f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.transform.IsChildOf(device) || h.transform.IsChildOf(player.transform)) continue;
            if (h.distance < nearest) { nearest = h.distance; hitPoint = h.point; }
        }
        const float bladeTip = 1.05f, embed = 0.35f; // 검 끝(로컬 z) / 벽에 박히는 깊이
        Vector3 stuckPos = hitPoint - dir * (bladeTip - embed);
        Quaternion stuckRot = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0, 0, 90);

        sword = MakeSword().transform;
        sword.rotation = stuckRot;
        if (deviceLight) deviceLight.intensity = 30f;
        FloatText(Vector3.Lerp(from, stuckPos, 0.5f) + Vector3.up * 0.6f, "슉—!", Color.white, 0.8f);
        StartCoroutine(Flinch(dir));
        for (float t = 0; t < 1f; t += Time.deltaTime / 0.12f)
        {
            sword.position = Vector3.Lerp(from, stuckPos, t);
            yield return null;
        }
        sword.position = stuckPos;
        FloatText(hitPoint + Vector3.up * 0.4f, "푹!", new Color(1f, 0.85f, 0.4f), 1f);
        if (deviceLight) deviceLight.intensity = 2f;
        corePulse = 0.3f;

        // 박힌 검이 부르르 떤다
        for (float t = 0; t < 0.7f; t += Time.deltaTime)
        {
            float a = Mathf.Sin(t * 70f) * 9f * (1f - t / 0.7f);
            sword.rotation = stuckRot * Quaternion.Euler(a, 0, 0);
            yield return null;
        }
        sword.rotation = stuckRot;

        yield return Say(
            L(Me, "히이이익?!"),
            L(Me, "주..죽을 뻔했잖아?!"),
            L(Narr, "(벽에 검 한 자루가 깊숙이 박혀 부르르 떨고 있다.)", () => cam.focus = sword),
            L(Me, "거, 검이... 튀어나왔다?!"),
            L(Me, "넣은 것과 전혀 다른 게 나오는 물건...?"),
            L(Me, "이건 평범한 고물이 아니야... '유물'이다!"),
            L(Me, "마물의 전리품이나 돈을 넣으면... 무기, 방어구, 장신구 같은 게 나올지도 몰라!"),
            L(Me, "이거라면... 던전에 갈 수 있어!"));

        // 벽으로 걸어가 검을 뽑는다
        yield return WalkTo(hitPoint - dir * 1.7f);
        yield return Face(dir);
        yield return Say(L(Narr, "(끄응... 벽에 박힌 검을 힘껏 뽑아냈다!)"));
        for (float t = 0; t < 0.4f; t += Time.deltaTime)
        {
            sword.position = stuckPos - dir * (t / 0.4f) * 0.4f + UnityEngine.Random.insideUnitSphere * 0.03f;
            yield return null;
        }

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
            L(Narr, "([Tab] 키로 인벤토리와 유물 창을 한 번에 열고, 아이템을 유물의 흡입구로 끌어다 넣은 뒤 [생성]을 누르면 새 아이템이 나온다.)"));

        stage = Stage.GoToDungeon;
        objective = "마을 북쪽의 던전으로 향하자";
        if (guard) StartCoroutine(MoveTo(guard, guardMoveTo.position, guard.localScale, 1f, local: false));
        busy = false;
    }

    IEnumerator EnterDungeonSequence(bool skipTalk = false)
    {
        busy = true;
        if (skipTalk) { }
        else if (!enteredDungeonOnce)
            yield return Say(
                L("경비병", "신입인가? 행운을 비네."),
                L(Narr, "던전 깊은 곳에서 마물의 기척이 느껴진다."),
                L(Me, "가보자. 이 유물과 함께라면...!"),
                L(Narr, "(마우스 왼쪽 클릭 또는 [J]: 공격 / 던전에서 인벤토리를 열면 시간이 느려진다)"));
        else
            yield return Say(L("경비병", "또 가나? 무리하지 말게."));
        enteredDungeonOnce = true;

        busy = false;
        yield return DungeonManager.Instance.Enter();
    }

    // 테스트용 [F4]: 프롤로그를 건너뛰고(검·유물 획득 상태로) 바로 던전 입장
    void SkipToDungeon()
    {
        StopAllCoroutines();
        lines.Clear();
        inDialogue = false;
        cam.focus = null;

        if (stage != Stage.GoToDungeon)
        {
            gold = 0;
            corePulse = 0.3f;
            device.SetParent(player.transform, true);
            device.localPosition = new Vector3(0, 1.4f, -0.55f);
            device.localRotation = Quaternion.identity;
            device.localScale = deviceScale * 0.45f;
            var label = device.GetComponent<WorldLabel>();
            if (label) label.text = "";

            if (sword) Destroy(sword.gameObject);
            sword = MakeSword().transform;
            sword.SetParent(player.transform, false);
            sword.localPosition = new Vector3(0.45f, 0.9f, 0.3f);
            sword.localRotation = Quaternion.Euler(70, 0, 0);
            if (Inventory.Instance.Weapon == null) Inventory.Instance.EquipNew(ItemDatabase.Get("short_sword"));
            if (!Relic.Instance.unlocked) Relic.Instance.Unlock();

            if (guard) guard.position = guardMoveTo.position;
            stage = Stage.GoToDungeon;
            objective = "마을 북쪽의 던전으로 향하자";
        }
        enteredDungeonOnce = true;
        GameUI.Instance.Toast("[F4] 프롤로그 건너뛰기", new Color(0.8f, 0.8f, 1f));
        StartCoroutine(EnterDungeonSequence(skipTalk: true));
    }

    IEnumerator SmithShop()
    {
        busy = true;
        if (!metSmithWithSword)
            yield return Say(
                L("무기점 주인", "자네, 그 검은 어디서 났나? 꽤 쓸만해 보이는데."),
                L("무기점 주인", "뭐, 상관없지. 사고, 팔고, 강화하고, 만들고... 필요한 게 있으면 말하게."));
        else
            yield return Say(L("무기점 주인", "어서 오게. 오늘은 뭘 도와줄까?"));
        metSmithWithSword = true;
        yield return ShopUI.Instance.Run();
        busy = false;
    }

    // 집 문 출입: 페이드 후 순간이동
    // 검을 만든 뒤 처음 집을 나설 때: 문 앞에 서서 등에 멘 유물을 돌아보며 혼잣말
    IEnumerator LeaveHomeCutscene()
    {
        leftHomeWithRelic = true;
        yield return MovePlayer(homeOutsidePoint);
        busy = true;
        player.canMove = false;
        yield return new WaitForSeconds(0.3f);
        // 뒤(등에 멘 유물) 쪽을 한 번 돌아봤다가 다시 앞을 본다
        var fwd = player.transform.forward;
        yield return Face(-fwd, 0.35f);
        FloatText(player.transform.position + Vector3.up * 2.4f, "?", new Color(1f, 0.9f, 0.4f), 1.2f);
        yield return new WaitForSeconds(0.5f);
        yield return Face(fwd, 0.3f);
        yield return Say(
            L(Me, "그나저나... 아무거나 넣어도 괜찮은 걸까?"),
            L(Me, "사용법이 궁금한걸."));
        busy = false;
    }

    IEnumerator MovePlayer(Transform to, Action then = null)
    {
        busy = true;
        yield return GameUI.Instance.Fade(1f, 0.25f);
        DungeonManager.Instance.Teleport(to.position, to.rotation);
        then?.Invoke();
        yield return GameUI.Instance.Fade(0f, 0.25f);
        busy = false;
    }

    // 던전에서 죽은 뒤 수도원 앞에서 깨어났을 때 (DungeonManager가 호출)
    public void OnRevived()
    {
        deaths++;
        if (deaths == 1)
            StartCoroutine(Run(Say(
                L("수녀", "정신이 드세요? 던전 입구에 쓰러져 계신 걸 모셔 왔어요."),
                L("수녀", "상처는 치료해 두었어요. 신의 가호가 함께하길."),
                L(Me, "(...살았다.)"))));
        else
            StartCoroutine(Run(Say(L("수녀", "또 오셨네요... 부디 무리하지 마세요."))));
    }

    // ───────── 대화 ─────────
    // 분수대 소녀: 고물상 쪽에서 날아온 읽을 수 없는 종이를 갖고 있다.
    // 사탕과 바꿔 준다 (사탕 = 유물에 사탕수수 3개). 종이를 유물에 넣으면 확률표가 된다.
    IEnumerator GirlPaperTalk()
    {
        var inv = Inventory.Instance;
        var candy = ItemDatabase.Get("candy");
        if (!heardPaper)
        {
            heardPaper = true;
            yield return Say(
                L("소녀", "있잖아, 아까 고물상 쪽에서 종이 한 장이 바람에 휙 날아왔어!"),
                L("소녀", "이상한 글씨가 잔뜩 써 있는데... 꼬불꼬불해서 하나도 못 읽겠어."),
                L(Me, "(처음 보는 문자다. 나도 전혀 못 읽겠다.)"),
                L(Me, "(...왠지 이 종이가 필요할 것 같다.)"),
                L("소녀", "갖고 싶어? 음~ 그럼 사탕이랑 바꿔 줄게!"),
                L(Me, "(사탕이라... 가진 거라곤 사탕수수 3개뿐인데.)"));
            if (Relic.Instance.unlocked && inv.CountOf(candy) == 0)
                yield return Say(L(Me, "(...이 유물에 사탕수수를 넣어 보면 어떨까?)"));
            if (inv.CountOf(candy) == 0) yield break;
        }
        if (inv.CountOf(candy) == 0)
        {
            yield return Say(L("소녀", "사탕 가져오면 종이 줄게~ 약속!"));
            yield break;
        }
        yield return Say(L("소녀", "와아, 사탕이다! 약속대로 이 종이 줄게!"));
        inv.Remove(candy, 1);
        if (!inv.Add(ItemDatabase.Get("odd_paper"), Grade.Common, 1))
        {
            inv.Add(candy, Grade.Common, 1);
            yield return Say(L(Me, "(가방이 꽉 찼다. 자리를 비우고 다시 오자.)"));
            yield break;
        }
        gotPaper = true;
        GameUI.Instance.Toast("읽을 수 없는 종이를 얻었다", new Color(0.93f, 0.86f, 0.66f));
        if (Relic.Instance.unlocked)
            yield return Say(
                L(Me, "(...처음 보는 문자다. 전혀 읽을 수 없다.)"),
                L(Me, "(어? 등에 멘 유물이 종이에 반응해서 웅웅거린다...?)"),
                L(Me, "(유물에 한번 넣어 볼까?)"));
        else
            yield return Say(
                L(Me, "(...처음 보는 문자다. 전혀 읽을 수 없다.)"),
                L(Me, "(일단 챙겨 두자.)"));
    }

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

    // 머리 위 표시 (퀘스트 ?/!, "대화 [F]")는 이름표와 같은 아래쪽 캔버스에 그려서
    // 체력바·유물 창·인벤토리 같은 UI가 항상 위에 오게 한다.
    WorldLabel promptLabel, questLabel;

    WorldLabel MakeMarker(string name, int size, Color color, bool box, bool outline)
    {
        var go = new GameObject(name);
        var wl = go.AddComponent<WorldLabel>();
        wl.fontSize = size; wl.color = color; wl.background = box; wl.outline = outline;
        wl.height = 0f; wl.maxDistance = 60f; wl.text = "";
        return wl;
    }

    void UpdateMarkers()
    {
        if (!promptLabel)
        {
            promptLabel = MakeMarker("PromptMarker", 26, Color.white, true, false);
            questLabel = MakeMarker("QuestMarker", 64, new Color(1f, 0.85f, 0.15f), false, true);
        }

        // 상호작용 안내: 가장 가까운 물체 머리 위에 "대화 [F]"
        bool showPrompt = nearest && !inDialogue && !busy && !GameUI.Paused && !(GameUI.Instance && GameUI.Instance.AnyWindowOpen) && !(DungeonManager.Instance && DungeonManager.Instance.Gathering);
        promptLabel.text = showPrompt ? $"{nearest.Verb}  <color=#ffd34d>[F]</color>" : "";
        if (showPrompt) promptLabel.transform.position = nearest.LabelPosition + Vector3.up * 0.3f;

        // 분수대 소녀 퀘스트 표시 (집에서 검을 만든 뒤부터):
        //   "?" = 아직 종이 이야기를 안 들음 / "!" = 사탕을 갖고 있어 교환(완료) 가능
        string mark = "";
        if (stage == Stage.GoToDungeon && !gotPaper)
        {
            if (Inventory.Instance.CountOf(ItemDatabase.Get("candy")) > 0) mark = "!";
            else if (!heardPaper) mark = "?";
        }
        var girl = mark != "" ? Interactable.All.Find(x => x.id == "kid_b") : null;
        questLabel.text = girl ? mark : "";
        if (girl) questLabel.transform.position = girl.LabelPosition + Vector3.up * (1.1f + Mathf.Sin(Time.time * 4f) * 0.15f);
    }

    void Update()
    {
        UpdateMarkers();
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

        // [F4] 테스트용 스킵: 마을에 있고, 던전 입장 중(층 선택 등)이 아닐 때
        var dm = DungeonManager.Instance;
        if (kb.f4Key.wasPressedThisFrame && dm && !dm.InDungeon && !dm.Transitioning && !(busy && stage == Stage.GoToDungeon))
        {
            SkipToDungeon();
            return;
        }

        if (inDialogue)
        {
            if (kb.spaceKey.wasPressedThisFrame || kb.fKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame) Next();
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
        bool farming = LootWindow.IsOpen || (DungeonManager.Instance && DungeonManager.Instance.Gathering);
        if (nearest && !farming && kb.fKey.wasPressedThisFrame) Interact(nearest.id);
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
    // 목표 바와 대화창만 OnGUI로 그린다 (머리 위 표시는 UpdateMarkers)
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
            GUI.Label(new Rect(r.xMax - fs * 9, r.yMax - fs * 1.8f, fs * 9, fs * 1.5f), "▼ Space / F", textStyle);
        }
    }
}
