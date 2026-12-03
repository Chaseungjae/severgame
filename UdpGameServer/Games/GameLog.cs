using System;
using MiniParty.Udp;

namespace MiniParty.Server.Games;

/// <summary>
/// 모든 미니게임(1~4조)의 액션을 서버 터미널에 읽기 쉬운 한국어로 적는다 (교수님 확인용: 게임 중 모든 입력이 보이게).
/// 2조는 <see cref="BrainLog"/> 를 그대로 쓰고, 1조 · 3조 · 4조는 여기서 번역한다.
/// 액션 번호는 BoardProtocol.cs (1조 Reaction1 · 3조 Board3) / ActionProtocol.cs (4조) — Unity 와 같은 파일.
/// 1초에 여러 번 오는 액션(연타 · 위치 · 틱)은 <see cref="IsFrequent"/> 로 표시해 Room 이 1초마다 묶어서 한 줄로 적는다.
/// </summary>
internal static class GameLog
{
    static readonly string[] Dir4 = { "↑ 위", "→ 오른쪽", "↓ 아래", "← 왼쪽" };
    static readonly string[] Grades = { "PERFECT", "GREAT", "GOOD", "MISS" };

    /// <summary>1초에 여러 번 오는 액션: 한 줄씩 적으면 터미널이 넘치므로 1초마다 "N회 (마지막: …)" 로 묶는다.</summary>
    public static bool IsFrequent(int game, int kind) => game switch
    {
        Reaction1.SpaceTug => kind == Reaction1.TugPull || kind == Reaction1.TugOffset,
        Reaction1.Cps => kind == Reaction1.CpsClick,
        ActionProtocol.StairsIndex => kind == ActionProtocol.Stairs.Step,
        ActionProtocol.ArrowsIndex => kind == ActionProtocol.Arrows.Key,
        ActionProtocol.ShurikenIndex => kind == ActionProtocol.Shuriken.Deflect,
        ActionProtocol.BambooIndex => kind == ActionProtocol.Bamboo.Pos || kind == ActionProtocol.Bamboo.Spawn,
        ActionProtocol.SnakeIndex => kind == ActionProtocol.Snake.Dir || kind == ActionProtocol.Snake.Tick,
        ActionProtocol.RhythmIndex => kind == ActionProtocol.Rhythm.Judge,
        _ => false,
    };

    /// <summary>묶음 로그 끝의 "(마지막: …)" 내용. 횟수만 의미 있는 연타 · 클릭은 null.</summary>
    public static string BurstDetail(int game, int kind, int a, float f) =>
        (game == Reaction1.SpaceTug && kind == Reaction1.TugPull) || (game == Reaction1.Cps && kind == Reaction1.CpsClick) ? null : Action(game, kind, a, f);

    /// <summary>묶음 로그의 이름 ("스페이스바 연타 12회").</summary>
    public static string FrequentName(int game, int kind) => game switch
    {
        Reaction1.SpaceTug => kind == Reaction1.TugPull ? "스페이스바 연타" : "깃발 위치 갱신",
        Reaction1.Cps => "클릭",
        ActionProtocol.StairsIndex => "계단 오름",
        ActionProtocol.ArrowsIndex => "방향키 입력",
        ActionProtocol.ShurikenIndex => "표창 쳐냄",
        ActionProtocol.BambooIndex => kind == ActionProtocol.Bamboo.Pos ? "위치 보고" : "창 발사",
        ActionProtocol.SnakeIndex => kind == ActionProtocol.Snake.Dir ? "방향 입력" : "판 진행(틱)",
        ActionProtocol.RhythmIndex => "노트 판정",
        _ => "액션 " + kind,
    };

    /// <summary>플레이어가 보낸 액션 (중계 · 서버 처리 · 거절 모두). null = 모르는 형식 (Room 이 숫자로 적음).</summary>
    public static string Action(int game, int kind, int a, float f)
    {
        if (BrainLog.IsBrainGame(game)) return BrainLog.Action(game, kind, a, f);
        return game switch
        {
            // ---------- 1조 반응·연타 ----------
            Reaction1.SpaceTug => kind == Reaction1.TugPull ? "스페이스바 당김" : null,
            Reaction1.Cps => kind switch
            {
                Reaction1.CpsClick => "클릭",
                Reaction1.CpsFinal => $"최종 클릭 {a}회 (마지막 클릭 {f:0.00}초)",
                _ => null,
            },
            Reaction1.F1Reaction => kind == Reaction1.F1Report ? F1Report(a, f) : null,
            Reaction1.Aim => kind switch
            {
                Reaction1.AimHit => $"{a + 1}번 표적 명중 (반응 {f:0.000}초)",
                Reaction1.AimFinal => $"최종 명중 {a}개 (반응 시간 합 {f:0.00}초)",
                _ => null,
            },
            Reaction1.Stack => kind switch
            {
                Reaction1.StackPlace => $"{a / 100000}층 블럭 놓음 (위치 {a % 100000 - 50000}, 폭 {f:0})",
                Reaction1.StackFail => $"{a}층에서 블럭 떨어뜨림 → 탑 끝",
                _ => null,
            },
            Reaction1.Timing => kind switch
            {
                Reaction1.TimingHit => $"레벨 {a} 성공 (중심에서 {f:0.#})",
                Reaction1.TimingMiss => $"타이밍 놓침 → 남은 목숨 {a}",
                Reaction1.TimingOut => $"탈락 (레벨 {a})",
                _ => null,
            },

            // ---------- 3조 보드·턴제 ----------
            Board3.ConnectFour => kind == Board3.BoardMove ? $"{a + 1}번 줄에 돌 놓음" : null,
            Board3.Othello => kind == Board3.BoardMove ? $"({a % 8 + 1}, {a / 8 + 1}) 칸에 돌 놓음" : null,
            Board3.Circle => kind == Board3.CircleTry ? $"{a + 1}번째 원 그림 → {f:0}점" : null,
            Board3.Typing => kind switch
            {
                Board3.TypingProgress => $"{a}번째 단어 완성 ({a}/{Board3.TypingWords})",
                Board3.TypingFinal => $"최종 {a}단어 ({f:0.0}초)",
                _ => null,
            },
            Board3.Yacht => Yacht(kind, a),

            // ---------- 4조 액션·이동 ----------
            ActionProtocol.StairsIndex => kind switch
            {
                ActionProtocol.Stairs.Step => $"{a / 2}층으로 오름 ({(a % 2 == 1 ? "오른쪽" : "왼쪽")})",
                ActionProtocol.Stairs.Miss => $"헛디딤 ({(a % 2 == 1 ? "오른쪽" : "왼쪽")} 누름) → 잠깐 멈춤",
                _ => null,
            },
            ActionProtocol.ArrowsIndex => kind == ActionProtocol.Arrows.Key
                ? f > 0.5f ? $"{a / 100 + 1}줄에서 틀린 키 → 줄 처음부터" : $"{a / 100 + 1}줄 {a % 100}번째 칸 입력"
                : null,
            ActionProtocol.ShurikenIndex => kind switch
            {
                ActionProtocol.Shuriken.Deflect => $"{a + 1}번 표창 쳐냄",
                ActionProtocol.Shuriken.Hit => $"{a + 1}번 표창에 맞음 → 남은 목숨 {f:0}",
                ActionProtocol.Shuriken.Out => $"{a + 1}번 표창에 맞아 탈락",
                _ => null,
            },
            ActionProtocol.BambooIndex => kind switch
            {
                ActionProtocol.Bamboo.Pos => $"위치 ({a / 10000 - 2000}, {a % 10000 - 2000})",
                ActionProtocol.Bamboo.Spawn => $"{a + 1}번 창 발사 (각도 {f:0}°)",
                ActionProtocol.Bamboo.Hit => $"창에 맞음 → 남은 목숨 {a}",
                ActionProtocol.Bamboo.Out => $"탈락 ({a / 10.0:0.0}초 버팀)",
                _ => null,
            },
            ActionProtocol.SnakeIndex => kind == ActionProtocol.Snake.Dir ? $"방향 {DirName(a)}" : null,
            ActionProtocol.RhythmIndex => kind switch
            {
                ActionProtocol.Rhythm.Judge => $"{a / 4 + 1}번 노트 {Grade(a % 4)}{(a % 4 < 3 ? $" ({f * 1000:+0;-0;0}ms)" : "")}",
                ActionProtocol.Rhythm.Final => $"최종 {a}점 · 최대 콤보 {f:0}",
                _ => null,
            },
            _ => null,
        };
    }

    /// <summary>서버가 만든 액션 (Broadcast · SendAs: 신호 · 주사위 · 틱 등). player = -1 이면 시스템. null = 적지 않음.</summary>
    public static string Server(int game, int kind, int player, int a, float f)
    {
        if (kind == Board3.KindWinner) return null; // 승자는 Room.Declare 가 따로 적는다
        string who = player >= 0 ? $"P{player + 1} " : "";
        return game switch
        {
            Reaction1.SpaceTug => kind == Reaction1.TugOffset ? $"깃발 위치 {f:+0.00;-0.00;0.00}" : null,
            Reaction1.F1Reaction => kind switch
            {
                Reaction1.F1HeatStart => $"{a}번째 히트 신호 시작 (불 꺼질 때까지 {f:0.00}초)",
                Reaction1.F1HeatResult => a < 0 ? "히트 무승부 → 다시" : $"히트 승자 P{a + 1}{(f > 0.5f ? " (상대 부정 출발)" : "")}",
                _ => null,
            },
            Board3.ConnectFour or Board3.Othello => kind == Board3.BoardMove ? $"{who}대신 둠: {Action(game, kind, a, f)}" : null,
            Board3.Yacht => kind switch
            {
                Board3.YachtRoundStart => $"야추 {a}판 시작",
                Board3.YachtRoll => $"{who}주사위 굴림 (서버) → {Dice(a & 0x7FFF)}{Held(a >> 15 & 31, " · 고정 ")}",
                Board3.YachtDone => $"{who}시간 초과 → 서버가 확정 {Dice(a & 0xFFFFF)}",
                Board3.YachtResult => a < 0 ? "족보 동점 → 다시 굴림" : $"이번 판 승자 P{a + 1}",
                _ => null,
            },
            ActionProtocol.SnakeIndex => kind == ActionProtocol.Snake.Tick
                ? $"{a / 16}틱 (P1 {DirName(a / 4 % 4)}, P2 {DirName(a % 4)})"
                : null,
            _ => null,
        };
    }

    static string F1Report(int a, float f)
    {
        int heat = a / 10, code = a % 10;
        return code switch
        {
            Reaction1.F1CodeReact => $"{heat}번째 히트 반응 {f * 1000:0}ms",
            Reaction1.F1CodeJump => $"{heat}번째 히트 부정 출발 (불 꺼지기 전에 누름)",
            _ => $"{heat}번째 히트 반응 없음",
        };
    }

    static string Yacht(int kind, int a)
    {
        int round = a >> 20, low = a & 0xFFFFF;
        return kind switch
        {
            Board3.YachtRollRequest => $"{round}판 주사위 굴리기 요청{Held(low, " · 고정 ")}",
            Board3.YachtHold => $"{round}판 주사위 고정 바꿈 →{Held(low, " ", "없음")}",
            Board3.YachtDone => $"{round}판 확정 {Dice(low)}",
            _ => null,
        };
    }

    /// <summary>3비트씩 5개 → "[3 3 5 1 6] 원 페어".</summary>
    static string Dice(int packed)
    {
        var v = new int[5];
        for (int i = 0; i < 5; i++) v[i] = packed >> (i * 3) & 7;
        if (Array.Exists(v, x => x < 1 || x > 6)) return $"[{string.Join(" ", v)}]";
        YachtHands.Score(v, out string hand);
        return $"[{string.Join(" ", v)}] {hand}";
    }

    static string Held(int mask, string prefix, string none = null)
    {
        mask &= 31;
        if (mask == 0) return none == null ? "" : prefix + none;
        var list = new System.Collections.Generic.List<string>();
        for (int i = 0; i < 5; i++) if ((mask >> i & 1) != 0) list.Add((i + 1).ToString());
        return $"{prefix}{string.Join("·", list)}번";
    }

    static string DirName(int d) => d >= 0 && d < 4 ? Dir4[d] : d.ToString();
    static string Grade(int g) => g >= 0 && g < 4 ? Grades[g] : g.ToString();
}
