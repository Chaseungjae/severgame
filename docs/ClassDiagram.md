# 미니게임 파티 — 전체 클래스 다이어그램

> 게임 서버 프로그래밍 최종 보고서 첨부 자료입니다. GitHub에서 열면 Mermaid 다이어그램이 그림으로 보입니다.
> C# 타입은 약 150개(중첩 타입 포함)이고, 프로젝트는 세 부분으로 나뉩니다.
>
> | 영역 | 위치 | 설명 |
> |---|---|---|
> | 서버 | `UdpGameServer/` | .NET 9 C# 콘솔 앱. UDP 소켓을 직접 만들고, 방을 배정하고, 22종 규칙으로 판정합니다 |
> | 공유 | `Assets/Scripts/Net/UdpServer/*Protocol.cs` | 서버와 Unity가 **같은 파일**을 컴파일합니다 (신뢰성 계층, 게임·액션 번호) |
> | 클라이언트 | `Assets/Scripts/` | Unity 6.3 C#. 진행 흐름, 22개 미니게임, 네트워크 세션 |
>
> 범례: `<|--` 상속/구현, `-->` 보유/사용, `..>` 생성/의존

---

## 1. 전체 구조 (패키지 단위)

```mermaid
flowchart LR
  subgraph Client["Unity 클라이언트 (Assets/Scripts)"]
    Flow["Flow<br/>Bootstrap · GameManager · LobbyScreen · RoundIntro · PodiumSequence"]
    Mini["MiniGames<br/>MiniGameBase · MiniGameRegistry · 22개 게임"]
    Net["Net<br/>NetSession · UdpServerLink · LocalUdpServer · DevArgs"]
    Core["Core<br/>PlayerData · HpHud · CharacterView · UIKit · Juice · Tween"]
  end
  subgraph Shared["공유 (서버 + Unity 같이 컴파일)"]
    Proto["UdpProtocol.cs<br/>UdpWire · ReliableChannel"]
    Ids["BoardProtocol · BrainProtocol · ActionProtocol<br/>게임·액션 번호, 문제/판 생성"]
  end
  subgraph Server["UdpGameServer (.NET 9 콘솔)"]
    GS["Program · GameServer · Client"]
    RM["Room : IRoundHost"]
    RR["RoundRules + Games/*Rules (22종)"]
  end
  Flow --> Mini --> Net
  Flow --> Core
  Net --> Proto
  Mini --> Ids
  GS --> Proto
  GS --> RM --> RR --> Ids
  Net <-. "UDP 소켓 (R|seq|MSG|...)" .-> GS
```

---

## 2. 서버 (UdpGameServer)

```mermaid
classDiagram
  direction TB
  class Program {
    +Main(args) int
  }
  class ServerOptions {
    +Port int
    +Bind IPAddress
    +Groups int[]
    +ForcedGame int
    +FixedDamage int
    +LossPercent int
    +Public IPAddress
    +Quiet bool
  }
  class Log {
    +Line(text)$
  }
  class GameServer {
    -socket Socket
    -clients Dictionary~IPEndPoint,Client~
    -rooms Dictionary~string,Room~
    +Run() int
    -HandlePacket(from, packet)
    -HandleBody(client, body)
    -Join(client, room, groups)
    +Send(client, Msg)
    +SendRaw(data, to)
  }
  class Client {
    +EndPoint IPEndPoint
    +Channel ReliableChannel
    +Room Room
    +Index int
  }
  class Msg {
    <<struct>>
    +Type WireMsg
    +A B C D int
    +F float
    +TryParse(body, out msg)$ bool
    +Format() string
  }
  class IRoundHost {
    <<interface>>
    +Broadcast(kind, a, f)
    +SendAs(player, kind, a, f)
    +Declare(winner, reason)
    +Note(text)
    +Rng Random
    +Seed int
    +Now double
  }
  class Room {
    -slots Client[2]
    -hp int[2]
    -rules RoundRules
    -phase Phase
    +Add(client) int
    +Remove(client)
    +OnMessage(p, Msg)
    +Tick(dt)
    +Declare(winner, reason)
    +ForEach(action)
  }
  class Phase {
    <<enumeration>>
  }
  class RoundRules {
    <<abstract>>
    #Host IRoundHost
    #Elapsed double
    +Create(game, host)$ RoundRules
    +Begin()
    +Tick(dt)
    #OnTick(dt)
    +OnPlayerAction(p, kind, ref a, ref f, out why)* Verdict
    #Win(p, reason)
  }
  class Verdict {
    <<enumeration>>
    Relay
    Consumed
    Reject
  }
  class Catalog {
    <<static>>
    +Name(index) string
    +GroupName(group) string
    +IsServerGame(index) bool
    +Countdown(index) double
    +ParseGroups(text) int[]
    +GamesOf(groups) List~int~
  }
  class BrainLog { <<static>> 2조 액션 문구 }
  class GameLog {
    <<static>>
    +Action(game, kind, a, f)$ string
    +Server(game, kind, player, a, f)$ string
    +IsFrequent(game, kind)$ bool
  }
  class RateLimit
  class SurvivalJudge

  Program ..> ServerOptions : 명령줄 → 옵션
  Program ..> GameServer : new
  GameServer "1" --> "*" Client
  GameServer "1" --> "*" Room
  GameServer ..> Log
  Client --> ReliableChannel
  Client --> Room
  Room "1" --> "2" Client
  IRoundHost <|.. Room
  Room --> RoundRules
  Room ..> Catalog : 게임 이름 · 덱
  Room ..> RoundRules : Create(game)
  Room --> Phase
  Room ..> Msg
  RoundRules --> IRoundHost : Host
  RoundRules ..> Verdict

  %% 1조 Reaction
  RoundRules <|-- SpaceTugRules
  RoundRules <|-- CpsRules
  RoundRules <|-- F1ReactionRules
  RoundRules <|-- AimRules
  RoundRules <|-- StackRules
  RoundRules <|-- TimingRules
  SpaceTugRules --> RateLimit
  CpsRules --> RateLimit
  StackRules --> SurvivalJudge
  TimingRules --> SurvivalJudge
  %% 2조 Brain
  RoundRules <|-- OneToFiftyRules
  RoundRules <|-- BallCountRules
  RoundRules <|-- ColorRules
  RoundRules <|-- MemoryRules
  RoundRules <|-- TenSecondsRules
  Room ..> GameLog : 터미널 로그
  GameLog ..> BrainLog
  %% 3조 Board
  RoundRules <|-- BoardRules
  BoardRules <|-- ConnectFourRules
  BoardRules <|-- OthelloRules
  RoundRules <|-- CircleRules
  RoundRules <|-- TypingRules
  RoundRules <|-- YachtRules
  %% 4조 Action
  RoundRules <|-- StairsRules
  RoundRules <|-- ArrowRules
  RoundRules <|-- ShurikenRules
  RoundRules <|-- BambooRules
  RoundRules <|-- SnakeRules
  RoundRules <|-- RhythmRules
```

**관계 설명**

- `Program`은 명령줄을 `ServerOptions`로 읽고 `GameServer.Run()`을 호출합니다. `Run()`이 `new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp)`로 **UDP 소켓을 직접 만들고**(`GameServer.cs:49`) `Bind → Poll → ReceiveFrom` 루프를 돕니다.
- `GameServer`는 처음 보는 주소(`IPEndPoint`)마다 `Client`를 하나씩 만들고, 클라이언트마다 `ReliableChannel`(공유 코드)을 둡니다. `HELLO`를 받으면 방 이름이나 빠른 매칭으로 `Room`에 넣습니다.
- `Room`은 `IRoundHost`를 구현하는 1:1 경기 상태 기계입니다. HP, 데미지, 시드를 관리하고, 라운드마다 `Catalog.GamesOf()` 덱에서 게임을 뽑고, `RoundRules.Create(game, this)`로 그 미니게임의 규칙 객체를 만듭니다.
- 22개 규칙 클래스는 모두 `RoundRules`를 상속합니다. 보드 게임은 `BoardRules`를 한 번 더 상속합니다. 플레이어 입력은 `OnPlayerAction()`이 받아 `Verdict`를 돌려줍니다.
  - `Relay`: 상대에게 중계
  - `Consumed`: 서버만 처리
  - `Reject`: 거절하고 터미널에 이유를 출력
- 규칙은 `Host`(`IRoundHost`)를 통해서만 방을 부릅니다(`Broadcast`, `SendAs`, `Declare`, `Note`). 그래서 규칙 클래스는 소켓이나 `Room` 구현을 몰라도 됩니다.
- 터미널 로그: `Room`이 모든 플레이어 액션(중계 · 서버 처리 · 거절)과 서버가 만든 액션(신호 · 주사위 · 틱)을 `GameLog`로 한국어 문장으로 바꿔 출력합니다. 1초에 여러 번 오는 연타 · 위치 · 틱은 1초마다 `N회 / 1초`로 묶습니다.
- 단일 스레드입니다. 수신, `ReliableChannel.Tick`, `Room.Tick`이 모두 `Run()` 루프 안에서 돌기 때문에 잠금(lock)이 필요 없습니다.

---

## 3. 공유 코드 (서버 + Unity가 같은 파일을 컴파일)

```mermaid
classDiagram
  direction LR
  class UdpWire {
    <<static>>
    +Version string
    +Timeout double
    +ResendInterval double
    +SIO_UDP_CONNRESET int
    +Utf8 Encoding
  }
  class ReliableChannel {
    -nextSeq int
    -expected int
    -pending Dictionary~int,Pending~
    +LastHeard double
    +Failed bool
    +SendReliable(body, now)
    +SendUnreliable(body)
    +Receive(packet, now, out bodies)
    +Tick(now)
  }
  class Pending {
    +Data byte[]
    +LastSent double
    +FirstSent double
  }
  class WireMsg {
    <<enumeration>>
    StartRound
    Barrier
    Go
    Action
    RoundResult
    Input
  }
  class ServerGames { <<static>> +Groups int[] }
  class Reaction1 { <<static>> 1조 게임 번호 }
  class Board3 { <<static>> 3조 게임 번호 }
  class YachtHands { <<static>> 족보 계산 }
  class BrainProtocol { <<static>> 2조 번호 · 문제 생성 }
  class ActionProtocol { <<static>> 4조 번호 · 판 생성 }
  ReliableChannel --> Pending
  ReliableChannel ..> UdpWire
  BrainProtocol *-- OneToFifty
  BrainProtocol *-- Colors
  BrainProtocol *-- BallCount
  BrainProtocol *-- Memory
  BrainProtocol *-- TenSeconds
  ActionProtocol *-- Stairs
  ActionProtocol *-- Arrows
  ActionProtocol *-- Shuriken
  ActionProtocol *-- Bamboo
  ActionProtocol *-- Snake
  ActionProtocol *-- Rhythm
```

- **ReliableChannel**은 UDP 위에 직접 만든 신뢰성 계층입니다.
  - 신뢰 메시지 `R|seq|BODY`를 받으면 `A|seq`로 응답하고, 순서대로 한 번만 처리합니다.
  - 답이 없으면 0.2초마다 재전송하고, 10초가 지나면 `Failed`가 됩니다.
  - 하트비트(`PING`/`PONG`)는 비신뢰 메시지 `U|BODY`로 보냅니다.
- `*Protocol.cs`는 Unity API를 쓰지 않는 순수 C#입니다. 그래서 `UdpGameServer.csproj`가 `<Compile Include="..\Assets\...">`로 같은 파일을 컴파일하고, 패킷 규격이 서버와 클라이언트에서 어긋나지 않습니다.

---

## 4. 클라이언트 — 진행 흐름 · 네트워크

```mermaid
classDiagram
  direction TB
  class Bootstrap { <<static>> 씬 시작 시 GameManager 생성 }
  class GameManager {
    -PlayMatch(players, hud, net)
    라운드 FSM: Lobby→Intro→Play→Podium→Over
  }
  class LobbyScreen
  class RoundIntro
  class PodiumSequence
  class HpHud
  class PlayerData
  class CharacterView
  class INetLink {
    <<interface>>
    +IsHost bool
    +LocalIndex int
    +Disconnected bool
    +SendAction(GameAction)
    +ReportInput(GameAction)
  }
  class NetSession {
    +ActiveGame MiniGameBase
    -udp UdpServerLink
    +HostedServer LocalUdpServer
  }
  class Mode {
    <<enumeration>>
    QuickMatch
    CreateRoom
    JoinRoom
    HostDirect
    JoinDirect
    UdpServer
  }
  class UdpServerLink {
    -socket Socket
    -channel ReliableChannel
    -receiver Thread
    -inbox ConcurrentQueue~string~
    +State Phase
    +Send(body)
    +Pump()
    +Close()
  }
  class UdpPump {
    Update() → Link.Pump()
  }
  class LocalUdpServer { 게임 안에서 서버 exe 실행 }
  class DevArgs { -udpjoin · -autoplay }

  Bootstrap ..> GameManager : 생성
  GameManager --> LobbyScreen
  GameManager --> RoundIntro
  GameManager --> PodiumSequence
  GameManager --> HpHud
  GameManager --> PlayerData
  PodiumSequence --> CharacterView
  GameManager --> NetSession
  GameManager --> MiniGameBase : 현재 게임
  GameManager ..> MiniGameRegistry : Create(index)
  INetLink <|.. NetSession
  NetSession --> Mode
  NetSession --> UdpServerLink
  NetSession --> LocalUdpServer
  UdpServerLink --> ReliableChannel
  UdpServerLink --> UdpPump
  GameManager ..> DevArgs
```

- `UdpServerLink`는 클라이언트 쪽에서 소켓을 직접 만듭니다(`UdpServerLink.cs:43`).
  - 백그라운드 수신 스레드가 패킷을 `ConcurrentQueue`에 넣습니다.
  - `UdpPump.Update()`가 매 프레임 `Pump()`를 불러 메인 스레드에서 처리합니다. 그래서 Unity API를 안전하게 쓸 수 있습니다.
- `NetSession`은 `INetLink`를 구현합니다. 미니게임은 연결 방식을 모르고 `Emit()` → `Net.SendAction(GameAction)`만 부릅니다.
  - `Mode.UdpServer`: 우리가 만든 UDP 서버로 보냅니다.
  - `QuickMatch` · `CreateRoom` · `JoinRoom` (Relay 초대코드), `HostDirect` · `JoinDirect` (직접 IP): Unity Netcode를 쓰는 P2P 모드입니다. 서버 경로와는 별개입니다.

---

## 5. 클라이언트 — 미니게임 22종

```mermaid
classDiagram
  direction TB
  class MiniGameBase {
    <<abstract>>
    #Net INetLink
    +Setup(players, seed, net)
    +Play() IEnumerator
    #Build()*
    #OnAction(GameAction)*
    #Emit(kind, player, a, f)
    #ReportInput(kind, player, a, f)
    +ReceiveAction(GameAction)
    #DeclareWinner(player)
    +Punish(PunishContext) IEnumerator
  }
  class GameAction {
    <<struct>>
    +Kind int
    +Player int
    +A int
    +F float
  }
  class PunishContext
  class PunishFx { <<static>> 벌칙 연출 }
  class MiniGameRegistry {
    <<static>>
    +Games Entry[]
    +ActiveGroups int[]
    +Create(index) MiniGameBase
  }
  class BoardGameBase { <<abstract>> 턴 · 판 공통 }
  class SurvivalJudge
  MiniGameBase --> INetLink
  MiniGameBase ..> GameAction
  MiniGameBase ..> PunishContext
  MiniGameBase ..> PunishFx
  MiniGameRegistry ..> MiniGameBase : 생성
  MiniGameRegistry ..> Group1Games
  MiniGameRegistry ..> Group2Games
  MiniGameRegistry ..> Group3Games
  MiniGameRegistry ..> Group4Games

  MiniGameBase <|-- SpaceTugGame
  MiniGameBase <|-- CpsGame
  MiniGameBase <|-- F1ReactionGame
  MiniGameBase <|-- AimGame
  MiniGameBase <|-- StackGame
  MiniGameBase <|-- TimingGame

  MiniGameBase <|-- OneToFiftyGame
  MiniGameBase <|-- BallCountGame
  MiniGameBase <|-- ColorGame
  MiniGameBase <|-- MemoryGame
  MiniGameBase <|-- TenSecondsGame

  MiniGameBase <|-- BoardGameBase
  BoardGameBase <|-- ConnectFourGame
  BoardGameBase <|-- OthelloGame
  MiniGameBase <|-- CircleGame
  MiniGameBase <|-- TypingGame
  MiniGameBase <|-- YachtGame
  TypingGame ..> Hangul

  MiniGameBase <|-- StairsGame
  MiniGameBase <|-- ArrowGame
  MiniGameBase <|-- ShurikenGame
  MiniGameBase <|-- BambooGame
  MiniGameBase <|-- SnakeGame
  MiniGameBase <|-- RhythmGame
  RhythmGame ..> RhythmSynth
  StackGame ..> SurvivalJudge
  TimingGame ..> SurvivalJudge
```

- 22개 게임이 모두 `MiniGameBase`를 상속합니다. 입력은 `Emit()`으로 `GameAction`을 만들어 `INetLink`에 넘깁니다.
  - 로컬 모드와 온라인 모드가 같은 코드를 씁니다.
  - 온라인에서는 서버가 검증한 결과가 `OnAction()`으로 돌아와 양쪽 화면에 똑같이 반영됩니다.
- `MiniGameRegistry`의 인덱스(0~21)는 서버 `RoundRules.Create` · `Catalog.Name`의 게임 번호와 같습니다. `UdpServerLink.CheckRegistry()`가 접속할 때 이 대응이 맞는지 검사합니다.

---

## 6. 입력 한 번의 흐름 (클래스 간 연관성)

```mermaid
sequenceDiagram
  participant G as MiniGameBase (P1)
  participant N as NetSession
  participant L as UdpServerLink / ReliableChannel
  participant S as GameServer
  participant R as Room
  participant RR as RoundRules
  participant O as 상대 MiniGameBase (P2)
  G->>N: Emit() → SendAction(GameAction)
  N->>L: Mode.UdpServer → UdpServerLink.Send("MSG|...")
  L->>S: R|seq|MSG|... (Socket.SendTo, 재전송 대기)
  S-->>L: A|seq
  S->>R: Client.Channel 순서 정렬 → Room.OnMessage
  R->>RR: OnPlayerAction(p, kind, a, f)
  RR-->>R: Relay / Consumed / Reject (+ 터미널 로그)
  R->>O: Broadcast (중계) · 승자면 RoundResult
  O->>O: ReceiveAction() → OnAction() 화면 반영 → GameManager 다음 라운드
```

---

## 7. 전체 타입 목록

### 서버 `UdpGameServer/` (37개)

| 파일 | 타입 |
|---|---|
| Program.cs | `Program`, `ServerOptions`, `Log` |
| GameServer.cs | `GameServer`, `Client` |
| Room.cs | `Room : IRoundHost`, `Room.Phase` |
| Wire.cs | `Msg` (struct) |
| Games/RoundRules.cs | `IRoundHost`, `Verdict`, `RoundRules` (abstract), `Catalog` |
| Games/Reaction/ | `SpaceTugRules`, `CpsRules`, `F1ReactionRules`, `AimRules`, `StackRules`, `TimingRules`, `RateLimit`, `SurvivalJudge` |
| Games/Brain/ | `OneToFiftyRules`, `BallCountRules`, `ColorRules`, `MemoryRules`, `TenSecondsRules`, `BrainLog` |
| Games/GameLog.cs | `GameLog` (1~4조 액션 → 터미널 문구) |
| Games/BoardRules.cs | `BoardRules`, `ConnectFourRules`, `OthelloRules` |
| Games/CircleTypingRules.cs · YachtRules.cs | `CircleRules`, `TypingRules`, `YachtRules` |
| Games/Action/ | `StairsRules`, `ArrowRules`, `ShurikenRules`, `BambooRules`, `SnakeRules`, `RhythmRules` |

### 공유 `Assets/Scripts/Net/UdpServer/*Protocol.cs` (26개)

| 파일 | 타입 |
|---|---|
| UdpProtocol.cs | `UdpWire`, `ReliableChannel`, `ReliableChannel.Pending` |
| BoardProtocol.cs | `WireMsg`, `ServerGames`, `Reaction1`, `Board3`, `YachtHands` |
| BrainProtocol.cs | `BrainProtocol`, `OneToFifty`, `Colors`, `BallCount`, `Memory`, `TenSeconds` |
| ActionProtocol.cs | `ActionProtocol`, `Stairs`, `Arrows`, `Shuriken`, `Bamboo`, `Snake`, `Rhythm` |

### 클라이언트 `Assets/Scripts/`

| 폴더 | 타입 |
|---|---|
| Flow | `Bootstrap`, `GameManager`, `LobbyScreen` (+`View`), `RoundIntro`, `PodiumSequence` |
| Net | `NetSession : INetLink` (+`Mode`, `MsgType`, `NetMsg`), `UdpServerLink` (+`Phase`), `UdpPump`, `LocalUdpServer`, `DevArgs`, `UDPClient` (초기 테스트) |
| Net/Lobby (중간보고 프로토타입) | `UdpNode`, `Peer`, `PendingPacket`, `UdpLobbyServer`, `LobbyPlayer : Peer`, `UdpLobbyClient` (+`State`, `LobbyEntry`) |
| MiniGames 공통 | `MiniGameBase` (abstract), `GameAction`, `INetLink`, `PunishContext`, `PunishFx`, `MiniGameRegistry`, `SurvivalJudge` |
| 1조 Reaction | `SpaceTugGame`, `CpsGame`, `F1ReactionGame`, `AimGame` (+`Spawn`, `Field`), `StackGame` (+`Tower`), `TimingGame` (+`Lane`), `Group1Games` |
| 2조 Brain | `OneToFiftyGame` (+`Board`, `CellClick`), `BallCountGame` (+`Ball`, `Picker`), `ColorGame` (+`Board`, `TileClick`), `MemoryGame` (+`Lane`, `KeyClick`), `TenSecondsGame` (+`Lane`), `Group2Games` |
| 3조 Board | `BoardGameBase`, `ConnectFourGame`, `OthelloGame`, `CircleGame`, `TypingGame` (+`Lane`), `Hangul`, `YachtGame` (+`Die`, `Lane`, `DieClick`), `Group3Games` |
| 4조 Action | `StairsGame` (+`Tower`), `ArrowGame` (+`Lane`), `ShurikenGame` (+`Lane`), `BambooGame` (+`Spear`, `Lane`), `SnakeGame`, `RhythmGame` (+`Lane`), `RhythmSynth` (+`Note`), `Group4Games` |
| Core | `PlayerData`, `CharacterDef`, `Roster`, `CharacterView` (+`Face`), `HpHud` (+`Bar`), `Controls`, `Juice` (+`Style`, `JuiceRunner`, `Particle`, `Live`), `Tween`, `Ease`, `UIKit`, `Palette`, `FollowShadow`, `UiTheme`, `Sfx`, `ScreenFader`, `BlurBackdrop`, `Confetti` |

> `(+X)`는 그 클래스 안에 들어 있는 중첩 타입입니다. 다이어그램에는 관계가 중요한 주요 타입만 그렸고, 위 표에 전체 타입을 적었습니다.
