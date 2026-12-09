# MyGame

탑뷰 3D 던전 게임 프로토타입. 평범한 주인공이 고물상에서 산 **유물**에 전리품을 넣어
무작위 장비를 뽑아내며 던전 1층을 공략한다. (그래픽은 모두 더미 도형)

📒 기획, 대사 대본, 진행 상황, 다음 할 일은 [docs/개발일지.md](docs/개발일지.md)에 정리되어 있다.

## 다른 컴퓨터에서 이어서 작업하기

1. **Unity 6000.4.0f1** 설치 (Unity Hub → Installs). 버전이 다르면 업그레이드 창이 뜰 수 있으니 같은 버전을 권장.
2. 저장소 받기
   ```
   git clone https://github.com/ttabu0430/MyGame.git
   ```
3. Unity Hub → **Add → Add project from disk** → 받은 `MyGame` 폴더 선택 후 열기.
   처음 열 때 `Library` 폴더를 새로 만드느라 몇 분 걸린다 (저장소에는 포함하지 않음).
4. `Assets/Scenes/Title.unity`를 열고 Play.

작업 후 올리기 / 다른 곳에서 받기:
```
git add -A
git commit -m "작업 내용"
git push
```
```
git pull
```
> 같은 파일(특히 `.unity` 씬)을 두 컴퓨터에서 동시에 고치면 합치기 어렵다. 작업 시작 전에 `git pull`, 끝나면 `git push`.

## 조작

| 키 | 동작 |
|---|---|
| WASD | 이동 |
| Shift | 달리기 |
| F | 상호작용 / 대사 넘기기 (Space, Enter도 가능) |
| Space | 대시 (이동 방향으로 짧게 돌진, 쿨타임 0.6초) / 대사 중에는 대사 넘기기 |
| I | 인벤토리 (던전에서 열면 시간이 느려짐) |
| Tab | 인벤토리 + 유물 창 함께 열기/닫기 |
| M | 던전 지도 (클리어한 구역 더블클릭 = 순간이동) |
| 마우스 왼쪽 / J | 공격 (던전) |
| ESC | 맨 위 창 닫기 / 일시정지 메뉴 |
| F1 | (테스트) 전리품 3개 지급 |
| F4 | (테스트) 프롤로그 건너뛰고 바로 던전 입장 |

## 구조

- 씬: `Title`(타이틀) → `Village`(마을 + 던전, 던전은 마을 씬의 먼 곳에 생성)
- `Assets/Scripts`
  - `StoryDirector.cs` — 스토리 진행, 대사, NPC 상호작용
  - `Items/` — 아이템 DB, 인벤토리, 유물(합성 확률)
  - `Dungeon/` — 넓은 맵 생성(구역 + 통로), 전투 구역 봉쇄, 파밍 요소
  - `Combat/` — 플레이어 능력치·공격, 마물, 드랍
  - `UI/` — 인벤토리, 유물 패널, M 지도, 일시정지 (런타임 생성)

- 입력은 New Input System만 사용 (`Keyboard.current` 등)
- 렌더 파이프라인: URP
