using System;

namespace MiniParty.Server.Games;

/// <summary>
/// 표창 막기 (ShurikenGame). 각 PC 가 자기 플레이어의 쳐냄·맞음을 판정해 보낸다.
/// 서버는 같은 시드로 표창 일정을 만들어 "없는 표창·이미 처리된 표창이 아닌지, 그 표창이 원 안/몸에 닿을 시각과 맞는지,
/// 남은 목숨이 맞는지" 검사하고, 쳐낸 수와 탈락을 SurvivalJudge 로 판정한다 (클라이언트와 같은 규칙).
/// 마지막 표창이 도착하고 5초가 지나도 승자가 없으면 쳐낸 수 → 남은 목숨 → 추첨.
/// </summary>
internal sealed class ShurikenRules : RoundRules
{
    const int Count = ActionProtocol.Shuriken.Count;
    const double ClockSlack = 1.0; // 서버 시계와 클라이언트 게임 시계의 차이 허용
    const double AfterLast = 5.0;

    readonly float[] spawnAt, speed;
    readonly int[] dir;
    readonly double deadline;
    readonly bool[][] resolved = { new bool[Count], new bool[Count] };
    readonly int[] lives = { ActionProtocol.Shuriken.Lives, ActionProtocol.Shuriken.Lives }, points = new int[2];
    readonly SurvivalJudge judge = new();

    public ShurikenRules(IRoundHost host) : base(host)
    {
        ActionProtocol.Shuriken.Schedule(host.Seed, out spawnAt, out speed, out dir);
        deadline = ArriveAt(Count - 1, ActionProtocol.Shuriken.HitRadius) + AfterLast;
    }

    /// <summary>표창 i 가 중심에서 거리 d 에 닿는 시각.</summary>
    double ArriveAt(int i, float d) => spawnAt[i] + (ActionProtocol.Shuriken.Arena - d) / speed[i];

    public override Verdict OnPlayerAction(int p, int kind, ref int a, ref float f, out string why)
    {
        if (judge.Out[p]) return Reject(out why, "이미 탈락함");
        if (kind != ActionProtocol.Shuriken.Deflect && kind != ActionProtocol.Shuriken.Hit && kind != ActionProtocol.Shuriken.Out)
            return Reject(out why, $"표창 막기에 없는 액션 {kind}");
        int i = a;
        if (i < 0 || i >= Count) return Reject(out why, $"없는 표창 {i}");
        if (resolved[p][i]) return Reject(out why, $"표창 {i} 이미 처리됨");

        if (kind == ActionProtocol.Shuriken.Deflect)
        {
            // 원 안에 들어온 뒤 ~ 몸에 닿기 전 (CPU 는 원 안쪽 20 까지 누름)
            double from = ArriveAt(i, ActionProtocol.Shuriken.ZoneOuter), to = ArriveAt(i, ActionProtocol.Shuriken.ZoneInner - 30f);
            if (Elapsed + ClockSlack < from || Elapsed - ClockSlack > to)
                return Reject(out why, $"표창 {i} 는 {from:0.0}~{to:0.0}초에 원 안인데 서버 {Elapsed:0.0}초에 쳐냄");
            resolved[p][i] = true;
            points[p]++;
        }
        else
        {
            double hitAt = ArriveAt(i, ActionProtocol.Shuriken.HitRadius);
            if (Elapsed + ClockSlack < hitAt) return Reject(out why, $"표창 {i} 는 {hitAt:0.0}초에 닿는데 서버 {Elapsed:0.0}초에 맞음");
            bool last = kind == ActionProtocol.Shuriken.Out;
            if (last != (lives[p] == 1)) return Reject(out why, $"목숨 {lives[p]}개인데 {(last ? "탈락" : "맞음")} 보고");
            if (!last && (int)Math.Round(f) != lives[p] - 1) return Reject(out why, $"남은 목숨 보고 {f:0} ≠ 서버 {lives[p] - 1}");
            resolved[p][i] = true;
            lives[p]--;
            if (last)
            {
                judge.Out[p] = true;
                Host.Note($"P{p + 1} 탈락 — {points[p]}개 쳐냄 ({Elapsed:0.0}초)");
            }
        }

        judge.Score[p] = points[p];
        int w = judge.Check();
        if (w >= 0) Win(w, $"쳐낸 표창 {points[0]} : {points[1]}");
        return Relay(out why);
    }

    protected override void OnTick(double dt)
    {
        if (Elapsed < deadline) return;
        string score = $"시간 초과, 쳐낸 표창 {points[0]} : {points[1]}";
        if (points[0] != points[1]) Win(points[0] > points[1] ? 0 : 1, score);
        else if (lives[0] != lives[1]) Win(lives[0] > lives[1] ? 0 : 1, $"{score}, 목숨 {lives[0]} : {lives[1]}");
        else Win(Host.Seed % 2, $"{score}, 목숨도 같음 → 추첨");
    }
}
