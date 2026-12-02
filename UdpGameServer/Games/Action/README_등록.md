# 4조(액션·이동) UDP 게임 서버 — 통합 담당용 등록 안내

4조 미니게임 6개의 서버 규칙은 이 폴더(`UdpGameServer/Games/Action/`)에 있고,
게임·액션 번호는 `Assets/Scripts/Net/UdpServer/ActionProtocol.cs`(서버와 Unity 가 같이 컴파일, 2조 `BrainProtocol.cs` 와 같은 방식)에 있습니다.

공용 파일은 4조 브랜치에서 **csproj 한 줄(아래 1번)만** 고쳤습니다 — 이 줄이 없으면 이 폴더의 규칙 파일이 `ActionProtocol` 을 못 찾아 서버 빌드가 깨지기 때문입니다.
그 줄만으로는 서버가 4조 게임을 고르지 않으므로 1·2·3조 동작은 그대로입니다. **아래 2·3번 줄을 넣어야 서버가 4조 게임을 고릅니다.**
(4조 담당이 로컬에 이 줄들을 넣고 `dotnet build` · 4조 씬 빌드 `-hostserver`/`-udpjoin -autoplay` 로 6개 게임을 끝까지 확인했습니다.)

| 게임 | 번호 | 서버 규칙 | 서버가 하는 일 |
|---|---|---|---|
| 100층 도전 | 16 | `StairsRules` | 같은 시드로 계단을 만들어 한 칸씩·계단 방향대로 오르는지, 헛디딤이 정말 틀린 방향인지 검사, 100층 먼저 도착 판정 (120초 초과 → 높이, 같으면 추첨) |
| 방향키 입력 대결 | 17 | `ArrowRules` | 줄·칸이 한 칸씩 오르는지, 실수면 칸 0 인지 검사, 7줄 먼저 완료 판정 (120초 초과 → 진행, 같으면 추첨) |
| 표창 막기 | 18 | `ShurikenRules` | 같은 시드로 표창 일정을 만들어 쳐냄·맞음 시각과 남은 목숨 검사, 버티기 판정 (마지막 표창 + 5초 → 쳐낸 수 → 목숨 → 추첨) |
| 죽림고수 | 19 | `BambooRules` | **판정 시각을 서버가 맡음** (탈락 후 0.5초 대기), 목숨·무적 시간·버틴 시간(1초 넘게 다르면 서버 값)·창 발사 순서·위치 범위 검사 |
| 스네이크 대결 | 20 | `SnakeRules` | **판을 서버가 진행**: 0.11초마다 틱(두 뱀 방향) 전송, 이동·사과·충돌 계산, 충돌·60초 종료 판정 |
| 리듬 대결 | 21 | `RhythmRules` | 같은 시드로 채보를 만들어 노트 번호·중복·등급·오차·너무 이른 판정 검사, 점수·최대 콤보를 서버가 직접 셈 (다르면 서버 값), 곡 끝 + 8초에 Final 이 없으면 서버 값으로 판정 |

## 1. `UdpGameServer/UdpGameServer.csproj` — 공유 파일 한 줄 (BrainProtocol.cs 줄 아래) — **4조 브랜치에 이미 들어 있음**

```xml
    <Compile Include="..\Assets\Scripts\Net\UdpServer\ActionProtocol.cs" Link="Shared\ActionProtocol.cs" />
```

## 2. `Assets/Scripts/Net/UdpServer/BoardProtocol.cs` — `ServerGames`

```csharp
        public static readonly int[] Groups = { 1, 2, 3, 4 };

        public static int[] Of(int group) => group == 1 ? Reaction1.Games : group == 2 ? BrainProtocol.Games : group == 3 ? Board3.Games : group == 4 ? ActionProtocol.Games : new int[0];
```

## 3. `UdpGameServer/Games/RoundRules.cs`

`RoundRules.Create` 의 `Board3.Yacht => new YachtRules(host),` 아래:

```csharp
            ActionProtocol.StairsIndex => new StairsRules(host),
            ActionProtocol.ArrowsIndex => new ArrowRules(host),
            ActionProtocol.ShurikenIndex => new ShurikenRules(host),
            ActionProtocol.BambooIndex => new BambooRules(host),
            ActionProtocol.SnakeIndex => new SnakeRules(host),
            ActionProtocol.RhythmIndex => new RhythmRules(host),
```

`Catalog.Name` 의 `Board3.Yacht => "야추 다이스",` 아래:

```csharp
            ActionProtocol.StairsIndex => "100층 도전",
            ActionProtocol.ArrowsIndex => "방향키 입력 대결",
            ActionProtocol.ShurikenIndex => "표창 막기",
            ActionProtocol.BambooIndex => "죽림고수",
            ActionProtocol.SnakeIndex => "스네이크 대결",
            ActionProtocol.RhythmIndex => "리듬 대결",
```

`Catalog.GroupName`:

```csharp
        public static string GroupName(int group) => group == 1 ? "1조 반응·연타" : group == 2 ? "2조 두뇌·관찰" : group == 3 ? "3조 보드·턴제" : group == 4 ? "4조 액션·이동" : group + "조";
```

## 4. (선택) `Assets/Editor/BuildTool.cs` — 4조 씬 테스트 빌드 메뉴 (`BuildGroup3` 아래)

```csharp
        /// <summary>4조 test build: only the Group4_Action minigames, for the UDP game server (UdpGameServer/).</summary>
        [MenuItem("MiniParty/Build/Windows - 4조 씬 (UDP 서버 테스트)")]
        public static void BuildGroup4() =>
            Build("Assets/Scenes/Groups/Group4_Action.unity", "Builds/MiniParty_Group4", ServerReadme("4조 (액션·이동)",
                "100층 도전, 방향키 입력 대결, 표창 막기, 죽림고수, 스네이크 대결, 리듬 대결"));
```

## 5. (선택, 안전장치) `Assets/Scripts/Net/UdpServer/UdpServerLink.cs` — `CheckRegistry` 의 `expected` 목록 끝

```csharp
                (ActionProtocol.StairsIndex, typeof(StairsGame)), (ActionProtocol.ArrowsIndex, typeof(ArrowGame)),
                (ActionProtocol.ShurikenIndex, typeof(ShurikenGame)), (ActionProtocol.BambooIndex, typeof(BambooGame)),
                (ActionProtocol.SnakeIndex, typeof(SnakeGame)), (ActionProtocol.RhythmIndex, typeof(RhythmGame)),
```

(4조 테스트에서는 넣지 않았습니다. 넣으면 게임 순서가 바뀌었을 때 접속 단계에서 바로 알 수 있습니다.)

## 확인 방법

```
cd UdpGameServer
dotnet build
dotnet run -- 7780 --game 20        # 16~21 중 한 게임만 (예: 20 = 스네이크)
```

4조 씬 빌드 두 개를 `MiniParty.exe -udpjoin 127.0.0.1:7780 -autoplay` 로 띄우면 CPU 끼리 서버를 거쳐 대전합니다.
서버 터미널에 `ROUND n … 승자 P…`, 탈락·충돌·거절 로그가 찍힙니다.

## 클라이언트 수정 (4조 폴더 안)

- `SnakeGame.cs`: 방장이 아닐 때(UDP 서버 모드 · P2P 손님) 이 PC 의 CPU 뱀이 틱마다 방향(`ActDir`)을 보내도록 함.
  예전에는 CPU 방향을 방장만 계산해서, 서버 모드에서 `-autoplay` CPU 뱀이 직진만 하다 벽에 부딪혔음.
  혼자 하는 CPU 대전·방장·사람 플레이는 그대로.
