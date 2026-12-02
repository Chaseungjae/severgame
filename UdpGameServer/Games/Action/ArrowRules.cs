using System;

namespace MiniParty.Server.Games;

/// <summary>
/// 방향키 입력 대결 (ArrowGame). 각 PC 가 키를 확인하고 "몇째 줄 몇째 칸까지 맞혔는지"만 보낸다.
/// 서버는 플레이어마다 줄·칸을 따라가며 한 칸씩만 오르는지, 줄을 다 채워야 다음 줄로 넘어가는지,
/// 실수하면 칸이 0 으로 돌아가는지 검사한다. 7줄을 먼저 끝낸 사람이 승리.
/// 120초가 지나면 더 앞선 쪽 (같으면 추첨).
/// </summary>
internal sealed class ArrowRules : RoundRules
{
    const double TimeLimit = 120.0;
    static readonly int[] Lengths = ActionProtocol.Arrows.Lengths;

    readonly int[] combo = new int[2], pos = new int[2];
    readonly RateLimit[] limits = { new(20), new(20) };

    public ArrowRules(IRoundHost host) : base(host) { }

    public override Verdict OnPlayerAction(int p, int kind, ref int a, ref float f, out string why)
    {
        if (kind != ActionProtocol.Arrows.Key) return Reject(out why, $"방향키 대결에 없는 액션 {kind}");
        if (combo[p] >= Lengths.Length) return Reject(out why, "이미 7줄을 끝냄");
        if (!limits[p].Allow(Host.Now)) return Reject(out why, "너무 빠른 연타 (초당 20회 초과)");

        int c = a / 100, ps = a % 100;
        bool mistake = f > 0.5f;
        if (mistake)
        {
            if (c != combo[p] || ps != 0) return Reject(out why, $"실수 보고가 이상함 (서버 {combo[p] + 1}줄, 클라 {c + 1}줄 {ps}칸)");
            pos[p] = 0;
            Host.Note($"P{p + 1} {combo[p] + 1}줄에서 실수 → 처음부터");
            return Relay(out why);
        }

        int ec = combo[p], ep = pos[p] + 1;
        if (ep >= Lengths[ec]) { ec++; ep = 0; }
        if (c != ec || ps != ep)
            return Reject(out why, $"한 칸씩 오르지 않음 (서버 다음 {ec + 1}줄 {ep}칸, 클라 {c + 1}줄 {ps}칸)");

        combo[p] = c;
        pos[p] = ps;
        if (c >= Lengths.Length) Win(p, $"7줄 먼저 완료 (상대 {combo[1 - p]}줄)");
        else if (ps == 0) Host.Note($"P{p + 1} {c}줄 완료");
        return Relay(out why);
    }

    protected override void OnTick(double dt)
    {
        if (Elapsed < TimeLimit) return;
        int s0 = combo[0] * 100 + pos[0], s1 = combo[1] * 100 + pos[1];
        if (s0 != s1) Win(s0 > s1 ? 0 : 1, $"시간 초과, {combo[0]}줄 {pos[0]}칸 : {combo[1]}줄 {pos[1]}칸");
        else Win(Host.Seed % 2, "시간 초과, 진행이 같음 → 추첨");
    }
}
