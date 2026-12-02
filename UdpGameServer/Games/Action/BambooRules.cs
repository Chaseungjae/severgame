using System;

namespace MiniParty.Server.Games;

/// <summary>
/// 죽림고수 (BambooGame). 각 PC 가 자기 플레이어를 움직이고 창에 맞았는지 판정해 보낸다 (위치·창 발사는 상대 화면 표시용).
/// 방장이 하던 "판정 시각"을 서버가 맡는다: 한 명이 탈락하면 서버 시계로 0.5초(Grace) 기다렸다가,
/// 그사이 상대도 탈락하면 버틴 시간 비교(같으면 추첨), 아니면 살아 있는 쪽 승리.
/// 서버는 남은 목숨·무적 시간·버틴 시간(서버 시계와 1초 넘게 다르면 서버 값 사용)·창 발사 순서·위치 범위를 검사한다.
/// 마지막 창이 나오고 10초가 지나도 승자가 없으면 남은 목숨 → 추첨.
/// </summary>
internal sealed class BambooRules : RoundRules
{
    const int Count = ActionProtocol.Bamboo.Count;
    const double ClockSlack = 1.0;
    const double InvincibleSlack = 0.6;
    const double AfterLast = 10.0;

    readonly float[] spawnAt;
    readonly int[] lives = { ActionProtocol.Bamboo.Lives, ActionProtocol.Bamboo.Lives }, nextSpawn = new int[2], outTenths = new int[2];
    readonly bool[] isOut = new bool[2];
    readonly double[] lastHit = { -99, -99 };
    readonly RateLimit[] posLimits = { new(30), new(30) };
    double graceUntil = -1;

    public BambooRules(IRoundHost host) : base(host) => spawnAt = ActionProtocol.Bamboo.SpawnTimes(host.Seed);

    public override Verdict OnPlayerAction(int p, int kind, ref int a, ref float f, out string why)
    {
        if (isOut[p]) return Reject(out why, "이미 탈락함");
        switch (kind)
        {
            case ActionProtocol.Bamboo.Pos:
            {
                if (!posLimits[p].Allow(Host.Now)) return Reject(out why, "위치 보고가 너무 잦음");
                float x = a / 10000 - 2000, y = a % 10000 - 2000;
                if (a < 0 || Math.Abs(x) > ActionProtocol.Bamboo.MaxX + 2 || Math.Abs(y) > ActionProtocol.Bamboo.MaxY + 2)
                    return Reject(out why, $"경기장 밖 위치 ({x}, {y})");
                return Relay(out why);
            }

            case ActionProtocol.Bamboo.Spawn:
                if (a < nextSpawn[p] || a >= Count) return Reject(out why, $"창 {a} 순서가 이상함 (다음 {nextSpawn[p]})");
                if (Elapsed + ClockSlack < spawnAt[a]) return Reject(out why, $"창 {a} 는 {spawnAt[a]:0.0}초에 나오는데 서버 {Elapsed:0.0}초");
                nextSpawn[p] = a + 1;
                return Relay(out why);

            case ActionProtocol.Bamboo.Hit:
                if (lives[p] <= 1) return Reject(out why, "마지막 목숨인데 탈락이 아닌 맞음 보고");
                if (a != lives[p] - 1) return Reject(out why, $"남은 목숨 보고 {a} ≠ 서버 {lives[p] - 1}");
                if (Host.Now - lastHit[p] < ActionProtocol.Bamboo.Invincible - InvincibleSlack)
                    return Reject(out why, $"무적 시간 중 맞음 ({Host.Now - lastHit[p]:0.00}초 전에 맞았음)");
                lives[p] = a;
                lastHit[p] = Host.Now;
                Host.Note($"P{p + 1} 창에 맞음 — 목숨 {a} ({Elapsed:0.0}초)");
                return Relay(out why);

            case ActionProtocol.Bamboo.Out:
            {
                if (lives[p] != 1) return Reject(out why, $"목숨 {lives[p]}개인데 탈락 보고");
                if (Host.Now - lastHit[p] < ActionProtocol.Bamboo.Invincible - InvincibleSlack)
                    return Reject(out why, $"무적 시간 중 탈락 ({Host.Now - lastHit[p]:0.00}초 전에 맞았음)");
                int server = (int)Math.Round(Elapsed * 10);
                if (Math.Abs(a - server) > ClockSlack * 10)
                {
                    Host.Note($"P{p + 1} 버틴 시간 {a / 10.0:0.0}초 ≠ 서버 {server / 10.0:0.0}초 → 서버 값 사용");
                    a = server;
                }
                lives[p] = 0;
                isOut[p] = true;
                outTenths[p] = a;
                Host.Note($"P{p + 1} 탈락 — {a / 10.0:0.0}초 버팀");
                if (isOut[0] && isOut[1]) Decide();
                else if (graceUntil < 0) graceUntil = Elapsed + ActionProtocol.Bamboo.Grace;
                return Relay(out why);
            }

            default:
                return Reject(out why, $"죽림고수에 없는 액션 {kind}");
        }
    }

    /// <summary>원래 방장 코드(BambooGame.Decide)와 같은 규칙.</summary>
    void Decide()
    {
        graceUntil = -1;
        string time = $"{outTenths[0] / 10.0:0.0}초 : {outTenths[1] / 10.0:0.0}초";
        if (isOut[0] && isOut[1])
        {
            if (outTenths[0] != outTenths[1]) Win(outTenths[0] > outTenths[1] ? 0 : 1, $"둘 다 탈락, 버틴 시간 {time}");
            else Win(Host.Seed % 2, $"둘 다 {outTenths[0] / 10.0:0.0}초에 탈락 → 추첨");
        }
        else
        {
            int alive = isOut[0] ? 1 : 0;
            Win(alive, $"P{2 - alive} 탈락 후 {ActionProtocol.Bamboo.Grace}초 동안 P{alive + 1} 생존");
        }
    }

    protected override void OnTick(double dt)
    {
        if (graceUntil > 0 && Elapsed >= graceUntil)
        {
            Decide();
            return;
        }
        if (Elapsed < spawnAt[Count - 1] + AfterLast) return;
        if (isOut[0] != isOut[1]) Decide();
        else if (lives[0] != lives[1]) Win(lives[0] > lives[1] ? 0 : 1, $"시간 초과, 남은 목숨 {lives[0]} : {lives[1]}");
        else Win(Host.Seed % 2, $"시간 초과, 목숨도 {lives[0]}개로 같음 → 추첨");
    }
}
