using System;

namespace MiniParty.Server.Games;

// 4조 (액션·이동) — 게임 스크립트의 방장(IsAuthority) 부분을 서버로 옮긴 것.
// 액션 번호·판 생성은 Assets/Scripts/Net/UdpServer/ActionProtocol.cs (Unity 와 같은 파일).

/// <summary>
/// 100층 도전 (StairsGame). 두 PC 가 같은 시드로 같은 계단을 만든다. 서버도 같은 계단을 만들어
/// "한 칸씩만 오르는지, 오른 방향이 계단 방향과 맞는지, 헛디딤이 정말 틀린 방향인지" 검사하고,
/// 100층에 먼저 닿은 사람을 승자로 정한다. 120초가 지나면 더 높이 오른 쪽 (같으면 추첨).
/// </summary>
internal sealed class StairsRules : RoundRules
{
    const double TimeLimit = 120.0; // 한쪽이 멈춰 버린 경우 대비
    const int Floors = ActionProtocol.Stairs.Floors;

    readonly int[] dirs;
    readonly int[] step = new int[2];
    readonly RateLimit[] limits = { new(20), new(20) };

    public StairsRules(IRoundHost host) : base(host) => dirs = ActionProtocol.Stairs.Dirs(host.Seed);

    public override Verdict OnPlayerAction(int p, int kind, ref int a, ref float f, out string why)
    {
        if (step[p] >= Floors) return Reject(out why, "이미 100층에 도착함");
        if (!limits[p].Allow(Host.Now)) return Reject(out why, "너무 빠른 연타 (초당 20회 초과)");
        int next = step[p] + 1;

        switch (kind)
        {
            case ActionProtocol.Stairs.Step:
            {
                int to = a / 2, face = a % 2 == 1 ? 1 : -1;
                if (a < 0 || to != next) return Reject(out why, $"칸 건너뜀 ({step[p]} → {to})");
                if (dirs[to] != face) return Reject(out why, $"{to}층 계단은 {Side(dirs[to])}인데 {Side(face)}으로 오름");

                step[p] = to;
                if (to >= Floors) Win(p, $"100층 먼저 도착 (상대 {step[1 - p]}층)");
                else if (to % 25 == 0) Host.Note($"P{p + 1} {to}층");
                return Relay(out why);
            }

            case ActionProtocol.Stairs.Miss:
            {
                if (a != 0 && a != 1) return Reject(out why, $"방향 값이 이상함 ({a})");
                int face = a == 1 ? 1 : -1;
                if (dirs[next] == face) return Reject(out why, $"{next}층 계단 방향({Side(face)})이 맞는데 헛디딤으로 보냄");
                Host.Note($"P{p + 1} {step[p]}층에서 헛디딤");
                return Relay(out why);
            }

            default:
                return Reject(out why, $"100층 도전에 없는 액션 {kind}");
        }
    }

    static string Side(int dir) => dir > 0 ? "오른쪽" : "왼쪽";

    protected override void OnTick(double dt)
    {
        if (Elapsed < TimeLimit) return;
        if (step[0] != step[1]) Win(step[0] > step[1] ? 0 : 1, $"시간 초과, {step[0]}층 : {step[1]}층");
        else Win(Host.Seed % 2, $"시간 초과, 둘 다 {step[0]}층 → 추첨");
    }
}
