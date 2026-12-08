# CLAUDE.md

이 저장소에서 작업하는 Claude를 위한 안내. 게임 기획·대사·진행 상황은 `docs/개발일지.md`에 있으니 먼저 읽을 것.

## 사용자와 소통
- **사용자는 영어를 모른다.** 답변, 요약, 질문 창, 버튼, 작업 목록까지 사용자에게 보이는 모든 글은 한국어로 쓴다.
- 커밋 메시지도 한국어.

## 게임 방향 (지킬 것)
- 핵심 재미는 **유물에 재료를 넣어 무작위 아이템을 뽑는 도파민**이다.
- 레벨, 직업, 경험치 같은 RPG 성장 요소는 넣지 않는다 (사용자가 직접 거절함). 성장은 유물을 통해서만.
- 수도원은 대사만 있는 건물로 유지한다.
- 유물 패널에는 항상 확률을 표시한다 (확률형 아이템 정보 공개 대비).

## 프로젝트
- Unity **6000.4.0f1**, URP. 그래픽은 기본 도형(더미).
- 입력은 New Input System만 (`activeInputHandler: 1`). `UnityEngine.Input`은 예외가 나므로 `Keyboard.current`, `Mouse.current`를 null 체크 후 사용.
- 씬: `Title` → `Village`. 던전은 별도 씬이 아니라 Village 씬의 먼 곳(원점 (0,0,300))에 생성하고 플레이어를 순간이동시킨다 (저장 기능이 없어 씬 전환 시 데이터 유실을 피하려고).
- UI는 전부 런타임에 코드로 생성 (`UIKit.cs`의 `MakeCanvas`/`MakeRect`/`Img`/`Txt`/`MakeButton`/`Window`). 레거시 `Text` 사용.
- 창 관리: `GameUI`의 창 스택. ESC는 맨 위 창을 닫고, 없으면 일시정지.
- `StoryDirector`의 대사/HUD는 OnGUI, 나머지 UI는 uGUI. OnGUI는 uGUI 위에 그려지므로 일시정지 중엔 OnGUI를 숨긴다.

### 주요 스크립트 (`Assets/Scripts`)
- `StoryDirector.cs` — 스토리 단계, 대사(`Say`/`L`), NPC 상호작용(`Interact(id)`), 소지금(`gold`)
- `Items/ItemDatabase.cs` — 아이템 정의, 등급, 능력치 공식 / `Inventory.cs` / `Relic.cs`(합성 확률)
- `Dungeon/DungeonManager.cs` — 층 생성(5x5, 10층), 방 이동, 포털, 층 해금(`UnlockedFloor`, `ClearedFloor`)
- `Dungeon/RoomController.cs` — 방 프리팹 루트, 4방향 문(`doors[0..3]` = 북/동/남/서), 출구 판정은 **현재 방에서만**
- `Combat/` — `PlayerStats`, `PlayerCombat`, `Enemy`(층 배율 `mult`), `ItemPickup`
- `UI/` — `GameUI`, `MinimapUI`, `SlotView`, `TitleScreen`, `UIKit`

## Unity 에디터 작업 (unity-mcp)
- `Unity_RunCommand` 코드는 `internal class CommandScript : IRunCommand`로 작성.
- `System.Reflection` 사용 불가. 게임 타입은 직접 참조 가능, private 메서드는 `SendMessage`로 호출.
- `HashSet` 등 일부 타입은 ISet 참조 오류로 컴파일 안 될 수 있음 → `.Count` 정도만 쓰거나 피한다.
- `GameObject.Find`는 비활성 오브젝트를 못 찾음 → 부모의 `transform.Find` 사용.
- 플레이 모드 테스트 시 `Application.runInBackground = true` 설정 (안 하면 에디터가 백그라운드일 때 프레임이 안 돈다). 백그라운드에서는 게임 시간이 실제보다 느리게 흐른다.
- `Unity_Camera_Capture` 실패 시 Error Pause가 걸릴 수 있음 → `EditorApplication.isPaused = false`. 화면 확인은 `ScreenCapture.CaptureScreenshot(경로)` 후 이미지를 읽는 쪽이 안정적.
- Unity AI 구독이 없어 `NoSubscription` 로그가 뜨는데 무시해도 된다.
- 스크립트 수정 후 `AssetDatabase.Refresh()`로 컴파일하고 `Unity_GetConsoleLogs`(error)로 확인.
- 씬을 수정했으면 `EditorSceneManager.SaveScene`으로 저장.
- 테스트 스크립트는 없음. 플레이 모드에서 코드로 진행(인트로 건너뛰기: `StoryDirector.Instance.SendMessage("Next")` 반복, `stage = GoToDungeon`)해서 확인한다.
